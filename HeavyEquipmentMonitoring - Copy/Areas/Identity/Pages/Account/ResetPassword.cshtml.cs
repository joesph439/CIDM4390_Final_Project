using System.ComponentModel.DataAnnotations;
using System.Text;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Models;
using HeavyEquipmentMonitoring.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace HeavyEquipmentMonitoring.Areas.Identity.Pages.Account;

[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ResetPasswordModel : PageModel
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly PasswordRecoveryService _passwordRecoveryService;
    private readonly ILogger<ResetPasswordModel> _logger;

    public ResetPasswordModel( ApplicationDbContext context, UserManager<ApplicationUser> userManager, PasswordRecoveryService passwordRecoveryService, ILogger<ResetPasswordModel> logger)
    {
        _context = context;
        _userManager = userManager;
        _passwordRecoveryService = passwordRecoveryService;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();
    public bool IsResetLinkAvailable { get; private set; }
    public string ResetMessage { get; private set; } = string.Empty;
    public class InputModel
    {
        [Required]
        [EmailAddress]
        [StringLength(256)]
        [Display(Name = "Email Address")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(256)]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string Password { get; set; } = string.Empty;

        [Required]
        [StringLength(256)]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required]
        [StringLength(4096)]
        public string Code { get; set; } = string.Empty;
    }

    public IActionResult OnGet(string? code)
    {
        ApplySecurityHeaders();

        if (User.Identity?.IsAuthenticated == true)
        {
            ResetMessage = "Please sign out before resetting your password.";

            return Page();
        }

        if (!TryDecodeToken(code, out _))
        {
            SetInvalidLink();

            return Page();
        }

        Input.Code = code!;

        IsResetLinkAvailable = true;

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        ApplySecurityHeaders();

        if (User.Identity?.IsAuthenticated == true)
        {
            ResetMessage = "Please sign out before resetting your password.";

            ClearPasswordFields();

            return Page();
        }

        if (!TryDecodeToken(Input.Code, out string token))
        {
            SetInvalidLink();

            ClearPasswordFields();

            return Page();
        }

        IsResetLinkAvailable = true;

        if (!ModelState.IsValid)
        {
            ClearPasswordFields();

            return Page();
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            // Revalidate employee eligibility inside
            // the password reset transaction.

            var user = await _passwordRecoveryService.GetEligibleUserAsync(Input.Email.Trim(), cancellationToken);

            if (user == null)
            {
                await transaction.RollbackAsync(cancellationToken);

                SetInvalidLink();

                ClearPasswordFields();

                return Page();
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Identity verifies the token, expiration,
            // employee association and password requirements.

            var result = await _userManager.ResetPasswordAsync(
                user,
                token,
                Input.Password);

            if (!result.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);

                _context.ChangeTracker.Clear();

                var passwordErrors = result.Errors
                    .Where(error => error.Code.StartsWith(
                        "Password",
                        StringComparison.Ordinal))
                    .ToList();

                if (passwordErrors.Count > 0)
                {
                    foreach (var error in passwordErrors)
                    {
                        ModelState.AddModelError("Input.Password", error.Description);
                    }
                }
                else
                {
                    SetInvalidLink();
                }

                ClearPasswordFields();

                return Page();
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _context.ChangeTracker.Clear();

            throw;
        }
        catch (Exception ex)
        {
            _context.ChangeTracker.Clear();

            _logger.LogWarning("Password reset could not be completed. " + "Error type: {ErrorType}", ex.GetType().Name);

            ModelState.AddModelError(string.Empty, "Unable to reset your password. " + "Please try again or request a new reset link.");

            ClearPasswordFields();

            return Page();
        }

        return RedirectToPage("./ResetPasswordConfirmation");
    }

    private static bool TryDecodeToken( string? code, out string token)
    {
        token = string.Empty;

        if (string.IsNullOrWhiteSpace(code) || code.Length > 4096)
        {
            return false;
        }

        try
        {
            byte[] decodedBytes = WebEncoders.Base64UrlDecode(code);

            // Reject noncanonical Base64 URL representations.

            if (!string.Equals( WebEncoders.Base64UrlEncode(decodedBytes), code, StringComparison.Ordinal))
            {
                return false;
            }

            token = new UTF8Encoding(false, true).GetString(decodedBytes);

            return !string.IsNullOrWhiteSpace(token);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    private void SetInvalidLink()
    {
        IsResetLinkAvailable = false;

        ResetMessage = "This password reset request is invalid, " + "expired, or no longer available. " + "Please request a new password reset link.";

        Input.Code = string.Empty;

        ModelState.Remove("Input.Code");
    }

    private void ClearPasswordFields()
    {
        Input.Password = string.Empty;

        Input.ConfirmPassword = string.Empty;

        ModelState.SetModelValue( "Input.Password", string.Empty, string.Empty);

        ModelState.SetModelValue("Input.ConfirmPassword", string.Empty, string.Empty);
    }

    private void ApplySecurityHeaders()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";

        Response.Headers["X-Robots-Tag"] = "noindex, nofollow, noarchive";

        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
    }
}