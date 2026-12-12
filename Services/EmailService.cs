using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using System.Linq;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HMS.Application.Services;

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;
    private readonly IAppDbContext? _db;
    private (string Name, string Email, string Phone)? _brand;

    public EmailService(IConfiguration config, ILogger<EmailService> logger, IAppDbContext? db = null)
    {
        _config = config;
        _logger = logger;
        _db = db;
    }

    private async Task<(string Name, string Email, string Phone)> BrandAsync()
    {
        if (_brand.HasValue) return _brand.Value;
        var row = _db == null ? null : await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync();
        _brand = ((row?.PlatformName ?? "").Trim(), (row?.SupportEmail ?? "").Trim(), (row?.SupportPhone ?? "").Trim());
        return _brand.Value;
    }

    private async Task<string> FooterHtmlAsync()
    {
        var b = await BrandAsync();
        string E(string s) => WebUtility.HtmlEncode(s);
        var contact = string.Join(" · ", new[] { b.Email, b.Phone }.Where(s => s.Length > 0).Select(E));
        var lines = "";
        if (b.Name.Length > 0) lines += $"<p>&copy; {DateTime.UtcNow.Year} {E(b.Name)}</p>";
        if (contact.Length > 0) lines += $"<p>Support: {contact}</p>";
        return lines;
    }

    internal static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "(none)";
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : email[0] + "***" + email[at..];
    }

    public async Task<EmailDeliveryResult> SendEmailAsync(string toEmail, string subject, string htmlBody, string? textBody = null)
    {
        var result = new EmailDeliveryResult();

        if (string.IsNullOrWhiteSpace(toEmail))
        {
            result.Success = false;
            result.ErrorMessage = "Recipient email address is missing.";
            return result;
        }

        var host = _config["Email:Smtp:Host"];
        var devLogOnly = _config.GetValue<bool>("Email:DevLogOnly", true);

        if (string.IsNullOrWhiteSpace(host) || devLogOnly)
        {
            result.Success = true;
            result.MessageId = $"DEV-MSG-{Guid.NewGuid():N}";
            _logger.LogInformation("[EMAIL DELIVERY SIMULATED] To: {To} | Subject: {Subject} | MessageId: {MessageId}", MaskEmail(toEmail), subject, result.MessageId);
            return result;
        }

        try
        {
            var port = _config.GetValue<int>("Email:Smtp:Port", 587);
            var username = _config["Email:Smtp:Username"];
            var password = _config["Email:Smtp:Password"];
            var fromEmail = _config["Email:FromEmail"] ?? username
                ?? throw new InvalidOperationException("Set Email:FromEmail (or Email:Smtp:Username) to send email.");
            var fromName = _config["Email:FromName"] ?? (await BrandAsync()).Name;
            var enableSsl = _config.GetValue<bool>("Email:Smtp:EnableSsl", true);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false
            };

            if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
            {
                client.Credentials = new NetworkCredential(username, password);
            }

            var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            mail.To.Add(toEmail);

            await client.SendMailAsync(mail);

            result.Success = true;
            result.MessageId = $"SMTP-{Guid.NewGuid():N}";
            _logger.LogInformation("[EMAIL DISPATCHED] Successfully sent email to {To} with Subject '{Subject}'", MaskEmail(toEmail), subject);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
            _logger.LogError(ex, "[EMAIL DISPATCH FAILED] Failed to send email to {To}: {Error}", MaskEmail(toEmail), ex.Message);
        }

        return result;
    }

    public string AppUrl(string path)
    {
        var baseUrl = (_config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');
        return baseUrl + "/" + (path ?? string.Empty).TrimStart('/');
    }

    public async Task<EmailDeliveryResult> SendStaffCredentialsAsync(
        string toEmail,
        string hospitalName,
        string staffName,
        string username,
        string temporaryPassword,
        string loginUrl,
        bool isReset)
    {
        string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        var footer = await FooterHtmlAsync();
        var subject = isReset
            ? $"Your {hospitalName} HMS password has been reset"
            : $"Your {hospitalName} HMS login";
        var intro = isReset
            ? "Your password for the hospital system has been reset by your administrator."
            : "A login for the hospital system has been created for you.";
        var htmlBody = $@"
<!DOCTYPE html>
<html>
<head><meta charset='utf-8'></head>
<body style=""font-family:-apple-system,'Segoe UI',Roboto,Arial,sans-serif;background:#f8fafc;color:#0f172a;margin:0;padding:24px;"">
  <div style=""max-width:560px;margin:0 auto;background:#ffffff;border:1px solid #e2e8f0;border-radius:12px;padding:28px;"">
    <h2 style=""margin:0 0 16px;font-size:19px;"">{E(hospitalName)}</h2>
    <p>Dear {E(string.IsNullOrWhiteSpace(staffName) ? username : staffName)},</p>
    <p>{intro}</p>
    <div style=""background:#f1f5f9;border:1px solid #cbd5e1;border-radius:8px;padding:16px;margin:18px 0;font-family:monospace;font-size:14px;line-height:1.8;"">
      Sign-in page: {E(loginUrl)}<br>
      Username: <strong>{E(username)}</strong><br>
      Temporary password: <strong>{E(temporaryPassword)}</strong>
    </div>
    <p style=""background:#fffbeb;border:1px solid #fef3c7;color:#b45309;padding:12px;border-radius:6px;font-size:13px;"">
      You will be asked to choose your own password when you first sign in. Do not share this email.
    </p>
    <p style=""text-align:center;""><a href='{E(loginUrl)}' style=""display:inline-block;background:#0284c7;color:#ffffff;padding:12px 22px;border-radius:6px;text-decoration:none;font-weight:600;"">Sign in</a></p>
    <p style=""font-size:12px;color:#64748b;border-top:1px solid #e2e8f0;padding-top:14px;"">If you did not expect this email, please contact your hospital administrator.</p>
    <div style=""font-size:12px;color:#64748b;"">{footer}</div>
  </div>
</body>
</html>";
        return await SendEmailAsync(toEmail, subject, htmlBody);
    }

    public async Task<EmailDeliveryResult> SendOnboardingCredentialsAsync(
        string toEmail,
        string hospitalName,
        string adminUsername,
        string temporaryPassword,
        string loginUrl)
    {
        var brand = await BrandAsync();
        var title = WebUtility.HtmlEncode(brand.Name.Length > 0 ? brand.Name : hospitalName);
        var footer = await FooterHtmlAsync();
        var subject = $"Your access credentials for {hospitalName}";
        var htmlBody = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background-color: #f8fafc; color: #0f172a; margin: 0; padding: 24px; }}
        .card {{ max-width: 580px; margin: 0 auto; background: #ffffff; border: 1px solid #e2e8f0; border-radius: 12px; padding: 32px; box-shadow: 0 4px 12px rgba(15,23,42,0.05); }}
        .header {{ border-bottom: 2px solid #0284c7; padding-bottom: 16px; margin-bottom: 24px; }}
        .header h1 {{ margin: 0; font-size: 20px; color: #0e1224; }}
        .cred-box {{ background: #f1f5f9; border: 1px solid #cbd5e1; border-radius: 8px; padding: 18px; margin: 20px 0; font-family: monospace; font-size: 14px; }}
        .cred-row {{ display: flex; justify-content: space-between; margin-bottom: 8px; }}
        .cred-label {{ color: #64748b; font-weight: normal; }}
        .cred-val {{ font-weight: bold; color: #0f172a; }}
        .btn {{ display: inline-block; background: #0284c7; color: #ffffff !important; padding: 12px 24px; border-radius: 6px; text-decoration: none; font-weight: 600; margin-top: 16px; }}
        .footer {{ font-size: 12px; color: #64748b; margin-top: 24px; border-top: 1px solid #e2e8f0; padding-top: 16px; line-height: 1.5; }}
        .warning {{ background: #fffbeb; border: 1px solid #fef3c7; color: #b45309; padding: 12px; border-radius: 6px; font-size: 13px; margin-top: 16px; }}
    </style>
</head>
<body>
    <div class='card'>
        <div class='header'>
            <h1>{title}</h1>
        </div>
        <p>Dear Administrator,</p>
        <p>Your hospital organization <strong>{hospitalName}</strong> has been successfully provisioned on the platform.</p>
        <p>Below are your initial administrative access credentials:</p>
        <div class='cred-box'>
            <div class='cred-row'><span class='cred-label'>Login URL:</span> <span class='cred-val'>{loginUrl}</span></div>
            <div class='cred-row'><span class='cred-label'>Admin Username:</span> <span class='cred-val'>{adminUsername}</span></div>
            <div class='cred-row'><span class='cred-label'>One-Time Temporary Password:</span> <span class='cred-val'>{temporaryPassword}</span></div>
        </div>
        <div class='warning'>
            <strong>Security Notice:</strong> This is a temporary one-time credential valid for 72 hours. You will be required to create your own secure personal password upon your first login.
        </div>
        <p style='text-align: center;'>
            <a href='{loginUrl}' class='btn'>Log In to Hospital Workspace</a>
        </p>
        <div class='footer'>
            <p>If you did not request this hospital setup, please contact the Platform Super Admin immediately.</p>
            {footer}
        </div>
    </div>
</body>
</html>";

        return await SendEmailAsync(toEmail, subject, htmlBody);
    }

    public async Task<EmailDeliveryResult> SendPasswordResetTokenAsync(
        string toEmail,
        string username,
        string resetToken,
        string resetUrl)
    {
        var brand = await BrandAsync();
        var footer = await FooterHtmlAsync();
        var subject = brand.Name.Length > 0 ? $"Password reset request — {brand.Name}" : "Password reset request";
        var accountOf = brand.Name.Length > 0 ? WebUtility.HtmlEncode(brand.Name) + " account" : "account";
        var htmlBody = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; background-color: #f8fafc; color: #0f172a; margin: 0; padding: 24px; }}
        .card {{ max-width: 580px; margin: 0 auto; background: #ffffff; border: 1px solid #e2e8f0; border-radius: 12px; padding: 32px; box-shadow: 0 4px 12px rgba(15,23,42,0.05); }}
        .header {{ border-bottom: 2px solid #0284c7; padding-bottom: 16px; margin-bottom: 24px; }}
        .header h1 {{ margin: 0; font-size: 20px; color: #0e1224; }}
        .token-box {{ background: #f1f5f9; border: 1px solid #cbd5e1; border-radius: 8px; padding: 18px; margin: 20px 0; text-align: center; }}
        .token-val {{ font-family: monospace; font-size: 22px; font-weight: bold; letter-spacing: 4px; color: #0e1224; }}
        .btn {{ display: inline-block; background: #0284c7; color: #ffffff !important; padding: 12px 24px; border-radius: 6px; text-decoration: none; font-weight: 600; margin-top: 16px; }}
        .footer {{ font-size: 12px; color: #64748b; margin-top: 24px; border-top: 1px solid #e2e8f0; padding-top: 16px; line-height: 1.5; }}
    </style>
</head>
<body>
    <div class='card'>
        <div class='header'>
            <h1>Password Reset Verification</h1>
        </div>
        <p>Hello <strong>{username}</strong>,</p>
        <p>A request was received to reset your password for your {accountOf}.</p>
        <p>Your one-time password reset token is:</p>
        <div class='token-box'>
            <div class='token-val'>{resetToken}</div>
        </div>
        <p style='text-align: center;'>
            <a href='{resetUrl}' class='btn'>Reset Your Password</a>
        </p>
        <p style='font-size: 13px; color: #64748b;'>This link and token are valid for <strong>30 minutes</strong> and can only be used once. If you did not request this change, you can safely ignore this email.</p>
        <div class='footer'>
            {footer}
        </div>
    </div>
</body>
</html>";

        return await SendEmailAsync(toEmail, subject, htmlBody);
    }
}
