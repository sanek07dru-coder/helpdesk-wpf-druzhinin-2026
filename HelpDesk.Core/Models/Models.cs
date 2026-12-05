namespace HelpDesk.Core;

public enum Status { New, InProgress, Resolved, Closed, Cancelled }
public enum Priority { Low, Normal, High, Critical }

public sealed class Employee
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Position { get; set; } = "";
    public string Department { get; set; } = "";
    public bool IsDeleted { get; set; }
}

public sealed class Equipment
{
    public int Id { get; set; }
    public string InventoryNumber { get; set; } = "";
    public string Name { get; set; } = "";
    public string Department { get; set; } = "";
    public bool IsDeleted { get; set; }
}

public sealed class Ticket
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public Employee Author { get; set; } = null!;
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;
    public int? AssigneeId { get; set; }
    public Employee? Assignee { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public Priority Priority { get; set; }
    public Status Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<StatusHistory> StatusHistory { get; set; } = [];
    public List<TicketComment> Comments { get; set; } = [];
}

public sealed class StatusHistory
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Status FromStatus { get; set; }
    public Status ToStatus { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public int ChangedById { get; set; }
    public Employee ChangedBy { get; set; } = null!;
}

public sealed class TicketComment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int AuthorId { get; set; }
    public Employee Author { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public string Body { get; set; } = "";
}

public record TicketInput(int AuthorId, int EquipmentId, string? Title, string? Description,
    Priority Priority, int? AssigneeId);
public record TicketFilter(Status? Status = null, Priority? Priority = null, int? AssigneeId = null,
    DateTimeOffset? From = null, DateTimeOffset? Until = null);
public record TicketStatistics(IReadOnlyDictionary<Status, int> Counts,
    TimeSpan? AverageResolutionTime, IReadOnlyList<Ticket> Overdue);

public class DomainException(string message) : Exception(message);
public sealed class NotFoundException(string message) : DomainException(message);
