using HelpDesk.Core;
using System.Windows;

namespace HelpDesk.Wpf;

public partial class TicketWindow : Window
{
    private readonly int id;

    public TicketWindow() : this(0) { }

    public TicketWindow(int ticketId)
    {
        InitializeComponent();
        id = ticketId;
        Title = $"Заявка №{id}";
    }

    public async Task LoadAsync()
    {
        await using var session = new Session();
        var ticket = await session.Tickets.GetTicketAsync(id);
        var people = await session.Repository.ListEmployeesAsync();
        PageTitle.Text = $"№{id} · {ticket.Title}";
        StatusLine.Text = $"{Ui.Text(ticket.Status)} · {Ui.Text(ticket.Priority)}";
        TicketInfo.Text = $"Автор: {ticket.Author.FullName}\nОборудование: {ticket.Equipment.InventoryNumber} · {ticket.Equipment.Name}\nСоздана: {Ui.Stamp(ticket.CreatedAt)}";
        var sla = new SlaCalculator();
        var overdue = (ticket.Status is Status.New or Status.InProgress)
            && sla.IsOverdue(ticket.CreatedAt, ticket.Priority, DateTimeOffset.UtcNow);
        SlaInfo.Text = $"Срок SLA: {Ui.Stamp(sla.CalculateSlaDeadline(ticket.CreatedAt, ticket.Priority))}" +
            (overdue ? " — просрочена" : "");
        DescriptionText.Text = string.IsNullOrEmpty(ticket.Description) ? "Описание отсутствует." : ticket.Description;
        CurrentAssignee.Text = $"Сейчас: {ticket.Assignee?.FullName ?? "не назначен"}";
        Ui.SetChoices(AssigneeInput, new[] { Ui.None() }.Concat(Ui.People(people)), ticket.AssigneeId);
        var validator = new StatusTransitionValidator();
        var next = Ui.Statuses.Where(choice => validator.IsTransitionAllowed(ticket.Status, (Status)choice.Value!)).ToArray();
        Ui.SetChoices(NextStatusInput, new[] { Ui.None("Выберите статус") }.Concat(next));
        Ui.SetChoices(ActorInput, new[] { Ui.None("Выберите сотрудника") }.Concat(Ui.People(people)));
        StatusForm.Visibility = next.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        TerminalStatus.Visibility = next.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyHistory.Visibility = ticket.StatusHistory.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryItems.ItemsSource = ticket.StatusHistory.Select(entry => new
        {
            Transition = $"{Ui.Text(entry.FromStatus)} → {Ui.Text(entry.ToStatus)}",
            Details = $"{Ui.Stamp(entry.ChangedAt)} · {entry.ChangedBy.FullName}"
        }).ToArray();
        EmptyComments.Visibility = ticket.Comments.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CommentItems.ItemsSource = ticket.Comments.Select(comment => new
        {
            Heading = $"{comment.Author.FullName} · {Ui.Stamp(comment.CreatedAt)}",
            comment.Body
        }).ToArray();
        Ui.SetChoices(CommentAuthorInput, new[] { Ui.None("Выберите автора") }.Concat(Ui.People(people)));
        CommentInput.Clear();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            var editor = new TicketEditor(id) { Owner = this };
            await editor.LoadAsync();
            if (editor.ShowDialog() == true) await LoadAsync();
        });

    private async void Assign_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            await using var session = new Session();
            await session.Tickets.AssignExecutorAsync(id, Ui.Value(AssigneeInput) as int?);
            await LoadAsync();
        });

    private async void ChangeStatus_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            if (Ui.Value(NextStatusInput) is not Status status || Ui.Value(ActorInput) is not int actor)
                throw new DomainException("Выберите статус и сотрудника.");
            await using var session = new Session();
            await session.Tickets.ChangeStatusAsync(id, status, actor);
            await LoadAsync();
        });

    private async void Comment_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            if (Ui.Value(CommentAuthorInput) is not int author) throw new DomainException("Выберите автора комментария.");
            await using var session = new Session();
            await session.Tickets.AddCommentAsync(id, author, CommentInput.Text);
            await LoadAsync();
        });
}