using HelpDesk.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace HelpDesk.Wpf;

public partial class ConnectionWindow : Window
{
    public ConnectionWindow()
    {
        InitializeComponent();
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        var button = (System.Windows.Controls.Button)sender;
        button.IsEnabled = false;
        ConnectionError.Text = "";
        try
        {
            if (!int.TryParse(PortInput.Text, out var port) || port is < 1 or > 65535)
                throw new HelpDesk.Core.DomainException("Введите порт от 1 до 65535.");
            if (string.IsNullOrWhiteSpace(HostInput.Text) || string.IsNullOrWhiteSpace(DatabaseInput.Text) ||
                string.IsNullOrWhiteSpace(UserInput.Text))
                throw new HelpDesk.Core.DomainException("Укажите сервер, имя базы и пользователя.");
            var connection = new NpgsqlConnectionStringBuilder
            {
                Host = HostInput.Text.Trim(), Port = port, Database = DatabaseInput.Text.Trim(),
                Username = UserInput.Text.Trim(), Password = PasswordInput.Password,
                Timeout = 5, CommandTimeout = 10
            }.ConnectionString;
            await using var db = new HelpDeskDb(new DbContextOptionsBuilder<HelpDeskDb>().UseNpgsql(connection).Options);
            await db.Tickets.AsNoTracking().Take(1).ToListAsync();
            var settings = JsonSerializer.Serialize(new { ConnectionStrings = new { HelpDesk = connection } },
                new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "appsettings.Development.json"), settings);
            Environment.SetEnvironmentVariable("ConnectionStrings__HelpDesk", connection);
            DialogResult = true;
        }
        catch (HelpDesk.Core.DomainException error) { ConnectionError.Text = error.Message; }
        catch (PostgresException error) when (error.SqlState == "42P01")
        {
            ConnectionError.Text = "В базе отсутствуют таблицы приложения. Выполните database/schema.sql и database/seed.sql.";
        }
        catch (PostgresException error) when (error.SqlState == "28P01")
        {
            ConnectionError.Text = "PostgreSQL отклонил имя пользователя или пароль.";
        }
        catch (IOException) { ConnectionError.Text = "Не удалось сохранить настройки. Откройте проект из доступной для записи папки."; }
        catch (UnauthorizedAccessException) { ConnectionError.Text = "Нет доступа для сохранения настроек подключения."; }
        catch (Exception)
        {
            ConnectionError.Text = "Не удалось подключиться. Проверьте сервер, порт, имя базы, пользователя и пароль.";
        }
        finally { button.IsEnabled = true; }
    }
}