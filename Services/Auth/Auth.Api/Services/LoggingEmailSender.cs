namespace Auth.Api.Services;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendConfirmationAsync(string email, string link, CancellationToken ct)
    {
        logger.LogInformation(
            "Confirmation email to {Email}. Link: {Link}",
            email,
            link);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string email, string link, CancellationToken ct)
    {
        logger.LogInformation(
            "Password reset email to {Email}. Link: {Link}",
            email,
            link);
        return Task.CompletedTask;
    }
}
