using System.Windows;

namespace HelpDesk.Wpf;

public partial class CatalogEditor : Window
{
    private readonly bool employee;

    public CatalogEditor() : this(true) { }

    public CatalogEditor(bool isEmployee)
    {
        InitializeComponent();
        employee = isEmployee;
        Title = PageTitle.Text = employee ? "Новый сотрудник" : "Новое оборудование";
        FirstLabel.Content = employee ? "ФИО" : "Инвентарный номер";
        SecondLabel.Content = employee ? "Должность" : "Наименование";
        FirstInput.MaxLength = employee ? 150 : 50;
        SecondInput.MaxLength = employee ? 120 : 150;
    }

    private async void Save_Click(object sender, RoutedEventArgs e) =>
        await Ui.Run(this, sender, async () =>
        {
            await using var session = new Session();
            if (employee)
                await session.Catalog.AddEmployeeAsync(FirstInput.Text, SecondInput.Text, DepartmentInput.Text);
            else
                await session.Catalog.AddEquipmentAsync(FirstInput.Text, SecondInput.Text, DepartmentInput.Text);
            DialogResult = true;
        });
}