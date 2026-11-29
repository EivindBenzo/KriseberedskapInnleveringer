using System.Data.Common;
using HeimevernetInnlevering1.Data;
using HeimevernetInnlevering1.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HeimevernetInnlevering1.Models;

// Egen kommando for å gjøre en eksisterende bruker til kriseledelse (se README). Starter ikke nettsiden.
if (args.Any(arg => arg.StartsWith("--promote-admin", StringComparison.Ordinal)))
{
    Environment.ExitCode = await AdminPromotionCommand.RunAsync(args);
    return;
}

var builder = WebApplication.CreateBuilder(args);

// ---------- Tjenester ----------
builder.Services.AddControllersWithViews();
builder.Services.Configure<WorkflowOptions>(builder.Configuration.GetSection("Workflow"));
builder.Services.AddScoped<WorkflowService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ShellService>();
builder.Services.AddScoped<BrukerAdminService>();
builder.Services.AddScoped<ProfilService>();
builder.Services.AddSingleton<Stedssok>();
// Stedsnavn for et punkt i kartet. Omdirigeringer er slått av, så tjenesten ikke kan sendes videre til andre adresser.
builder.Services.Configure<GeocodingOptions>(builder.Configuration.GetSection("Geocoding"));
builder.Services.AddSingleton<IPlaceGeocoder>(services => new PlaceGeocoder(
    new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }),
    services.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeocodingOptions>>()));
// ---------- Innlogging (ASP.NET Core Identity) ----------
builder.Services.AddIdentity<Bruker, Rolle>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    // Spesialtegn kreves ikke. Et langt passord (minst 12 tegn) med store og små bokstaver og tall er like sikkert og lettere å huske.
    options.Password.RequireNonAlphanumeric = false;
    // Etter 5 feil passord låses kontoen i 15 minutter, så ingen kan prøve seg fram.
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
// Innloggingen huskes i en cookie som JavaScript ikke kan lese (HttpOnly). Den varer i 8 timer.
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
// Får noen ny rolle eller blir logget ut av kriseledelsen, gjelder det fra neste side de åpner.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
// Nøklene som beskytter cookies, lagres på disk, så innloggingen overlever en omstart av appen.
var keyPath = builder.Configuration["DataProtection:KeyPath"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aspnet", "DataProtection-Keys");
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keyPath))
    .SetApplicationName("HeimevernetInnlevering");

// ---------- Database (MariaDB) ----------
var connectionString = DatabaseProviderConfiguration.GetRequiredConnectionString(builder.Configuration);

builder.Services.AddDbContext<AppDbContext>(options =>
    DatabaseProviderConfiguration.Configure(options, connectionString,
        builder.Configuration["DATABASE_SERVER_VERSION"]));

var app = builder.Build();

// Databasen i Docker kan bruke litt tid på å starte. Vent på den, kjør migrasjonene (ER-modellen)
// og legg inn roller, oppslagsdata og eventuelle demokontoer.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await VentPåDatabasenAsync(db, app.Logger);
    await db.Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider, builder.Configuration);
}

// ---------- Det som skjer med hver forespørsel, i rekkefølge ----------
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
// Husker når brukeren sist var aktiv (vises under «Brukere» for kriseledelsen). Skrives høyst én gang i minuttet.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true && !HttpMethods.IsHead(ctx.Request.Method))
    {
        var um = ctx.RequestServices.GetRequiredService<UserManager<Bruker>>();
        var u = await um.GetUserAsync(ctx.User);
        if (u != null)
        {
            var sist = await um.GetAuthenticationTokenAsync(u, Brukerinnstillinger.Provider, Brukerinnstillinger.SistAktiv);
            if (!DateTime.TryParse(sist, null, System.Globalization.DateTimeStyles.RoundtripKind, out var s) || (DateTime.UtcNow - s).TotalSeconds > 60)
                await um.SetAuthenticationTokenAsync(u, Brukerinnstillinger.Provider, Brukerinnstillinger.SistAktiv, DateTime.UtcNow.ToString("o"));
        }
    }
    await next();
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Prøver å koble til databasen opptil 10 ganger, med 2 sekunder mellom hvert forsøk.
static async Task VentPåDatabasenAsync(AppDbContext db, ILogger logger)
{
    const int maximumAttempts = 10;
    string? lastError = null;
    for (var attempt = 1; attempt <= maximumAttempts; attempt++)
    {
        try
        {
            if (await db.Database.CanConnectAsync()) return;
            lastError = "The database did not accept the connection.";
        }
        catch (Exception exception) when (exception is DbException or InvalidOperationException)
        {
            lastError = exception.GetBaseException().Message;
        }

        if (attempt < maximumAttempts)
        {
            logger.LogWarning("Database is not ready (attempt {Attempt} of {MaximumAttempts}): {Error}. Retrying in 2 seconds.",
                attempt, maximumAttempts, lastError);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
    throw new InvalidOperationException(
        $"Could not connect to the database after {maximumAttempts} attempts. Last error: {lastError}");
}
