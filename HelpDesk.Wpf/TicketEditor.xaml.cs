using HelpDesk.Core;
using System.Windows;

namespace HelpDesk.Wpf;

public partial class TicketEditor : Window
{
    private readonly int? id;

    // The parameterless constructor allows Visual Studio to display the XAML designer.
    public TicketEditor() : this(null) { }

    public TicketEditor(int? ticketId)
    {
        InitializeComponent();
        id = ticketId;
        Title = PageTitle.Text = id is null ? "Новая заявка" : $"Редактирование заявки №{id}";
        Ui.SetChoices(PriorityInput, Ui.Priorities, Priority.Normal);
        CreationFields.Visibility = id is null ? Visibility.Visible : Visibility.Collapsed;
    }

    public async Task LoadAsync()
    {
        await using var session = new Session();
        if (id is null)
        {
            var people = await session.Repository.ListEmployeesAsync();
            var assets = await session.Repository.ListEquipmentAsync();
            Ui.SetChoices(AuthorInput, new[] { Ui.None("Выберите автора") }.Concat(Ui.People(people)));
            Ui.SetChoices(EquipmentInput, new[] { Ui.None("Выберите оборудование") }.Concat(
                assets.Select(asset => new Choice(asset.Id, $"{asset.InventoryNumber} · {asset.Name}"))));
            Ui.SetChoices(AssigneeInput, new[] { Ui.None() }.Concat(Ui.People(people)));
            CatalogWarning.Visibility = people.Count == 0 || assets.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            var ticket = await session.Tickets.GetTicketAsync(id.Value);
            TitleInput.Text = ticket.Title;
            DescriptionInput.Text = ticket.Description;
            PriorityInput.SelectedValue = ticket.Priority;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            await using var session = new Session();
            if (Ui.Value(PriorityInput) is not Priority level) throw new DomainException("Выберите приоритет.");
            if (id is { } ticketId)
                await session.Tickets.UpdateDetailsAsync(ticketId, TitleInput.Text, DescriptionInput.Text, level);
            else
                await session.Tickets.CreateTicketAsync(new TicketInput(
                    Ui.Value(AuthorInput) as int? ?? 0, Ui.Value(EquipmentInput) as int? ?? 0,
                    TitleInput.Text, DescriptionInput.Text, level, Ui.Value(AssigneeInput) as int?));
            DialogResult = true;
        });
}