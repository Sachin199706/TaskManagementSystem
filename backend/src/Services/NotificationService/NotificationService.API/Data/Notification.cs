namespace NotificationService.API.Data;

public enum EmailStatus { Pending, Sent, Failed }

public class Notification
{
    public int Id { get; set; }

    /// <summary>RabbitMQ can deliver a message twice. This stops it creating two notifications.</summary>
    public Guid MessageId { get; set; }
    public int UserId { get; set; }
    public required string Type { get; set; }
    public required string Message { get; set; }

    /// <summary>Empty when the task was deleted, so there is nothing to open.</summary>
    public int? TaskId { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }

    /// <summary>Empty when no email is meant to go out for this notification.</summary>
    public EmailStatus? EmailStatus { get; set; }

    public NotificationDto ToDto() => new(Id, Type, Message, TaskId, CreatedAt, IsRead);
}

/// <param name="Id">Empty for an admin alert, which is only shown live and is not stored.</param>
public record NotificationDto(int? Id, string Type, string Message, int? TaskId, DateTime Timestamp, bool Read);
