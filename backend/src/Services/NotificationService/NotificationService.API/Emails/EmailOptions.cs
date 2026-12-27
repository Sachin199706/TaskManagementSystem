namespace NotificationService.API.Emails;

/// <summary>Emails are only sent when a SendGrid key is set. Everything else works without one.</summary>
public class EmailOptions
{
    public string? ApiKey { get; set; }

    /// <summary>The address that SendGrid has verified as yours.</summary>
    public string? From { get; set; }

    /// <summary>Use https://api.eu.sendgrid.com for an account in the EU region.</summary>
    public string Host { get; set; } = "https://api.sendgrid.com";

    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey);
}
