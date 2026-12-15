using HeavyEquipmentMonitoring.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace HeavyEquipmentMonitoring.Services;

public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<EmailService> _logger;
    private readonly IWebHostEnvironment _environment;
    public EmailService(IOptions<EmailSettings> settings, ILogger<EmailService> logger, IWebHostEnvironment environment)
    {
        _settings = settings.Value;
        _logger = logger;
        _environment = environment;
    }

    public async Task SendEmailAsync(
        string recipientEmail,
        string subject,
        string htmlMessage,
        CancellationToken cancellationToken = default)
    {
        ValidateSettings();

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            throw new ArgumentException("Recipient email is required.", nameof(recipientEmail));
        }

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new ArgumentException("Email subject is required.", nameof(subject));
        }

        if (string.IsNullOrWhiteSpace(htmlMessage))
        {
            throw new ArgumentException("Email message is required.", nameof(htmlMessage));
        }

        MimeKit.MimeMessage message = new MimeKit.MimeMessage();

        message.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderEmail));

        message.To.Add(MailboxAddress.Parse(recipientEmail));

        message.Subject = subject;

        message.Body = new BodyBuilder
        {
            HtmlBody = htmlMessage
        }.ToMessageBody();

        using var client = new MailKit.Net.Smtp.SmtpClient();

        client.Timeout = 15000;

        var securityOption = _settings.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;

        try
        {
            await client.ConnectAsync(
                _settings.SmtpHost,
                _settings.SmtpPort,
                securityOption,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(_settings.Username))
            {
                await client.AuthenticateAsync( _settings.Username, _settings.Password, cancellationToken);
            }

            var request = new MailKit.SendRequest(message);

            await client.SendAsync(request, cancellationToken);

            _logger.LogInformation("Email accepted by SMTP server.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("SMTP email delivery failed.");

            throw;
        }
        finally
        {
            if (client.IsConnected)
            {
                try
                {
                    await client.DisconnectAsync(true, CancellationToken.None);
                }
                catch (Exception)
                {
                    _logger.LogWarning("SMTP connection could not be closed gracefully.");
                }
            }
        }
    }

    private void ValidateSettings()
    {
        if (string.IsNullOrWhiteSpace(_settings.SmtpHost))
        {
            throw new InvalidOperationException("SMTP host is not configured.");
        }

        if (_settings.SmtpPort < 1 || _settings.SmtpPort > 65535)
        {
            throw new InvalidOperationException("SMTP port is invalid.");
        }

        if (!MailboxAddress.TryParse( _settings.SenderEmail, out _))
        {
            throw new InvalidOperationException( "Sender email is invalid.");
        }

        bool hasUsername = !string.IsNullOrWhiteSpace(_settings.Username);

        bool hasPassword = !string.IsNullOrWhiteSpace(_settings.Password);

        if (hasUsername != hasPassword)
        {
            throw new InvalidOperationException( "SMTP username and password must be configured together.");
        }

        if (!_settings.UseStartTls)
        {
            bool isLocalHost =
                string.Equals(
                    _settings.SmtpHost, "localhost", StringComparison.OrdinalIgnoreCase)
                || _settings.SmtpHost == "127.0.0.1"
                || _settings.SmtpHost == "::1";

            if (!_environment.IsDevelopment() ||
                !isLocalHost)
            {
                throw new InvalidOperationException("Unencrypted SMTP is only permitted for local development.");
            }

            if (hasUsername || hasPassword)
            {
                throw new InvalidOperationException("SMTP credentials cannot be sent over an unencrypted connection.");
            }
        }
    }
}