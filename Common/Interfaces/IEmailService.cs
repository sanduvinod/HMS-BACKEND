using System;
using System.Threading.Tasks;

namespace HMS.Application.Common.Interfaces;

public class EmailDeliveryResult
{
    public bool Success { get; set; }
    public string? MessageId { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public interface IEmailService
{
    Task<EmailDeliveryResult> SendEmailAsync(string toEmail, string subject, string htmlBody, string? textBody = null);
    Task<EmailDeliveryResult> SendOnboardingCredentialsAsync(string toEmail, string hospitalName, string adminUsername, string temporaryPassword, string loginUrl);
    Task<EmailDeliveryResult> SendPasswordResetTokenAsync(string toEmail, string username, string resetToken, string resetUrl);
    Task<EmailDeliveryResult> SendStaffCredentialsAsync(string toEmail, string hospitalName, string staffName, string username, string temporaryPassword, string loginUrl, bool isReset);
    string AppUrl(string path);
}
