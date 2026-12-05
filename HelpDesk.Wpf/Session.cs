using HelpDesk.Core;
using HelpDesk.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.IO;
using System.Text.Json;

namespace HelpDesk.Wpf;

// A context belongs to one UI operation. Failed transactions are disposed before the next action.
public sealed class Session : IAsyncDisposable
{
    private static readonly ILoggerFactory Logger = LoggerFactory.Create(builder =>
        builder.AddProvider(new SqlLogProvider()).SetMinimumLevel(LogLevel.Information));
    private readonly HelpDeskDb db;
    public Repository Repository { get; }
    public TicketService Tickets { get; }
    public CatalogService Catalog { get; }

    public static bool HasConnection =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__HelpDesk")) ||
        File.Exists(Path.Combine(AppContext.BaseDirectory, "appsettings.Development.json"));

    public Session()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__HelpDesk");
        var settings = Path.Combine(AppContext.BaseDirectory, "appsettings.Development.json");
        if (string.IsNullOrWhiteSpace(connection) && File.Exists(settings))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(settings));
            connection = json.RootElement.GetProperty("ConnectionStrings").GetProperty("HelpDesk").GetString();
        }
        if (string.IsNullOrWhiteSpace(connection))
            throw new DomainException("Откройте «Подключение БД» и укажите параметры PostgreSQL.");

        db = new HelpDeskDb(new DbContextOptionsBuilder<HelpDeskDb>()
            .UseNpgsql(connection).UseLoggerFactory(Logger).Options);
        Repository = new Repository(db);
        Tickets = new TicketService(Repository, Repository, new(), new(), TimeProvider.System);
        Catalog = new CatalogService(Repository, Repository);
    }

    public ValueTask DisposeAsync() => db.DisposeAsync();

    private sealed class SqlLogProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new SqlLogger(categoryName);
        public void Dispose() { }
    }

    private sealed class SqlLogger(string category) : ILogger
    {
        private static readonly object Gate = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Information;
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(level)) return;
            try
            {
                var folder = Path.Combine(AppContext.BaseDirectory, "Logs");
                Directory.CreateDirectory(folder);
                lock (Gate)
                    File.AppendAllText(Path.Combine(folder, "database.log"),
                        $"{DateTimeOffset.UtcNow:O} {level} {category} {formatter(state, exception)}{Environment.NewLine}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}