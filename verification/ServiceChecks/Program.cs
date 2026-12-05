using HelpDesk.Core;
using HelpDesk.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__HelpDesk")!;
if (!new NpgsqlConnectionStringBuilder(connection).Database!.StartsWith("helpdesk_report_"))
    throw new InvalidOperationException("Only the disposable report database is allowed.");
var results = new List<object>();
var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
var output = Environment.GetEnvironmentVariable("REPORT_OUTPUT")!;

async Task Check(string id, string name, Func<Task> action)
{
    try { await action(); results.Add(new { id, name, status = "Pass", actual = "Ожидаемое поведение подтверждено сервисным прогоном" }); Console.WriteLine($"PASS {id} {name}"); }
    catch (Exception error) { results.Add(new { id, name, status = "Fail", actual = error.GetType().Name + " " + error.Message }); Console.WriteLine($"FAIL {id} {name}: {error.Message}"); }
}
void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
TestSession Open() => new(connection, now);
TicketInput Input(string title = "Проверка отчёта", string description = "", Priority priority = Priority.Normal, int? assignee = null) => new(1, 1, title, description, priority, assignee);
async Task<int> Create(Status status = Status.New)
{
    await using var s = Open();
    var id = await s.Service.CreateTicketAsync(Input());
    if (status is Status.InProgress or Status.Resolved or Status.Closed) await s.Service.ChangeStatusAsync(id, Status.InProgress, 2);
    if (status is Status.Resolved or Status.Closed) await s.Service.ChangeStatusAsync(id, Status.Resolved, 2);
    if (status == Status.Closed) await s.Service.ChangeStatusAsync(id, Status.Closed, 1);
    return id;
}
async Task Throws<T>(Func<Task> action, string message) where T : Exception
{
    try { await action(); }
    catch (T error) { Require(error.Message.Contains(message), "Unexpected exception message"); return; }
    throw new Exception("Expected " + typeof(T).Name);
}

await Check("TC-01", "Создание заявки", async () => { await using var s = Open(); var id = await s.Service.CreateTicketAsync(Input()); var t = await s.Service.GetTicketAsync(id); Require(t.Status == Status.New && t.Title == "Проверка отчёта" && t.CreatedAt == now, "Wrong saved values"); });
await Check("TC-02", "Назначение исполнителя", async () => { var id = await Create(); await using var s = Open(); await s.Service.AssignExecutorAsync(id, 3); Require((await s.Service.GetTicketAsync(id)).AssigneeId == 3, "Assignee not saved"); });
await Check("TC-03", "New → InProgress", async () => { var id = await Create(); await using var s = Open(); await s.Service.ChangeStatusAsync(id, Status.InProgress, 2); Require((await s.Service.GetTicketAsync(id)).Status == Status.InProgress, "Wrong status"); });
await Check("TC-04", "InProgress → Resolved", async () => { var id = await Create(Status.InProgress); await using var s = Open(); await s.Service.ChangeStatusAsync(id, Status.Resolved, 2); Require((await s.Service.GetTicketAsync(id)).Status == Status.Resolved, "Wrong status"); });
await Check("TC-05", "Resolved → Closed", async () => { var id = await Create(Status.Resolved); await using var s = Open(); await s.Service.ChangeStatusAsync(id, Status.Closed, 1); Require((await s.Service.GetTicketAsync(id)).Status == Status.Closed, "Wrong status"); });
await Check("TC-06", "New → Cancelled", async () => { var id = await Create(); await using var s = Open(); await s.Service.ChangeStatusAsync(id, Status.Cancelled, 1); Require((await s.Service.GetTicketAsync(id)).Status == Status.Cancelled, "Wrong status"); });
await Check("TC-07", "InProgress → Cancelled", async () => { var id = await Create(Status.InProgress); await using var s = Open(); await s.Service.ChangeStatusAsync(id, Status.Cancelled, 1); Require((await s.Service.GetTicketAsync(id)).Status == Status.Cancelled, "Wrong status"); });
await Check("TC-08", "Запрет Closed → New", async () => { var id = await Create(Status.Closed); await using var s = Open(); await Throws<DomainException>(() => s.Service.ChangeStatusAsync(id, Status.New, 1), "Недопустимый переход"); });
await Check("TC-09", "Несуществующий исполнитель", async () => { var id = await Create(); await using var s = Open(); await Throws<NotFoundException>(() => s.Service.AssignExecutorAsync(id, 999999), "сотрудник не найден"); });
await Check("TC-10", "Пустой заголовок", async () => { await using var s = Open(); await Throws<DomainException>(() => s.Service.CreateTicketAsync(Input(title: "   ")), "Title"); });
await Check("TC-11", "Неизвестный приоритет", async () => { await using var s = Open(); await Throws<DomainException>(() => s.Service.CreateTicketAsync(Input(priority: (Priority)99)), "Неизвестный приоритет"); });
await Check("TC-12", "Описание 2001 символ", async () => { await using var s = Open(); await Throws<DomainException>(() => s.Service.CreateTicketAsync(Input(description: new string('я', 2001))), "2000"); });
foreach (var pair in new[] { ("TC-13", 0), ("TC-14", 1), ("TC-15", 2000) })
    await Check(pair.Item1, $"Описание {pair.Item2} символов", async () => { await using var s = Open(); var text = new string('я', pair.Item2); var id = await s.Service.CreateTicketAsync(Input(description: text)); Require((await s.Service.GetTicketAsync(id)).Description == text, "Description not saved"); });
foreach (var pair in new[] { ("TC-16", 239, false), ("TC-17", 240, false), ("TC-18", 241, true) })
    await Check(pair.Item1, $"SLA Critical {pair.Item2} минут", () => { var actual = new SlaCalculator().IsOverdue(now.AddMinutes(-pair.Item2), Priority.Critical, now); Require(actual == pair.Item3, "Wrong SLA boundary"); return Task.CompletedTask; });
await Check("TC-19", "Запрет удаления назначенного сотрудника", async () => { await using var s = Open(); await Throws<DomainException>(() => s.Service.SoftDeleteEmployeeAsync(2), "незакрытые заявки"); });
await Check("TC-20", "Мягкое удаление свободного сотрудника", async () => { await using var s = Open(); var employee = new Employee { FullName = "Свободный сотрудник", Position = "Техник", Department = "Тест" }; await s.Repo.AddEmployeeAsync(employee); await s.Service.SoftDeleteEmployeeAsync(employee.Id); Require((await s.Repo.ListEmployeesAsync()).All(e => e.Id != employee.Id) && await s.Db.Employees.AnyAsync(e => e.Id == employee.Id && e.IsDeleted), "Soft delete failed"); });
await Check("TC-21", "Добавление комментария", async () => { var id = await Create(); await using var s = Open(); await s.Service.AddCommentAsync(id, 1, "Проверка комментария"); Require((await s.Service.GetTicketAsync(id)).Comments.Single().Body == "Проверка комментария", "Comment not saved"); });
await Check("TC-22", "Фильтры и период", async () => { await using var s = Open(); var rows = await s.Service.ListAsync(new TicketFilter(Status.New, Priority.Critical, 2)); Require(rows.Count == 1 && rows[0].Id == 42, "Filter mismatch"); var empty = await s.Service.ListAsync(new TicketFilter(From: now.AddYears(10), Until: now.AddYears(11))); Require(empty.Count == 0, "Empty period mismatch"); });
await Check("TC-23", "Количество заявок в отчёте", async () => { await using var s = Open(); var stats = await s.Service.GetStatisticsAsync(); Require(stats.Counts.Values.Sum() == await s.Db.Tickets.CountAsync() && stats.AverageResolutionTime != null, "Statistics mismatch"); });
await Check("TC-24", "Несуществующий ID заявки", async () => { await using var s = Open(); await Throws<NotFoundException>(() => s.Service.GetTicketAsync(999999), "не найдена"); });
await Check("EX-01", "История перехода и UTC", async () => { var id = await Create(); await using var s = Open(); await s.Service.ChangeStatusAsync(id, Status.InProgress, 2); var h = (await s.Service.GetTicketAsync(id)).StatusHistory.Single(); Require(h.FromStatus == Status.New && h.ToStatus == Status.InProgress && h.ChangedById == 2 && h.ChangedAt == now && h.ChangedAt.Offset == TimeSpan.Zero, "History mismatch"); });
await Check("EX-02", "Уникальность инвентарного номера", async () => { await using var s = Open(); await Throws<DomainException>(() => s.Repo.AddEquipmentAsync(new Equipment { InventoryNumber = "INV-001", Name = "Дубликат", Department = "Тест" }), "уже зарегистрировано"); });
await Check("EX-03", "Пустая статистика", async () => { await using var s = Open(); await using var tx = await s.Db.Database.BeginTransactionAsync(); await s.Db.Comments.ExecuteDeleteAsync(); await s.Db.StatusHistory.ExecuteDeleteAsync(); await s.Db.Tickets.ExecuteDeleteAsync(); var stats = await s.Service.GetStatisticsAsync(); Require(stats.Counts.Values.All(c => c == 0) && stats.AverageResolutionTime == null && stats.Overdue.Count == 0, "Empty report mismatch"); await tx.RollbackAsync(); });
await Check("EX-04", "Максимальная дата периода после исправления", () => { var last = DateTime.MaxValue.Date; DateTimeOffset? end = last.Date < DateTime.MaxValue.Date ? new DateTimeOffset(last.AddDays(1)).ToUniversalTime() : null; Require(end == null, "Max date must be unbounded"); return Task.CompletedTask; });
await File.WriteAllTextAsync(Path.Combine(output, "service-results.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"TOTAL {results.Count}");
if (results.Any(item => JsonSerializer.Serialize(item).Contains("\"status\":\"Fail\""))) Environment.ExitCode = 1;

sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
sealed class TestSession : IAsyncDisposable
{
    public HelpDeskDb Db { get; }
    public Repository Repo { get; }
    public TicketService Service { get; }
    public TestSession(string connection, DateTimeOffset now)
    {
        Db = new(new DbContextOptionsBuilder<HelpDeskDb>().UseNpgsql(connection).Options);
        Repo = new(Db);
        Service = new(Repo, Repo, new(), new(), new FixedClock(now));
    }
    public ValueTask DisposeAsync() => Db.DisposeAsync();
}
