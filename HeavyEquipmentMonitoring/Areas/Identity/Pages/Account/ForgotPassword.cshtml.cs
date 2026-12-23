using System.ComponentModel.DataAnnotations;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HeavyEquipmentMonitoring.Areas.Identity.Pages.Account;

[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ForgotPasswordModel : PageModel
{
    private readonly PasswordResetEmailService  _passwordResetEmailService;
    private readonly ILogger<ForgotPasswordModel> _logger;
    public ForgotPasswordModel( PasswordResetEmailService passwordResetEmailService, ILogger<ForgotPasswordModel> logger)
    {
        _passwordResetEmailService = passwordResetEmailService;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required]
        [EmailAddress]
        [StringLength(256)]
        [Display(Name = "Email Address")]
        public string Email { get; set; } = string.Empty;
    }

    public IActionResult OnGet()
    {
        ApplySecurityHeaders();

        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Account/Manage/ChangePassword", new { area = "Identity" });
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        ApplySecurityHeaders();

        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Account/Manage/ChangePassword", new { area = "Identity" });
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            await _passwordResetEmailService.SendPasswordResetEmailAsync(Input.Email.Trim(), cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Do not log email addresses or reset tokens.

            _logger.LogWarning("Password recovery delivery could not be completed. " + "Error type: {ErrorType}", ex.GetType().Name);
        }

        // Always return the same confirmation for valid input.

        return RedirectToPage("./ForgotPasswordConfirmation");
    }

    private void ApplySecurityHeaders()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";

        Response.Headers["X-Robots-Tag"] = "noindex, nofollow, noarchive";

        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
    }
}