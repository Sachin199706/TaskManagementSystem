using Microsoft.EntityFrameworkCore;

namespace NotificationService.API.Data;

public class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Notification>(e =>
        {
            e.Property(n => n.Type).HasMaxLength(30);
            e.Property(n => n.Message).HasMaxLength(500);
            // Without the UTC marker the browser would read the time as local
            e.Property(n => n.CreatedAt).HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            e.Property(n => n.EmailStatus).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(n => new { n.UserId, n.MessageId }).IsUnique();
        });
}
