using System.Net;
using Microsoft.Extensions.Options;
using NotificationService.API.Data;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace NotificationService.API.Emails;

public interface IEmailSender
{
    Task SendAsync(UserContact to, Notification notification, CancellationToken ct);
}

public class SendGridEmailSender(HttpClient http, IOptions<EmailOptions> options, IConfiguration configuration)
    : IEmailSender
{
    public async Task SendAsync(UserContact to, Notification notification, CancellationToken ct)
    {
        var client = new SendGridClient(http, new SendGridClientOptions
        {
            ApiKey = options.Value.ApiKey,
            Host = options.Value.Host
        });
        var link = $"{configuration["App:Url"]?.TrimEnd('/')}/tasks/{notification.TaskId}";
        var text = $"Hi {to.DisplayName},\n\n{notification.Message}\n\nOpen the task: {link}";

        // People choose their own names and titles, so these must not be able to add HTML
        var html = $"""
            <div style="font-family:Arial,sans-serif;font-size:15px;color:#1e293b">
              <p>Hi {WebUtility.HtmlEncode(to.DisplayName)},</p>
              <p>{WebUtility.HtmlEncode(notification.Message)}</p>
              <p><a href="{WebUtility.HtmlEncode(link)}" style="background:#3b82f6;color:#ffffff;padding:10px 18px;border-radius:6px;text-decoration:none">Open the task</a></p>
            </div>
            """;
        var email = MailHelper.CreateSingleEmail(new EmailAddress(options.Value.From, "Task Manager"),
            new EmailAddress(to.Email, to.DisplayName), notification.Message, text, html);

        var response = await client.SendEmailAsync(email, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"SendGrid answered {(int)response.StatusCode}: {await response.Body.ReadAsStringAsync(ct)}");
    }
}
