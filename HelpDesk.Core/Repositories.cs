namespace HelpDesk.Core;

public interface ITicketRepository
{
    Task<IReadOnlyList<Ticket>> ListAsync(TicketFilter filter);
    Task<Ticket?> GetByIdAsync(int id);
    Task<int> CreateAsync(Ticket ticket);
    Task UpdateDetailsAsync(int id, string title, string description, Priority priority);
    Task AssignAsync(int id, int? employeeId);
    Task ChangeStatusAsync(StatusHistory change);
    Task AddCommentAsync(TicketComment comment);
}

public interface IEmployeeRepository
{
    Task<IReadOnlyList<Employee>> ListEmployeesAsync();
    Task AddEmployeeAsync(Employee employee);
    Task SoftDeleteEmployeeAsync(int id);
}

public interface IEquipmentRepository
{
    Task<IReadOnlyList<Equipment>> ListEquipmentAsync();
    Task AddEquipmentAsync(Equipment equipment);
    Task SoftDeleteEquipmentAsync(int id);
}
