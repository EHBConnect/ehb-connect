using ehb_connect.Server.Authorization;
using ehb_connect.Server.Data;
using ehb_connect.Server.Esco;
using ehb_connect.Server.Models;
using ehb_connect.Server.Skills;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ESCO importer: an admin command-line mode (`-- import-esco`), never run on startup and not an
// endpoint (docs/features/skills-model-design.md). EF logs every SQL batch at Information level,
// which would drown the importer's own output. The importer also gets EF's "savepoints are disabled
// because of MARS" warning on every SaveChanges; that's expected: it never retries inside its
// transaction, a failure rolls the whole transaction back.
var runEscoImport = EscoImportCommand.IsRequested(args);
if (runEscoImport)
{
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Transaction", LogLevel.Error);
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Skills API: the cached skill graph and the services behind the skills endpoints
builder.Services.AddSkillsApi(builder.Configuration);

// Identity (decision 0001: interim = MapIdentityApi with cookie login)
builder.Services.AddIdentityApiEndpoints<User>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.Configure<IdentityOptions>(options =>
{
    // R01: minimum 12 characters, no composition rules (ASVS 6.2.1, 6.2.5)
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;

    // R01: lockout after 5 failed logins for 15 minutes (SAT 11)
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;

    options.User.RequireUniqueEmail = true;
});

// R03: hardened session cookie
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
    options.SlidingExpiration = true;

    // API: answer with 401/403 instead of redirecting to a login page (SAT 10)
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

// R03 / SAT 8: compare the stamp in the cookie with the database on every request,
// so a cookie copied before logout is rejected immediately (default is every 30 minutes).
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

// Principle 4 / SAT 10: every endpoint requires login unless marked [AllowAnonymous]
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    // ASVS 8.2.1 / R05: separate admin policy, [Authorize(Policy = Policies.Admin)]
    options.AddPolicy(Policies.Admin, policy => policy
        .RequireAuthenticatedUser()
        .AddRequirements(new AdminRequirement()));
});
// Scoped: the handler reads the user's role from the database through UserManager.
builder.Services.AddScoped<IAuthorizationHandler, AdminRequirementHandler>();

// R14 / SAT 13: generic error responses (ProblemDetails), no stack traces
builder.Services.AddProblemDetails();

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// The importer runs and exits here: the web server, and with it every endpoint, never starts.
if (runEscoImport)
{
    Environment.ExitCode = await EscoImportCommand.RunAsync(app.Services, args);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseDefaultFiles();

// The Angular app itself must load without login (the login page is part of it)
app.MapStaticAssets().AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

// Interim (decision 0001): of all MapIdentityApi endpoints, only cookie login is reachable.
// Everything else (/register, /refresh, /forgotPassword, /manage/*, ...) answers 404,
// and bearer-token login is refused. Replaced later by our own /api/auth/login and /logout.
app.MapIdentityApi<User>()
    .AllowAnonymous()
    .AddEndpointFilter(async (context, next) =>
    {
        var request = context.HttpContext.Request;

        if (!request.Path.Equals("/login", StringComparison.OrdinalIgnoreCase))
        {
            return Results.NotFound();
        }

        if (!string.Equals(request.Query["useCookies"], "true", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem(
                detail: "Use cookie login: POST /login?useCookies=true",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return await next(context);
    });

app.MapControllers();

app.MapFallbackToFile("/index.html").AllowAnonymous();

app.Run();
