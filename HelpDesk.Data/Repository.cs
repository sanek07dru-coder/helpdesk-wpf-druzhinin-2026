using HelpDesk.Core;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HelpDesk.Data;

public sealed class Repository(HelpDeskDb db) : ITicketRepository, IEmployeeRepository, IEquipmentRepository
{
    private IQueryable<Ticket> TicketDetails() => db.Tickets.AsNoTracking()
        .Include(t => t.Author).Include(t => t.Assignee).Include(t => t.Equipment)
        .Include(t => t.StatusHistory.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id))
        .ThenInclude(h => h.ChangedBy);

    public async Task<IReadOnlyList<Ticket>> ListAsync(TicketFilter filter)
    {
        var query = TicketDetails();
        if (filter.Status is { } status) query = query.Where(t => t.Status == status);
        if (filter.Priority is { } priority) query = query.Where(t => t.Priority == priority);
        if (filter.AssigneeId is { } assignee) query = query.Where(t => t.AssigneeId == assignee);
        if (filter.From is { } from) query = query.Where(t => t.CreatedAt >= from);
        if (filter.Until is { } until) query = query.Where(t => t.CreatedAt < until);
        return await query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).ToListAsync();
    }

    public Task<Ticket?> GetByIdAsync(int id) => TicketDetails()
        .Include(t => t.Comments.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)).ThenInclude(c => c.Author)
        .AsSingleQuery().FirstOrDefaultAsync(t => t.Id == id);

    public async Task<int> CreateAsync(Ticket ticket)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Always lock employee rows in ID order, including when author and assignee coincide.
        var ids = new[] { ticket.AuthorId, ticket.AssigneeId ?? ticket.AuthorId }.Distinct().Order();
        foreach (var id in ids) await LockEmployeeAsync(id);
        await LockEquipmentAsync(ticket.EquipmentId);
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ticket.Id;
    }

    public async Task UpdateDetailsAsync(int id, string title, string description, Priority priority)
    {
        var changed = await db.Tickets.Where(t => t.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Title, title)
                .SetProperty(t => t.Description, description)
                .SetProperty(t => t.Priority, priority));
        if (changed == 0) throw new NotFoundException("Заявка не найдена.");
    }

    public async Task AssignAsync(int id, int? employeeId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (employeeId is { } employee) await LockEmployeeAsync(employee);
        var changed = await db.Tickets.Where(t => t.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.AssigneeId, employeeId));
        if (changed == 0) throw new NotFoundException("Заявка не найдена.");
        await transaction.CommitAsync();
    }

    public async Task ChangeStatusAsync(StatusHistory change)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockEmployeeAsync(change.ChangedById);
        var changed = await db.Tickets.Where(t => t.Id == change.TicketId && t.Status == change.FromStatus)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Status, change.ToStatus));
        if (changed == 0)
            throw new DomainException("Статус уже изменился. Обновите страницу и повторите действие.");

        db.StatusHistory.Add(change);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task AddCommentAsync(TicketComment comment)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockEmployeeAsync(comment.AuthorId);
        if (!await db.Tickets.AnyAsync(t => t.Id == comment.TicketId))
            throw new NotFoundException("Заявка не найдена.");
        db.Comments.Add(comment);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<IReadOnlyList<Employee>> ListEmployeesAsync() =>
        await db.Employees.AsNoTracking().Where(e => !e.IsDeleted)
            .OrderBy(e => e.FullName).ThenBy(e => e.Id).ToListAsync();

    public async Task AddEmployeeAsync(Employee employee)
    {
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
    }

    public async Task SoftDeleteEmployeeAsync(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockEmployeeAsync(id);
        if (await db.Tickets.AnyAsync(t => t.AssigneeId == id && t.Status != Status.Closed
                && t.Status != Status.Cancelled))
            throw new DomainException("Нельзя удалить сотрудника, пока на него назначены незакрытые заявки.");

        await db.Employees.Where(e => e.Id == id).ExecuteUpdateAsync(set => set.SetProperty(e => e.IsDeleted, true));
        await transaction.CommitAsync();
    }

    public async Task<IReadOnlyList<Equipment>> ListEquipmentAsync() =>
        await db.Equipment.AsNoTracking().Where(e => !e.IsDeleted)
            .OrderBy(e => e.InventoryNumber).ToListAsync();

    public async Task AddEquipmentAsync(Equipment equipment)
    {
        db.Equipment.Add(equipment);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (
            error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new DomainException("Оборудование с таким инвентарным номером уже зарегистрировано.");
        }
    }

    public async Task SoftDeleteEquipmentAsync(int id)
    {
        var changed = await db.Equipment.Where(e => e.Id == id && !e.IsDeleted)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.IsDeleted, true));
        if (changed == 0) throw new NotFoundException("Активное оборудование не найдено.");
    }

    private async Task LockEmployeeAsync(int id)
    {
        var rows = await db.Employees.FromSql(
            $"SELECT * FROM employees WHERE id = {id} AND NOT is_deleted FOR UPDATE")
            .AsNoTracking().ToListAsync();
        if (rows.Count == 0) throw new NotFoundException("Активный сотрудник не найден.");
    }

    private async Task LockEquipmentAsync(int id)
    {
        var rows = await db.Equipment.FromSql(
            $"SELECT * FROM equipment WHERE id = {id} AND NOT is_deleted FOR UPDATE")
            .AsNoTracking().ToListAsync();
        if (rows.Count == 0) throw new NotFoundException("Активное оборудование не найдено.");
    }
}
