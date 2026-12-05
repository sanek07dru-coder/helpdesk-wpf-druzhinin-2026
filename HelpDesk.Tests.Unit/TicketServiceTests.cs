using HelpDesk.Core;
using Xunit;

namespace HelpDesk.Tests.Unit;

public sealed class TicketServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeRepository repository = new();
    private static TicketInput Valid(string? title = "Ремонт", string? description = "", Priority priority = Priority.Normal)
        => new(1, 2, title, description, priority, null);

    [Fact]
    public async Task CreateTicketAsync_EmptyTitle_ReportsRequiredTitle()
    {
        // Arrange
        var service = Service();

        // Act
        var exception = await Assert.ThrowsAsync<DomainException>(() => service.CreateTicketAsync(Valid(title: "  ")));

        // Assert
        Assert.Contains("Заголовок (Title)", exception.Message);
    }

    [Fact]
    public async Task CreateTicketAsync_DescriptionTooLong_ReportsLengthLimit()
    {
        // Arrange
        var service = Service();
        var input = Valid(description: new string('я', 2001));

        // Act
        var exception = await Assert.ThrowsAsync<DomainException>(() => service.CreateTicketAsync(input));

        // Assert
        Assert.Contains("2000", exception.Message);
    }

    [Fact]
    public async Task CreateTicketAsync_UnknownPriority_ReportsInvalidPriority()
    {
        // Arrange
        var service = Service();

        // Act
        var exception = await Assert.ThrowsAsync<DomainException>(() => service.CreateTicketAsync(Valid(priority: (Priority)99)));

        // Assert
        Assert.Equal("Неизвестный приоритет.", exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2000)]
    public async Task CreateTicketAsync_ValidDescription_PersistsText(int length)
    {
        // Arrange
        var service = Service();
        var expected = new string('я', length);

        // Act
        await service.CreateTicketAsync(Valid(description: expected));

        // Assert
        Assert.Equal(expected, Assert.Single(repository.Storage).Description);
    }

    [Fact]
    public async Task CreateTicketAsync_ValidInput_UsesUtcClock()
    {
        // Arrange
        var service = Service();

        // Act
        await service.CreateTicketAsync(Valid());

        // Assert
        Assert.Equal(Now, Assert.Single(repository.Storage).CreatedAt);
    }

    [Fact]
    public async Task ChangeStatusAsync_ClosedToNew_RejectsTransition()
    {
        // Arrange
        repository.Storage.Add(new Ticket { Id = 1, Status = Status.Closed });
        var service = Service();

        // Act
        var exception = await Assert.ThrowsAsync<DomainException>(() => service.ChangeStatusAsync(1, Status.New, 2));

        // Assert
        Assert.Contains("Недопустимый переход", exception.Message);
    }

    [Fact]
    public async Task ChangeStatusAsync_MissingTicket_ReportsNotFound()
    {
        // Arrange
        var service = Service();

        // Act
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => service.ChangeStatusAsync(999, Status.InProgress, 2));

        // Assert
        Assert.Equal("Заявка не найдена.", exception.Message);
    }

    [Fact]
    public async Task ChangeStatusAsync_NewToInProgress_SendsHistoryToRepository()
    {
        // Arrange
        repository.Storage.Add(new Ticket { Id = 1, Status = Status.New });
        var service = Service();

        // Act
        await service.ChangeStatusAsync(1, Status.InProgress, 2);

        // Assert
        var entry = repository.Change!;
        Assert.Equal((1, Status.New, Status.InProgress, 2, Now),
            (entry.TicketId, entry.FromStatus, entry.ToStatus, entry.ChangedById, entry.ChangedAt));
    }

    [Fact]
    public async Task GetOverdueTicketsAsync_MixedTickets_ReturnsOnlyOpenAndPastDeadline()
    {
        // Arrange
        repository.Storage.AddRange(
        [
            new Ticket { Id = 1, Status = Status.New, Priority = Priority.Critical, CreatedAt = Now.AddMinutes(-240) },
            new Ticket { Id = 2, Status = Status.InProgress, Priority = Priority.Critical, CreatedAt = Now.AddMinutes(-241) },
            new Ticket { Id = 3, Status = Status.Resolved, Priority = Priority.Critical, CreatedAt = Now.AddHours(-10) }
        ]);
        var service = Service();

        // Act
        var overdue = await service.GetOverdueTicketsAsync();

        // Assert
        Assert.Equal([2], overdue.Select(ticket => ticket.Id));
    }

    [Fact]
    public async Task GetStatisticsAsync_ResolvedHistory_UsesTimeOfResolution()
    {
        // Arrange
        repository.Storage.Add(new Ticket
        {
            Status = Status.Closed, CreatedAt = Now.AddHours(-8),
            StatusHistory = [new() { ToStatus = Status.Resolved, ChangedAt = Now.AddHours(-2) }]
        });
        var service = Service();

        // Act
        var statistics = await service.GetStatisticsAsync();

        // Assert
        Assert.Equal(TimeSpan.FromHours(6), statistics.AverageResolutionTime);
    }

    private TicketService Service() => new(repository, repository, new(), new(), new FixedClock());
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeRepository : ITicketRepository, IEmployeeRepository
    {
        public List<Ticket> Storage { get; } = [];
        public StatusHistory? Change { get; private set; }
        public Task<IReadOnlyList<Ticket>> ListAsync(TicketFilter filter) =>
            Task.FromResult<IReadOnlyList<Ticket>>(Storage);
        public Task<Ticket?> GetByIdAsync(int id) => Task.FromResult(Storage.Find(ticket => ticket.Id == id));
        public Task<int> CreateAsync(Ticket ticket)
        {
            Storage.Add(ticket);
            return Task.FromResult(ticket.Id);
        }
        public Task ChangeStatusAsync(StatusHistory change)
        {
            Change = change;
            return Task.CompletedTask;
        }
        public Task AssignAsync(int id, int? employeeId) => throw new NotSupportedException();
        public Task UpdateDetailsAsync(int id, string title, string description, Priority priority) => throw new NotSupportedException();
        public Task AddCommentAsync(TicketComment comment) => throw new NotSupportedException();
        public Task<IReadOnlyList<Employee>> ListEmployeesAsync() => throw new NotSupportedException();
        public Task AddEmployeeAsync(Employee employee) => throw new NotSupportedException();
        public Task SoftDeleteEmployeeAsync(int id) => throw new NotSupportedException();
    }
}
