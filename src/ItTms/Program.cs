using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// 1. Dịch vụ cơ bản & Thời gian / SLA
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
builder.Services.AddSingleton<ISlaCalculator, BusinessHoursSlaCalculator>();

// 2. EF Core 9 SQLite với Interceptors và SQLite PRAGMAs
builder.Services.AddSingleton<ConcurrencyTokenInterceptor>();
builder.Services.AddDbContext<ItTmsDbContext>((sp, options) =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                           ?? "Data Source=ittms.db";
    options.UseSqlite(connectionString)
           .AddInterceptors(sp.GetRequiredService<ConcurrencyTokenInterceptor>());
});
builder.Services.AddScoped<IItTmsDbContext>(sp => sp.GetRequiredService<ItTmsDbContext>());

// 3. Domain Events Dispatcher & Observers
builder.Services.AddScoped<IDomainEventDispatcher, InMemoryDomainEventDispatcher>();
builder.Services.AddScoped<INotificationDispatcher, SignalRNotificationDispatcher>();

builder.Services.AddScoped<NotificationObserver>();
builder.Services.AddScoped<IDomainEventObserver<TicketCreatedEvent>>(sp => sp.GetRequiredService<NotificationObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketAssignedEvent>>(sp => sp.GetRequiredService<NotificationObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketStatusChangedEvent>>(sp => sp.GetRequiredService<NotificationObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketEscalatedEvent>>(sp => sp.GetRequiredService<NotificationObserver>());
builder.Services.AddScoped<IDomainEventObserver<CommentAddedEvent>>(sp => sp.GetRequiredService<NotificationObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketClosedEvent>>(sp => sp.GetRequiredService<NotificationObserver>());

builder.Services.AddScoped<SystemLogObserver>();
builder.Services.AddScoped<IDomainEventObserver<TicketCreatedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketAssignedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketStatusChangedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketTriagedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketEscalatedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<CommentAddedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<TicketClosedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());
builder.Services.AddScoped<IDomainEventObserver<UserDeactivatedEvent>>(sp => sp.GetRequiredService<SystemLogObserver>());

// 4. Dịch vụ hệ thống & Background Auto-Close
builder.Services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
builder.Services.AddScoped<IDataSeeder, DataSeeder>();
builder.Services.AddHostedService<TicketAutoCloseService>();

// 5. Rate Limiting chống dò mật khẩu
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
});

// 6. Cookie Authentication kèm kiểm tra SecurityStamp & trạng thái DB
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.Cookie.Name = "ItTms.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userIdStr = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var roleClaim = context.Principal?.FindFirstValue(ClaimTypes.Role);
                var stampClaim = context.Principal?.FindFirstValue("SecurityStamp");

                if (!int.TryParse(userIdStr, out var userId) || string.IsNullOrWhiteSpace(stampClaim))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<ItTmsDbContext>();
                var user = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.Status, u.Role, u.SecurityStamp })
                    .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                if (user == null ||
                    user.Status != UserStatus.Active ||
                    user.SecurityStamp != stampClaim ||
                    user.Role.ToString() != roleClaim)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });

// 7. MVC Controllers & SignalR
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

var app = builder.Build();

await ApplyDatabaseMigrationsAndSeedAsync(app);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; img-src 'self' data:; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'; form-action 'self';";
    await next();
});

app.UseStaticFiles();
app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHub<TicketHub>("/hubs/ticket");

if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    app.Urls.Add("http://localhost:5050");
}

await app.RunAsync();

static async Task ApplyDatabaseMigrationsAndSeedAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<ItTmsDbContext>();

    await db.Database.MigrateAsync();

    await db.Database.ExecuteSqlRawAsync(@"
        PRAGMA journal_mode = WAL;
        PRAGMA foreign_keys = ON;
        PRAGMA busy_timeout = 5000;
        PRAGMA synchronous = NORMAL;
    ");

    var seedSamples = app.Environment.IsDevelopment() ||
                      string.Equals(Environment.GetEnvironmentVariable("ITTMS_SEED_DEMO"), "true", StringComparison.OrdinalIgnoreCase);

    var seeder = services.GetRequiredService<IDataSeeder>();
    await seeder.SeedAsync(seedSamples);
}
