using System.Globalization;
using System.Text.Encodings.Web;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace HeavyEquipmentMonitoring.Services;

public class InvitationEmailService
{
    private readonly IEmailService _emailService;
    private readonly ApplicationSettings _settings;

    public InvitationEmailService( IEmailService emailService, IOptions<ApplicationSettings> settings)
    {
        _emailService = emailService;
        _settings = settings.Value;
    }

    public async Task SendInvitationAsync(ApplicationUser user, InvitationCreationResult invitation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(invitation);

        if (user.IsDeleted || user.EmailConfirmed || !string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            throw new InvalidOperationException( "This account cannot receive an invitation.");
        }

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new InvalidOperationException("Employee email address is required.");
        }

        if (string.IsNullOrWhiteSpace(invitation.Token))
        {
            throw new InvalidOperationException("Invitation token is required.");
        }

        if (invitation.ExpiresAt <= DateTime.UtcNow)
        {
            throw new InvalidOperationException("The invitation has expired.");
        }

        string invitationUrl = BuildInvitationUrl(invitation.Token);

        string employeeName =  $"{user.FirstName} {user.LastName}".Trim();

        if (string.IsNullOrWhiteSpace(employeeName))
        {
            employeeName = "Employee";
        }

        string subject = "Activate Your Heavy Equipment Monitoring Account";

        string htmlMessage = BuildEmailTemplate( employeeName, invitationUrl, invitation.ExpiresAt);

        await _emailService.SendEmailAsync( user.Email, subject, htmlMessage, cancellationToken);
    }

    private string BuildInvitationUrl(string token)
    {
        if (!Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out Uri? baseUri))
        {
            throw new InvalidOperationException("Application BaseUrl is not configured correctly.");
        }

        if (baseUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Invitation links must use HTTPS.");
        }

        if (!string.IsNullOrEmpty(baseUri.Query) ||
            !string.IsNullOrEmpty(baseUri.Fragment) ||
            !string.IsNullOrEmpty(baseUri.UserInfo))
        {
            throw new InvalidOperationException("Application BaseUrl contains invalid components.");
        }

        string invitationPage = $"{baseUri.AbsoluteUri.TrimEnd('/')}/Users/AcceptInvitation";

        return QueryHelpers.AddQueryString(invitationPage, "token", token);
    }

    private static string BuildEmailTemplate( string employeeName, string invitationUrl, DateTime expiresAt)
    {
        var encoder = HtmlEncoder.Default;

        string safeName = encoder.Encode(employeeName);

        string safeUrl = encoder.Encode(invitationUrl);

        var centralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        DateTime expirationUtc = DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc);

        DateTime centralExpiration = TimeZoneInfo.ConvertTimeFromUtc(expirationUtc, centralTimeZone);

        string timeZoneLabel = centralTimeZone.IsDaylightSavingTime(centralExpiration) ? "CDT" : "CST";

        string expirationText = centralExpiration.ToString("MMMM d, yyyy 'at' h:mm tt", CultureInfo.InvariantCulture) + $" {timeZoneLabel}";

        string safeExpiration = encoder.Encode(expirationText);

        return $"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="UTF-8">
            <meta name="viewport" content="width=device-width, initial-scale=1.0">
            <title>Activate Your Account</title>
        </head>

        <body style="
            margin:0;
            padding:20px;
            background-color:#0d1521;
            font-family:Arial,sans-serif;
            color:#e5e7eb;">

            <table role="presentation"
                   width="100%"
                   cellspacing="0"
                   cellpadding="0">
                <tr>
                    <td align="center">

                        <table role="presentation"
                               width="100%"
                               cellspacing="0"
                               cellpadding="0"
                               style="
                                   max-width:600px;
                                   background-color:#1c2532;
                                   border:1px solid #34404f;
                                   border-radius:10px;">

                            <tr>
                                <td align="center"
                                    style="
                                        padding:30px 20px;
                                        background-color:#111a27;
                                        border-bottom:3px solid #ffc229;">

                                    <h1 style="
                                        margin:0;
                                        color:#ffc229;
                                        font-size:24px;">
                                        HEAVY EQUIPMENT MONITORING
                                    </h1>

                                    <p style="
                                        margin:10px 0 0;
                                        color:#a0a9b5;
                                        font-size:13px;">
                                        Equipment Inventory Management System
                                    </p>
                                </td>
                            </tr>

                            <tr>
                                <td style="padding:30px;">

                                    <h2 style="
                                        color:#ffffff;
                                        margin-top:0;">
                                        Welcome, {safeName}!
                                    </h2>

                                    <p style="line-height:1.6;">
                                        Your administrator has created
                                        an account for you in the Heavy
                                        Equipment Monitoring system.
                                    </p>

                                    <p style="line-height:1.6;">
                                        To get started, activate your
                                        account and create your password
                                        using the button below.
                                    </p>

                                    <table role="presentation"
                                           width="100%"
                                           cellspacing="0"
                                           cellpadding="0">
                                        <tr>
                                            <td align="center"
                                                style="padding:25px 0;">

                                                <a href="{safeUrl}"
                                                   style="
                                                       display:inline-block;
                                                       background-color:#ffc229;
                                                       color:#111a27;
                                                       padding:15px 35px;
                                                       border-radius:6px;
                                                       font-weight:bold;
                                                       text-decoration:none;">
                                                    Activate Account
                                                </a>

                                            </td>
                                        </tr>
                                    </table>

                                    <table role="presentation"
                                           width="100%"
                                           cellspacing="0"
                                           cellpadding="0"
                                           style="
                                               background-color:#111a27;
                                               border-left:4px solid #ffc229;">
                                        <tr>
                                            <td style="padding:18px;">

                                                <strong style="color:#ffc229;">
                                                    Invitation Expiration
                                                </strong>

                                                <p style="
                                                    margin-bottom:0;
                                                    line-height:1.6;">
                                                    This invitation expires
                                                    on {safeExpiration}.
                                                    It can only be used once.
                                                </p>

                                            </td>
                                        </tr>
                                    </table>

                                    <p style="line-height:1.6;">
                                        If your invitation expires,
                                        please contact your administrator
                                        to request a new invitation.
                                    </p>

                                    <p style="
                                        color:#a0a9b5;
                                        line-height:1.6;
                                        font-size:13px;">
                                        If you were not expecting this
                                        invitation, you may safely ignore
                                        this email.
                                    </p>

                                    <hr style="
                                        border:0;
                                        border-top:1px solid #34404f;
                                        margin:25px 0;">

                                    <p style="
                                        color:#a0a9b5;
                                        font-size:12px;">
                                        Having trouble with the button?
                                        Copy and paste the following
                                        link into your browser:
                                    </p>

                                    <p style="
                                        color:#ffc229;
                                        font-size:12px;
                                        word-break:break-all;">
                                        <a href="{safeUrl}"
                                           style="color:#ffc229;">
                                            {safeUrl}
                                        </a>
                                    </p>

                                </td>
                            </tr>

                            <tr>
                                <td align="center"
                                    style="
                                        background-color:#111a27;
                                        padding:20px;
                                        color:#a0a9b5;
                                        font-size:12px;">

                                    <p>Heavy Equipment Monitoring</p>

                                    <p>
                                        Automated email.
                                        Please do not reply.
                                    </p>

                                </td>
                            </tr>

                        </table>

                    </td>
                </tr>
            </table>

        </body>
        </html>
        """;
    }
}