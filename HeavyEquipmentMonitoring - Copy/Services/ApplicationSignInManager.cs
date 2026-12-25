using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HeavyEquipmentMonitoring.Services;

public class ApplicationSignInManager
    : SignInManager<ApplicationUser>
{
    public ApplicationSignInManager(
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<ApplicationUser>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation)
        : base(
            userManager,
            contextAccessor,
            claimsFactory,
            optionsAccessor,
            logger,
            schemes,
            confirmation)
    {
    }

    public override async Task<bool> CanSignInAsync(ApplicationUser user)
    {
        // Removed employees cannot sign in.

        if (user.IsDeleted)
        {
            return false;
        }

        // Employees must complete account activation.

        if (!user.EmailConfirmed)
        {
            return false;
        }

        // Employees must have a configured password.

        if (string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return false;
        }

        // Preserve the standard Identity sign-in checks.

        return await base.CanSignInAsync(user);
    }
}