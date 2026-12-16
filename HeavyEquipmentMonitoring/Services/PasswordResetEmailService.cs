using System.Text;
using System.Text.Encodings.Web;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace HeavyEquipmentMonitoring.Services;

public class PasswordResetEmailService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly PasswordRecoveryService _passwordRecoveryService;
    private readonly ApplicationSettings _applicationSettings;

    public PasswordResetEmailService(
        UserManager<ApplicationUser> userManager,
        IEmailService emailService,
        PasswordRecoveryService passwordRecoveryService,
        IOptions<ApplicationSettings> applicationSettings)
    {
        _userManager = userManager;
        _emailService = emailService;
        _passwordRecoveryService = passwordRecoveryService;
        _applicationSettings = applicationSettings.Value;
    }

    public async Task SendPasswordResetEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        // Retrieve an eligible employee.

        var user = await _passwordRecoveryService.GetEligibleUserAsync(email, cancellationToken);

        if (user == null)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Generate the secure Identity password reset token.

        string token = await _userManager.GeneratePasswordResetTokenAsync(user);

        string encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        // Construct the password reset URL.

        string resetUrl = BuildResetUrl(encodedToken);

        string employeeName = $"{user.FirstName} {user.LastName}".Trim();

        if (string.IsNullOrWhiteSpace(employeeName))
        {
            employeeName = "Employee";
        }

        string htmlMessage = BuildEmailTemplate(employeeName, resetUrl);

        await _emailService.SendEmailAsync(user.Email!, "Reset Your Heavy Equipment Monitoring Password", htmlMessage, cancellationToken);
    }

    private string BuildResetUrl(string encodedToken)
    {
        if (!Uri.TryCreate(
                _applicationSettings.BaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(baseUri.Host) ||
            !string.IsNullOrEmpty(baseUri.Query) ||
            !string.IsNullOrEmpty(baseUri.Fragment) ||
            !string.IsNullOrEmpty(baseUri.UserInfo))
        {
            throw new InvalidOperationException( "A valid HTTPS application base URL is required.");
        }

        string resetPage = baseUri.AbsoluteUri.TrimEnd('/') + "/Identity/Account/ResetPassword";

        return QueryHelpers.AddQueryString(resetPage, "code", encodedToken);
    }

    private static string BuildEmailTemplate(string employeeName, string resetUrl)
    {
        string safeName = HtmlEncoder.Default.Encode(employeeName);

        string safeUrl =  HtmlEncoder.Default.Encode(resetUrl);

        return $"""
            <!DOCTYPE html>
            <html>
            <body style="margin:0;padding:30px;
                         background-color:#0d1521;
                         font-family:Arial,sans-serif;
                         color:#ffffff;">

                <table role="presentation"
                       width="100%"
                       style="max-width:600px;
                              margin:auto;
                              background-color:#1c2532;
                              border:1px solid #34404f;
                              border-radius:10px;">

                    <tr>
                        <td style="padding:25px;
                                   text-align:center;
                                   background-color:#111a27;">

                            <h2 style="color:#ffc229;margin:0;">
                                Heavy Equipment Monitoring
                            </h2>

                            <p style="color:#aab4c0;">
                                Employee Account Security
                            </p>

                        </td>
                    </tr>

                    <tr>
                        <td style="padding:30px;">

                            <h2>Reset Your Password</h2>

                            <p>Hello {safeName},</p>

                            <p>
                                A password reset was requested
                                for your employee account.
                            </p>

                            <p>
                                Select the button below to
                                create a new password.
                            </p>

                            <p style="text-align:center;
                                      margin:35px 0;">

                                <a href="{safeUrl}"
                                   style="background-color:#ffc229;
                                          color:#111a27;
                                          padding:14px 28px;
                                          text-decoration:none;
                                          font-weight:bold;
                                          border-radius:6px;">

                                    Reset Password

                                </a>

                            </p>

                            <p>
                                This link expires after one hour.
                            </p>

                            <p>
                                If you did not request a password
                                reset, you can ignore this email.
                                Your password will remain unchanged.
                            </p>

                            <p style="color:#aab4c0;">
                                If the button does not work,
                                copy the following link into
                                your browser:
                            </p>

                            <p style="word-break:break-all;
                                      color:#ffc229;">

                                {safeUrl}

                            </p>

                        </td>
                    </tr>

                    <tr>
                        <td style="padding:20px;
                                   text-align:center;
                                   background-color:#111a27;
                                   color:#aab4c0;
                                   font-size:12px;">

                            Heavy Equipment Monitoring<br>
                            Automated Account Security Notification

                        </td>
                    </tr>

                </table>

            </body>
            </html>
            """;
    }
}