using HelpDesk.Core;
using Microsoft.EntityFrameworkCore;
using Npgsql.NameTranslation;

namespace HelpDesk.Data;

public sealed class HelpDeskDb(DbContextOptions<HelpDeskDb> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<StatusHistory> StatusHistory => Set<StatusHistory>();
    public DbSet<TicketComment> Comments => Set<TicketComment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Ticket>().ToTable("tickets");
        model.Entity<Employee>().ToTable("employees");
        model.Entity<Equipment>().ToTable("equipment");
        model.Entity<StatusHistory>().ToTable("ticket_status_history");
        model.Entity<TicketComment>().ToTable("comments");

        model.Entity<Ticket>().Property(t => t.Priority).HasConversion<string>();
        model.Entity<Ticket>().Property(t => t.Status).HasConversion<string>();
        model.Entity<StatusHistory>().Property(h => h.FromStatus).HasConversion<string>();
        model.Entity<StatusHistory>().Property(h => h.ToStatus).HasConversion<string>();

        var naming = new NpgsqlSnakeCaseNameTranslator();
        foreach (var entity in model.Model.GetEntityTypes())
        foreach (var property in entity.GetProperties())
            property.SetColumnName(naming.TranslateMemberName(property.Name));
    }
}
