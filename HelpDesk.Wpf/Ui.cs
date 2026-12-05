using HelpDesk.Core;
using System.Windows;
using System.Windows.Controls;

namespace HelpDesk.Wpf;

public record Choice(object? Value, string Label);

public static class Ui
{
    public static string Text(Status status) => status switch
    {
        Status.New => "Новая", Status.InProgress => "В работе", Status.Resolved => "Решена",
        Status.Closed => "Закрыта", Status.Cancelled => "Отменена", _ => status.ToString()
    };

    public static string Text(Priority priority) => priority switch
    {
        Priority.Low => "Низкий", Priority.Normal => "Обычный", Priority.High => "Высокий",
        Priority.Critical => "Критический", _ => priority.ToString()
    };

    public static string Stamp(DateTimeOffset date) => date.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    public static IEnumerable<Choice> People(IEnumerable<Employee> people) =>
        people.Select(person => new Choice(person.Id, person.FullName));
    public static IEnumerable<Choice> Priorities => Enum.GetValues<Priority>().Select(p => new Choice(p, Text(p)));
    public static IEnumerable<Choice> Statuses => Enum.GetValues<Status>().Select(s => new Choice(s, Text(s)));
    public static Choice None(string text = "Не назначен") => new(null, text);
    public static object? Value(ComboBox select) => (select.SelectedItem as Choice)?.Value;

    public static void SetChoices(ComboBox select, IEnumerable<Choice> choices, object? selected = null)
    {
        var items = choices.ToArray();
        select.ItemsSource = items;
        select.SelectedItem = items.FirstOrDefault(choice => Equals(choice.Value, selected)) ?? items.FirstOrDefault();
    }

    public static bool IsDataRow(DataGrid grid, object source) =>
        source is DependencyObject element && ItemsControl.ContainerFromElement(grid, element) is DataGridRow;
    public static async Task Run(Window owner, object? sender, Func<Task> action)
    {
        var button = sender as Button;
        if (button is not null) button.IsEnabled = false;
        try { await action(); }
        catch (Exception error) { Error(owner, error); }
        finally { if (button is not null) button.IsEnabled = true; }
    }

    public static void Error(Window owner, Exception error)
    {
        var message = error is DomainException ? error.Message
            : "Не удалось выполнить операцию. Проверьте подключение к PostgreSQL и настройки запуска.";
        MessageBox.Show(owner, message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}

public sealed record TicketRow(Ticket Ticket)
{
    public int Id => Ticket.Id;
    public string Title => Ticket.Title;
    public string Equipment => $"{Ticket.Equipment.InventoryNumber} · {Ticket.Equipment.Name}";
    public string Status => Ui.Text(Ticket.Status);
    public string Priority => Ui.Text(Ticket.Priority);
    public string Assignee => Ticket.Assignee?.FullName ?? "Не назначен";
    public string Created => Ui.Stamp(Ticket.CreatedAt);
    public string Deadline => Ui.Stamp(new SlaCalculator().CalculateSlaDeadline(Ticket.CreatedAt, Ticket.Priority));
}