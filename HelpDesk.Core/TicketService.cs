using System.Text;

namespace HelpDesk.Core;

public sealed class SlaCalculator
{
    public DateTimeOffset CalculateSlaDeadline(DateTimeOffset createdAt, Priority priority) =>
        createdAt.AddHours(priority switch
        {
            Priority.Low => 72,
            Priority.Normal => 24,
            Priority.High => 8,
            Priority.Critical => 4,
            _ => throw new DomainException("Неизвестный приоритет.")
        });

    public bool IsOverdue(DateTimeOffset createdAt, Priority priority, DateTimeOffset now) =>
        now > CalculateSlaDeadline(createdAt, priority);
}

public sealed class StatusTransitionValidator
{
    public bool IsTransitionAllowed(Status from, Status to) => (from, to) switch
    {
        (Status.New, Status.InProgress or Status.Cancelled) => true,
        (Status.InProgress, Status.Resolved or Status.Cancelled) => true,
        (Status.Resolved, Status.Closed) => true,
        _ => false
    };
}

public sealed class TicketService(ITicketRepository tickets, IEmployeeRepository employees,
    SlaCalculator sla, StatusTransitionValidator transitions, TimeProvider clock)
{
    public Task<IReadOnlyList<Ticket>> ListAsync(TicketFilter filter) => tickets.ListAsync(filter);

    public async Task<Ticket> GetTicketAsync(int id) => await tickets.GetByIdAsync(id)
        ?? throw new NotFoundException("Заявка не найдена.");

    public async Task<int> CreateTicketAsync(TicketInput input)
    {
        var (title, description) = ValidateDetails(input.Title, input.Description, input.Priority);
        if (input.AuthorId <= 0 || input.EquipmentId <= 0)
            throw new DomainException("Выберите автора и оборудование.");

        return await tickets.CreateAsync(new Ticket
        {
            AuthorId = input.AuthorId,
            EquipmentId = input.EquipmentId,
            AssigneeId = input.AssigneeId,
            Title = title,
            Description = description,
            Priority = input.Priority,
            Status = Status.New,
            CreatedAt = clock.GetUtcNow()
        });
    }

    public Task UpdateDetailsAsync(int id, string? title, string? description, Priority priority)
    {
        var details = ValidateDetails(title, description, priority);
        return tickets.UpdateDetailsAsync(id, details.Title, details.Description, priority);
    }

    public Task AssignExecutorAsync(int id, int? employeeId) => tickets.AssignAsync(id, employeeId);

    public async Task ChangeStatusAsync(int id, Status next, int changedById)
    {
        var ticket = await GetTicketAsync(id);
        if (!transitions.IsTransitionAllowed(ticket.Status, next))
            throw new DomainException($"Недопустимый переход (статус {ticket.Status} → {next}).");

        await tickets.ChangeStatusAsync(new StatusHistory
        {
            TicketId = id,
            FromStatus = ticket.Status,
            ToStatus = next,
            ChangedById = changedById,
            ChangedAt = clock.GetUtcNow()
        });
    }

    public Task AddCommentAsync(int id, int authorId, string? body) =>
        tickets.AddCommentAsync(new TicketComment
        {
            TicketId = id,
            AuthorId = authorId,
            Body = RequiredText(body, 2000, "Комментарий"),
            CreatedAt = clock.GetUtcNow()
        });

    public async Task<IReadOnlyList<Ticket>> GetOverdueTicketsAsync() =>
        FindOverdue(await tickets.ListAsync(new TicketFilter()), clock.GetUtcNow());

    public async Task<TicketStatistics> GetStatisticsAsync()
    {
        var all = await tickets.ListAsync(new TicketFilter());
        var counts = Enum.GetValues<Status>().ToDictionary(status => status, _ => 0);
        var resolutionHours = new List<double>();
        foreach (var ticket in all)
        {
            counts[ticket.Status]++;
            var resolvedAt = ticket.StatusHistory.Where(change => change.ToStatus == Status.Resolved)
                .Select(change => (DateTimeOffset?)change.ChangedAt).Min();
            if (resolvedAt is { } resolved)
                resolutionHours.Add((resolved - ticket.CreatedAt).TotalHours);
        }

        var average = resolutionHours.Count == 0 ? (TimeSpan?)null
            : TimeSpan.FromHours(resolutionHours.Average());
        return new TicketStatistics(counts, average, FindOverdue(all, clock.GetUtcNow()));
    }

    public Task SoftDeleteEmployeeAsync(int id) => employees.SoftDeleteEmployeeAsync(id);

    private IReadOnlyList<Ticket> FindOverdue(IEnumerable<Ticket> all, DateTimeOffset now) =>
        all.Where(ticket => (ticket.Status is Status.New or Status.InProgress)
                && sla.IsOverdue(ticket.CreatedAt, ticket.Priority, now))
            .OrderBy(ticket => sla.CalculateSlaDeadline(ticket.CreatedAt, ticket.Priority)).ToArray();

    private static (string Title, string Description) ValidateDetails(string? title, string? description,
        Priority priority)
    {
        var summary = RequiredText(title, 200, "Заголовок (Title)");
        var details = description ?? "";
        if (details.EnumerateRunes().Count() > 2000)
            throw new DomainException("Описание должно содержать не более 2000 символов.");
        if (!Enum.IsDefined(priority))
            throw new DomainException("Неизвестный приоритет.");
        return (summary, details);
    }

    internal static string RequiredText(string? value, int maximum, string label)
    {
        var result = value?.Trim() ?? "";
        if (result.Length == 0)
            throw new DomainException($"Заполните поле «{label}».");
        if (result.EnumerateRunes().Count() > maximum)
            throw new DomainException($"Поле «{label}» должно содержать не более {maximum} символов.");
        return result;
    }
}

public sealed class CatalogService(IEmployeeRepository employees, IEquipmentRepository equipment)
{
    public Task AddEmployeeAsync(string? name, string? position, string? department) =>
        employees.AddEmployeeAsync(new Employee
        {
            FullName = TicketService.RequiredText(name, 150, "ФИО"),
            Position = TicketService.RequiredText(position, 120, "Должность"),
            Department = TicketService.RequiredText(department, 120, "Подразделение")
        });

    public Task AddEquipmentAsync(string? inventory, string? name, string? department) =>
        equipment.AddEquipmentAsync(new Equipment
        {
            InventoryNumber = TicketService.RequiredText(inventory, 50, "Инвентарный номер"),
            Name = TicketService.RequiredText(name, 150, "Наименование"),
            Department = TicketService.RequiredText(department, 120, "Подразделение")
        });
}
