using MassTransit;
using Microsoft.EntityFrameworkCore;
using NotificationService.API.Data;
using NotificationService.API.Emails;

namespace NotificationService.API.Consumers;

/// <summary>One message for each email, so that a retry never repeats an email to somebody else.</summary>
public record SendEmail(int NotificationId);

public class SendEmailConsumer(NotificationDbContext db, UserContacts contacts, IEmailSender emails)
    : IConsumer<SendEmail>
{
    public async Task Consume(ConsumeContext<SendEmail> context)
    {
        var ct = context.CancellationToken;
        var notification = await db.Notifications.SingleOrDefaultAsync(n => n.Id == context.Message.NotificationId, ct);
        // Cleared from the bell in the meantime, or already sent
        if (notification is not { EmailStatus: EmailStatus.Pending }) return;

        if (await contacts.FindAsync(notification.UserId, ct) is { } contact)
        {
            await emails.SendAsync(contact, notification, ct);
            notification.EmailStatus = EmailStatus.Sent;
        }
        else
        {
            notification.EmailStatus = null;
        }
        // The email is out, so the status must be stored even while the service is stopping
        await db.SaveChangesAsync(CancellationToken.None);
    }
}

/// <summary>Runs after the last retry. RabbitMQ keeps the message in the send-email_error queue.</summary>
public class SendEmailFailedConsumer(NotificationDbContext db, ILogger<SendEmailFailedConsumer> logger)
    : IConsumer<Fault<SendEmail>>
{
    public async Task Consume(ConsumeContext<Fault<SendEmail>> context)
    {
        var id = context.Message.Message.NotificationId;
        logger.LogError("The email for notification {Id} was not sent: {Reason}",
            id, context.Message.Exceptions.FirstOrDefault()?.Message);
        await db.Notifications.Where(n => n.Id == id).ExecuteUpdateAsync(
            s => s.SetProperty(n => n.EmailStatus, EmailStatus.Failed), context.CancellationToken);
    }
}
