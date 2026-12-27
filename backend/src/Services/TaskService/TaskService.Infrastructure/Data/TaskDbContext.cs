using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TaskService.Domain.Entities;

namespace TaskService.Infrastructure.Data;

public class TaskDbContext(DbContextOptions<TaskDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<TaskSubscription> Subscriptions => Set<TaskSubscription>();
    public DbSet<TaskChangeLog> ChangeLogs => Set<TaskChangeLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Messages wait here until RabbitMQ has them
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        modelBuilder.Entity<TaskItem>(e =>
        {
            e.Property(t => t.Title).HasMaxLength(200);
            e.Property(t => t.Description).HasMaxLength(4000);
            e.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            // Two people saving the same task at once: the second one gets a conflict
            e.Property(t => t.UpdatedAt).IsConcurrencyToken();
            e.Ignore(t => t.Events);
            e.HasIndex(t => t.CreatorId);
            e.HasIndex(t => t.AssigneeId);
            // SQL Server does not allow cascading deletes on a table that points to itself
            e.HasOne(t => t.Parent).WithMany(t => t.Subtasks)
                .HasForeignKey(t => t.ParentTaskId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Comment>(e =>
        {
            e.Property(c => c.Content).HasMaxLength(2000);
            e.HasOne<TaskItem>().WithMany().HasForeignKey(c => c.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskSubscription>(e =>
        {
            e.HasKey(s => new { s.TaskId, s.UserId });
            e.HasOne<TaskItem>().WithMany().HasForeignKey(s => s.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        // No foreign key, so that the log outlives the task
        modelBuilder.Entity<TaskChangeLog>(e =>
        {
            e.Property(l => l.ChangeType).HasMaxLength(30);
            e.Property(l => l.OldValue).HasMaxLength(2000);
            e.Property(l => l.NewValue).HasMaxLength(2000);
            e.HasIndex(l => l.TaskId);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    /// <summary>SQL Server drops the UTC marker, and without it the browser would read times as local.</summary>
    private class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
