using System.ComponentModel.DataAnnotations;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace HeavyEquipmentMonitoring.Areas.Identity.Pages.Account;

[AllowAnonymous]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class LoginModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public LoginModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), StringLength(256)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Remember me")]
        public bool RememberMe { get; set; }
    }

    public IActionResult OnGet(string? returnUrl = null)
    {
        ApplySecurityHeaders();
        ReturnUrl = GetSafeReturnUrl(returnUrl);

        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect(ReturnUrl!);

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        ApplySecurityHeaders();
        ReturnUrl = GetSafeReturnUrl(ReturnUrl);

        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect(ReturnUrl!);

        if (!ModelState.IsValid) return Page();

        var employee = await _userManager.FindByEmailAsync(Input.Email.Trim());
        if (employee != null)
        {
            // Custom ApplicationSignInManager already rejects removed and unactivated accounts.
            var result = await _signInManager.PasswordSignInAsync(employee, Input.Password,
                Input.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
                return LocalRedirect(ReturnUrl!);

            if (result.RequiresTwoFactor)
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl, RememberMe = Input.RememberMe });
        }

        // Do not disclose whether an address exists, is removed, or is locked.
        ModelState.AddModelError(string.Empty, "Unable to sign in. Verify your email and password or contact your administrator.");
        Input.Password = string.Empty;
        ModelState.SetModelValue("Input.Password", string.Empty, string.Empty);
        return Page();
    }

    private string GetSafeReturnUrl(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? returnUrl! : (Url.Content("~/") ?? "/");

    private void ApplySecurityHeaders()
    {
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
}
