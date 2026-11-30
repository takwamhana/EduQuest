namespace EduQuest.Web.Services;

public interface IAccountEmailSender
{
    Task SendPasswordResetLinkAsync(string email, string resetLink);
}

/// <summary>
/// No SMTP provider is configured for EduQuest yet. In Development the reset link is written to the
/// server log so the flow can be tested end to end; in other environments nothing is sent and a
/// warning is logged. Replace this class with a real email provider before production use.
/// </summary>
public sealed class LoggingAccountEmailSender : IAccountEmailSender
{
    private readonly ILogger<LoggingAccountEmailSender> _logger;
    private readonly IWebHostEnvironment _environment;

    public LoggingAccountEmailSender(ILogger<LoggingAccountEmailSender> logger, IWebHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public Task SendPasswordResetLinkAsync(string email, string resetLink)
    {
        if (_environment.IsDevelopment())
        {
            _logger.LogWarning("DEVELOPMENT ONLY — password reset link (no email provider configured): {Link}", resetLink);
        }
        else
        {
            _logger.LogWarning("A password reset was requested but no email provider is configured; no email was sent.");
        }

        return Task.CompletedTask;
    }
}
