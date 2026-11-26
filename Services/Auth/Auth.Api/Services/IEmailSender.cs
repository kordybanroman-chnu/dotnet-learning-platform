namespace Auth.Api.Services;

public interface IEmailSender
{
    Task SendConfirmationAsync(string email, string link, CancellationToken ct);
    Task SendPasswordResetAsync(string email, string link, CancellationToken ct);
}
