using System.Threading.RateLimiting;
using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Database: MySQL through EF Core (Oracle's official MySql.EntityFrameworkCore provider).
// The "Testing" environment (xUnit integration tests) registers SQLite instead.
// ---------------------------------------------------------------------------
if (!builder.Environment.IsEnvironment("Testing"))
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseMySQL(connectionString));
}

// ---------------------------------------------------------------------------
// ASP.NET Core Identity: hashed passwords, lockout, roles.
// ---------------------------------------------------------------------------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

// Every POST/PUT/DELETE in the app requires a valid anti-forgery token (forms + AJAX header).
builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// ---------------------------------------------------------------------------
// Rate limiting: stops the public contact form from being spammed.
// Over the limit → 429 Too Many Requests (friendly error page).
// ---------------------------------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Anonymous form: limit by client IP address.
    options.AddPolicy(RateLimitPolicies.ContactForm, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

// Application services (dependency injection)
builder.Services.AddHttpContextAccessor();
// One clock for the whole app, in the clinic's time zone (Clinic:TimeZone in appsettings.json).
builder.Services.AddSingleton<TimeProvider>(ClinicTimeProvider.FromConfiguration(builder.Configuration));
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IUserContextService, UserContextService>();
builder.Services.AddScoped<IImageUploadService, ImageUploadService>();

var app = builder.Build();

// Apply migrations and seed roles / demo data on startup.
await DbInitializer.InitializeAsync(app.Services, app.Configuration, app.Logger);

if (!app.Environment.IsDevelopment())
{
    // Safe error handling: users get a friendly page, details stay in the server logs.
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Error/{0}");

if (!app.Environment.IsEnvironment("Testing")) app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();

// Exposed for WebApplicationFactory<Program> in the integration tests.
public partial class Program { }
