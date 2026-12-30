using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using HeavyEquipmentMonitoring.Data;
using HeavyEquipmentMonitoring.Services;
using System.Diagnostics;


var builder = WebApplication.CreateBuilder(args);
// DEVELOPMENT DATA PROTECTION CONFIGURATION

if (builder.Environment.IsDevelopment() && OperatingSystem.IsWindows())
{
    string keyDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HeavyEquipmentMonitoring", "DataProtectionKeys");

    Directory.CreateDirectory(keyDirectory);

    builder.Services.AddDataProtection()
        .SetApplicationName("HeavyEquipmentMonitoring")
        .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
        .ProtectKeysWithDpapi()
        .SetDefaultKeyLifetime(TimeSpan.FromDays(90));
}

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlite(connectionString);
    // Prevent sensitive database values from appearing in logs.
    options.EnableSensitiveDataLogging(false);
});
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    // ACCOUNT ACTIVATION

    options.SignIn.RequireConfirmedAccount = true;
    options.User.RequireUniqueEmail = true;

    // ACCOUNT LOCKOUT
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddSignInManager<ApplicationSignInManager>();
// AUTHENTICATION COOKIE CONFIGURATION

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = ".HEM.Authentication";

    options.Cookie.HttpOnly = true;

    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

    options.Cookie.SameSite = SameSiteMode.Lax;

    options.Cookie.IsEssential = true;

    options.ExpireTimeSpan = TimeSpan.FromHours(12);

    options.SlidingExpiration = true;

    options.LoginPath = "/Identity/Account/Login";

    options.LogoutPath = "/Identity/Account/Logout";

    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});

// IDENTITY SECURITY STAMP VALIDATION

builder.Services.Configure<SecurityStampValidatorOptions>(
    options =>
    {
        options.ValidationInterval = TimeSpan.Zero;
    });

builder.Services.Configure<DataProtectionTokenProviderOptions>(
    options =>
    {
        options.TokenLifespan = TimeSpan.FromHours(1);
    });

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Users/AcceptInvitation");
    options.Conventions.AllowAnonymousToPage("/Error");
});
// ACCOUNT SECURITY RATE LIMITING

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>( context =>
            {
                // Only restrict form submissions.

                if (!HttpMethods.IsPost(context.Request.Method))
                {
                    return RateLimitPartition.GetNoLimiter("unrestricted");
                }

                string? area = context.Request.RouteValues["area"]?.ToString();

                string? page = context.Request.RouteValues["page"]?.ToString();

                string endpoint = $"{area}/{page?.TrimStart('/')}";

                endpoint = endpoint.ToLowerInvariant();

                int permitLimit;

                TimeSpan window;

                switch (endpoint)
                {
                    case "/users/acceptinvitation":

                        permitLimit = 10;
                        window = TimeSpan.FromMinutes(5);

                        break;

                    case "identity/account/forgotpassword":

                        permitLimit = 5;
                        window = TimeSpan.FromMinutes(15);

                        break;

                    case "identity/account/resetpassword":

                        permitLimit = 10;
                        window = TimeSpan.FromMinutes(15);

                        break;

                    case "identity/account/login":

                        permitLimit = 10;
                        window = TimeSpan.FromMinutes(5);

                        break;

                    default:

                        return RateLimitPartition.GetNoLimiter("unrestricted");
                }

                string ipAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                string partitionKey = $"{endpoint}:{ipAddress}";

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,

                        Window = window,

                        QueueLimit = 0,

                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,

                        AutoReplenishment = true
                    });
            });

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";

        context.HttpContext.Response.Headers["Cache-Control"] = "no-store";

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            context.HttpContext.Response.Headers["Retry-After"] = Math.Ceiling(retryAfter.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await context.HttpContext.Response.WriteAsync("Too many requests. Please wait before trying again.", cancellationToken);
    };
});
// EMAIL CONFIGURATION
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.Configure<ApplicationSettings>(builder.Configuration.GetSection("ApplicationSettings"));
builder.Services.AddScoped<InvitationEmailService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<UserInvitationService>();
builder.Services.AddScoped<PasswordRecoveryService>();
builder.Services.AddScoped<PasswordResetEmailService>();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<EmailTestService>();
}
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<InvitationTestService>();
}
builder.Services.AddSingleton<InspectionChecklistService>();
builder.Services.AddSingleton<SimulationClock>();
builder.Services.AddScoped<EngineHourService>();
builder.Services.AddScoped<EngineControlService>();
builder.Services.AddScoped<MaintenanceStatusService>();
builder.Services.AddScoped<MaintenanceExpenseService>();
builder.Services.AddScoped<RentalStatusService>();
builder.Services.AddScoped<SafetyHoldService>();
builder.Services.AddHostedService<EngineSimulationService>();
builder.Services.AddHostedService<AlertRetentionService>();

var app = builder.Build();

// TEMPORARY INVITATION SERVICE TESTING

if (Environment.GetEnvironmentVariable("RUN_INVITATION_TESTS") == "1")
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Invitation testing requires Development.");
    }

    using var testScope = app.Services.CreateScope();

    var invitationTestService = testScope.ServiceProvider.GetRequiredService<InvitationTestService>();

    await invitationTestService.RunTestsAsync();

    return;
}

// DEVELOPMENT EMAIL TEST

if (args.Contains("--test-email"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Email testing is only available in Development.");
    }

    using var emailScope = app.Services.CreateScope();

    var emailTestService = emailScope.ServiceProvider.GetRequiredService<EmailTestService>();

    await emailTestService.SendTestEmailAsync();

    Console.WriteLine("Test email sent successfully.");

    return;
}

// Initialize Identity roles

using (var scope = app.Services.CreateScope())
{
    await RoleSeeder.SeedRolesAsync(scope.ServiceProvider);

    if (app.Environment.IsDevelopment())
    {
        await RoleSeeder.SeedAdminAsync(scope.ServiceProvider, app.Configuration["AdminSetup:Email"]);
    }
}

// Initialize the shared simulation clock

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    var simulationClock = scope.ServiceProvider.GetRequiredService<SimulationClock>();

    var settings = await context.SimulationSettings.SingleAsync(s => s.SimulationSettingsID == 1);

    DateTime startingTimeUtc = settings.SimulationTimeUtc.HasValue ? DateTime.SpecifyKind(settings.SimulationTimeUtc.Value, DateTimeKind.Utc) : DateTime.UtcNow;

    simulationClock.Initialize(startingTimeUtc, settings.SimulationSpeed);

    var safetyHoldService = scope.ServiceProvider.GetRequiredService<SafetyHoldService>();

    await safetyHoldService.ImportLegacySafetyAlertsAsync();

    app.Logger.LogInformation("Simulation clock initialized at {Time:O} with speed {Speed}x.", simulationClock.UtcNow, simulationClock.Speed);
}


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
// SAFE ACCOUNT SECURITY REQUEST LOGGING

app.Use(async (context, next) =>
{
    string? area = context.Request.RouteValues["area"]?.ToString();

    string? page = context.Request.RouteValues["page"]?.ToString();

    string endpoint = $"{area}/{page?.TrimStart('/')}";

    endpoint = endpoint.ToLowerInvariant();

    string? securityPage = endpoint switch
    {
        "/users/acceptinvitation" => "/Users/AcceptInvitation",

        "identity/account/forgotpassword" => "/Identity/Account/ForgotPassword",

        "identity/account/resetpassword" => "/Identity/Account/ResetPassword",

        "identity/account/login" => "/Identity/Account/Login",

        _ => null
    };

    if (securityPage == null)
    {
        await next();

        return;
    }

    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("AccountSecurity");

    var stopwatch = Stopwatch.StartNew();

    bool requestFailed = false;

    try
    {
        await next();
    }
    catch
    {
        requestFailed = true;

        throw;
    }
    finally
    {
        stopwatch.Stop();

        if (requestFailed)
        {
            logger.LogWarning(
                "Account security request failed. " +
                "Method: {Method}, Page: {Page}, " +
                "Duration: {Duration} ms.",
                context.Request.Method,
                securityPage,
                stopwatch.ElapsedMilliseconds);
        }
        else
        {
            logger.LogInformation(
                "Account security request completed. " +
                "Method: {Method}, Page: {Page}, " +
                "Status: {StatusCode}, Duration: {Duration} ms.",
                context.Request.Method,
                securityPage,
                context.Response.StatusCode,
                stopwatch.ElapsedMilliseconds);
        }
    }
});

app.UseRateLimiter();

// Disable alternative Identity registration and account confirmation endpoints.

var disabledIdentityPages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "/Account/Register",
    "/Account/RegisterConfirmation",
    "/Account/ConfirmEmail",
    "/Account/ResendEmailConfirmation",
    "/Account/ExternalLogin",
    "/Account/ConfirmEmailChange",
    "/Account/Manage/Email",
    "/Account/Manage/DeletePersonalData",
    "/Account/Manage/ExternalLogins",
    "/Account/Manage/SetPassword"
};

app.Use(async (context, next) =>
{
    string? area = context.Request.RouteValues["area"]?.ToString();

    string? page = context.Request.RouteValues["page"]?.ToString();

    if (string.Equals(area, "Identity", StringComparison.OrdinalIgnoreCase) && page != null && disabledIdentityPages.Contains(page))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;

        return;
    }

    await next();
});

app.UseAuthentication();

// Verify that authenticated employees remain eligible.

app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var userManager = context.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();

        var signInManager = context.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();

        var employee = await userManager.GetUserAsync(context.User);

        if (employee == null || !await signInManager.CanSignInAsync(employee))
        {
            await signInManager.SignOutAsync();

            context.Response.Redirect($"{context.Request.PathBase}/Identity/Account/Login");

            return;
        }
    }

    await next();
});

app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
