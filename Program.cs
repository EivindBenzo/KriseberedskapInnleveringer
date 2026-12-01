using System.Data.Common;
using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HeimevernetInnlevering1.Models;
using HeimevernetInnlevering1.Repositories;
using HeimevernetInnlevering1.Services.Overview;

if (args.Any(arg => arg.StartsWith("--promote-admin", StringComparison.Ordinal)))
{
    Environment.ExitCode = await AdminPromotionCommand.RunAsync(args);
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.Configure<HeimevernetInnlevering1.Models.WorkflowOptions>(builder.Configuration.GetSection("Workflow"));
builder.Services.AddScoped<WorkflowService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ShellService>();
builder.Services.AddScoped<BrukerAdminService>();
builder.Services.AddScoped<HeimevernetInnlevering1.Repositories.IIncidentRepository, HeimevernetInnlevering1.Repositories.IncidentRepository>();
builder.Services.AddScoped<HeimevernetInnlevering1.Repositories.IResourceRepository, HeimevernetInnlevering1.Repositories.ResourceRepository>();
builder.Services.AddScoped<HeimevernetInnlevering1.Repositories.INeedRepository, HeimevernetInnlevering1.Repositories.NeedRepository>();
builder.Services.AddScoped<HeimevernetInnlevering1.Repositories.IUserRepository, HeimevernetInnlevering1.Repositories.UserRepository>();
builder.Services.AddScoped<HeimevernetInnlevering1.Repositories.ISearchRepository, HeimevernetInnlevering1.Repositories.SearchRepository>();
builder.Services.AddMessagingRepositories();
builder.Services.AddOverview();
builder.Services.AddScoped<IMapPanelRenderer, MapPanelRenderer>();
builder.Services.AddSingleton(sp => new LocalityDataset(sp.GetRequiredService<IWebHostEnvironment>().WebRootPath));
builder.Services.AddSingleton<Stedssok>();
builder.Services.Configure<GeocodingOptions>(builder.Configuration.GetSection("Geocoding"));
builder.Services.AddSingleton<IPlaceGeocoder>(services => new PlaceGeocoder(
    new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }),
    services.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeocodingOptions>>()));
builder.Services.AddIdentity<Bruker, Rolle>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    // Spesialtegn kreves ikke. Et langt passord (minst 12 tegn) med store og små bokstaver og tall er like sikkert og lettere å huske.
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "Heimevernet.Identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});
// Validate role changes and revoked sessions on the very next authenticated request.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
var keyPath = builder.Configuration["DataProtection:KeyPath"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aspnet", "DataProtection-Keys");
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keyPath))
    .SetApplicationName("HeimevernetInnlevering");

var connectionString = DatabaseProviderConfiguration.GetRequiredConnectionString(builder.Configuration);

builder.Services.AddDbContext<AppDbContext>(options =>
    DatabaseProviderConfiguration.Configure(options, connectionString,
        builder.Configuration["DATABASE_SERVER_VERSION"]));

var app = builder.Build();
NorwegianPlaces.UseDataset(app.Services.GetRequiredService<LocalityDataset>());

// Wait briefly for the database during container startup, then initialize the schema from migrations.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    const int maximumAttempts = 10;
    var connected = false;

    string? lastError = null;

    for (var attempt = 1; attempt <= maximumAttempts; attempt++)
    {
        try
        {
            connected = await db.Database.CanConnectAsync();
            if (!connected) lastError = "The database did not accept the connection.";
        }
        catch (Exception exception) when (exception is DbException or InvalidOperationException)
        {
            connected = false;
            lastError = exception.GetBaseException().Message;
        }

        if (connected)
        {
            break;
        }

        if (attempt < maximumAttempts)
        {
            app.Logger.LogWarning(
                "Database is not ready (attempt {Attempt} of {MaximumAttempts}): {Error}. Retrying in 2 seconds.",
                attempt,
                maximumAttempts,
                lastError);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }

    if (!connected)
    {
        throw new InvalidOperationException(
            $"Could not connect to the database after {maximumAttempts} attempts. Last error: {lastError}");
    }

    await db.Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider, builder.Configuration);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true && !HttpMethods.IsHead(ctx.Request.Method))
    {
        var um = ctx.RequestServices.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<HeimevernetInnlevering1.Models.Bruker>>();
        var u = await um.GetUserAsync(ctx.User);
        if (u != null)
        {
            var sist = await um.GetAuthenticationTokenAsync(u, "Profil", "SistAktiv");
            if (!DateTime.TryParse(sist, null, System.Globalization.DateTimeStyles.RoundtripKind, out var s) || (DateTime.UtcNow - s).TotalSeconds > 60)
                await um.SetAuthenticationTokenAsync(u, "Profil", "SistAktiv", DateTime.UtcNow.ToString("o"));
        }
    }
    await next();
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
