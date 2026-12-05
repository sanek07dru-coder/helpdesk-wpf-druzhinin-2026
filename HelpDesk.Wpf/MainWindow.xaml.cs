using HelpDesk.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace HelpDesk.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Ui.SetChoices(StatusFilter, new[] { Ui.None("Все статусы") }.Concat(Ui.Statuses));
        Ui.SetChoices(PriorityFilter, new[] { Ui.None("Все приоритеты") }.Concat(Ui.Priorities));
        Ui.SetChoices(AssigneeFilter, [Ui.None("Все исполнители")]);
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, null, async () =>
        {
            if (!Session.HasConnection && !ConfigureConnection()) return;
            await RefreshAll();
        });

    private bool ConfigureConnection() => new ConnectionWindow { Owner = this }.ShowDialog() == true;

    private async void Connection_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            if (ConfigureConnection()) await RefreshAll();
        });

    private async void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == Tabs && Tabs.SelectedIndex == 2 && IsLoaded)
            await Ui.Run(this, null, RefreshReport);
    }

    private async void Create_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            var dialog = new TicketEditor { Owner = this };
            await dialog.LoadAsync();
            if (dialog.ShowDialog() == true) await RefreshAll();
        });

    private async void Open_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, () => OpenTicket(TicketsGrid.SelectedItem));

    private async void Tickets_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Ui.IsDataRow((DataGrid)sender, e.OriginalSource))
            await Ui.Run(this, null, () => OpenTicket(TicketsGrid.SelectedItem));
    }

    private async void Overdue_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Ui.IsDataRow((DataGrid)sender, e.OriginalSource))
            await Ui.Run(this, null, () => OpenTicket(OverdueGrid.SelectedItem));
    }

    private async Task OpenTicket(object? selected)
    {
        if (selected is not TicketRow row) throw new DomainException("Выберите заявку в таблице.");
        var dialog = new TicketWindow(row.Id) { Owner = this };
        await dialog.LoadAsync();
        dialog.ShowDialog();
        await RefreshAll();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, RefreshAll);

    private async void ApplyFilters_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, RefreshTickets);

    private async void ResetFilters_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            StatusFilter.SelectedIndex = PriorityFilter.SelectedIndex = AssigneeFilter.SelectedIndex = 0;
            FromDate.SelectedDate = ToDate.SelectedDate = null;
            FromDate.Text = ToDate.Text = "";
            await RefreshTickets();
        });

    private async void AddEmployee_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, () => AddCatalog(true));

    private async void AddEquipment_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, () => AddCatalog(false));

    private async Task AddCatalog(bool employee)
    {
        var dialog = new CatalogEditor(employee) { Owner = this };
        if (dialog.ShowDialog() == true) await RefreshAll();
    }

    private async void DeleteEmployee_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            if (EmployeesGrid.SelectedItem is not Employee employee) throw new DomainException("Выберите сотрудника.");
            if (!Confirm($"Скрыть сотрудника «{employee.FullName}»?")) return;
            await using var session = new Session();
            await session.Tickets.SoftDeleteEmployeeAsync(employee.Id);
            await RefreshAll();
        });

    private async void DeleteEquipment_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            if (EquipmentGrid.SelectedItem is not Equipment equipment) throw new DomainException("Выберите оборудование.");
            if (!Confirm($"Скрыть оборудование «{equipment.InventoryNumber}»?")) return;
            await using var session = new Session();
            await session.Repository.SoftDeleteEquipmentAsync(equipment.Id);
            await RefreshAll();
        });

    private bool Confirm(string message) => MessageBox.Show(this, message, "Подтверждение",
        MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private async Task RefreshAll()
    {
        await using var session = new Session();
        var employees = await session.Repository.ListEmployeesAsync();
        Ui.SetChoices(AssigneeFilter, new[] { Ui.None("Все исполнители") }.Concat(Ui.People(employees)),
            Ui.Value(AssigneeFilter));
        EmployeesGrid.ItemsSource = employees;
        EquipmentGrid.ItemsSource = await session.Repository.ListEquipmentAsync();
        await RefreshTickets();
        if (Tabs.SelectedIndex == 2) await RefreshReport();
    }

    private async Task RefreshTickets()
    {
        if (!string.IsNullOrWhiteSpace(FromDate.Text) && FromDate.SelectedDate is null ||
            !string.IsNullOrWhiteSpace(ToDate.Text) && ToDate.SelectedDate is null)
            throw new DomainException("Введите корректные даты периода.");
        if (FromDate.SelectedDate > ToDate.SelectedDate) throw new DomainException("Конец периода раньше начала.");
        var start = FromDate.SelectedDate is { } first ? new DateTimeOffset(first).ToUniversalTime() : (DateTimeOffset?)null;
        var end = ToDate.SelectedDate is { } last && last.Date < DateTime.MaxValue.Date
            ? new DateTimeOffset(last.AddDays(1)).ToUniversalTime() : (DateTimeOffset?)null;
        await using var session = new Session();
        var rows = await session.Tickets.ListAsync(new TicketFilter(
            Ui.Value(StatusFilter) as Status?, Ui.Value(PriorityFilter) as Priority?,
            Ui.Value(AssigneeFilter) as int?, start, end));
        TicketsGrid.ItemsSource = rows.Select(ticket => new TicketRow(ticket)).ToArray();
        Message.Text = rows.Count == 0 ? "Заявок по выбранным условиям нет." :
            $"Заявок в списке: {rows.Count}     Время показано в часовом поясе Windows";
    }

    private async void RefreshReport_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, RefreshReport);

    private async Task RefreshReport()
    {
        await using var session = new Session();
        var stats = await session.Tickets.GetStatisticsAsync();
        StatusCounts.ItemsSource = stats.Counts.Select(item => new { Label = Ui.Text(item.Key), Count = item.Value }).ToArray();
        AverageResolution.Text = stats.AverageResolutionTime is { } average
            ? $"Среднее время решения: {average.TotalHours:0.##} ч" : "Среднее время решения: нет решённых заявок";
        OverdueHeading.Text = $"Просроченные заявки — {stats.Overdue.Count}";
        OverdueGrid.ItemsSource = stats.Overdue.Select(ticket => new TicketRow(ticket)).ToArray();
    }
}