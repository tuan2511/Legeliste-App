using LegelisteApp.Components;
using LegelisteApp.Data;
using LegelisteApp.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
// Kein "Server: Kestrel"-Header (verrät die Technik)
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
var adminSeedPassword = builder.Configuration["AdminSeed:Password"] ?? throw new InvalidOperationException("AdminSeed:Password not configured.");

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
        // Kurze Verbindungsaussetzer und das Aufwachen einer pausierten Azure-SQL-Datenbank abfangen
        sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(15), errorNumbersToAdd: null)));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "LegelisteAuthCookie";
        options.LoginPath = "/login";
        // Angemeldet bleiben: 14 Tage, verlängert sich bei Nutzung (Offline-Formular auf dem Handy)
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;
        // Cookie nur über HTTPS (lokal per http erlaubt), nicht per JavaScript lesbar, nicht bei fremden Seiten mitsenden
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        // Deaktivierte/gelöschte Benutzer und solche mit geändertem Passwort oder geänderter Rolle
        // verlieren ihre Anmeldung sofort, nicht erst nach 14 Tagen (siehe SitzungsStempel)
        options.Events.OnValidatePrincipal = async ctx =>
        {
            if (Path.HasExtension(ctx.Request.Path.Value)) return; // statische Dateien nicht prüfen
            var dbFactory = ctx.HttpContext.RequestServices.GetRequiredService<IDbContextFactory<AppDbContext>>();
            var aktiv = ctx.Principal != null && await RevalidierenderAuthStateProvider.IstGueltigAsync(dbFactory, ctx.Principal);
            if (!aktiv)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
        // API (Offline-Formular) bekommt 401 statt Weiterleitung zur Login-Seite
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            // Immer schlicht /login (ohne ?ReturnUrl=…): Die Login-Seite nutzt die Rücksprungadresse nicht,
            // und nach dem Abmelden soll die Adresse beim Zurück-Navigieren auf /login bleiben
            else ctx.Response.Redirect(ctx.Request.PathBase + "/login");
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            // Keine eigene "Zugriff verweigert"-Seite: zurück zur Startseite, die je nach Rolle weiterleitet
            else ctx.Response.Redirect(ctx.Request.PathBase + "/");
            return Task.CompletedTask;
        };
    });
    
// Browser merkt sich 1 Jahr lang, die Seite nur über HTTPS aufzurufen
builder.Services.AddHsts(o => o.MaxAge = TimeSpan.FromDays(365));

builder.Services.AddCascadingAuthenticationState();

// Für Azure/Monitoring: /health meldet, ob App und Datenbank erreichbar sind
builder.Services.AddHealthChecks()
    .AddCheck<DatenbankHealthCheck>("datenbank");
// Offene Blazor-Verbindungen prüfen die Anmeldung alle 5 Minuten neu
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider, RevalidierenderAuthStateProvider>();

// Zusätzlich zur Kontosperre: höchstens 20 Anmeldeversuche pro Minute und IP-Adresse
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Gilt nur für das Absenden des Anmeldeformulars (POST /login), alles andere bleibt unbegrenzt
    o.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Path.Equals("/login", StringComparison.OrdinalIgnoreCase)
            ? System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unbekannt",
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) })
            : System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("frei"));
    o.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await ctx.HttpContext.Response.WriteAsync("Zu viele Anmeldeversuche. Bitte eine Minute warten.", ct);
    };
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ExportService>();
builder.Services.AddScoped<DailyEntryService>();
builder.Services.AddScoped<FlockCalculationService>();
builder.Services.AddSingleton<PerformanceNormService>();
builder.Services.AddScoped<ChangelogService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
var supportedCultures = new[] { "de-DE" };
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture(supportedCultures[0])
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);

app.UseRequestLocalization(localizationOptions);

System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new System.Globalization.CultureInfo("de-DE");
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = new System.Globalization.CultureInfo("de-DE");

if (!app.Environment.IsDevelopment())
{
    // Live: Fehler nur als allgemeine Fehlerseite anzeigen, keine technischen Details an Besucher
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();

// Sicherheits-Header: kein Einbetten in fremde Seiten (Clickjacking), keine Dateityp-Raterei,
// keine vollständigen Adressen an fremde Seiten, kein Zugriff auf Kamera/Mikrofon/Standort
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseAuthentication();
app.UseAuthorization();

// Wer sein Start-Passwort noch ändern muss, kommt nur auf die Seite "Passwort ändern" (und kann sich abmelden)
app.Use(async (ctx, next) =>
{
    var pfad = ctx.Request.Path;
    if (ctx.User.HasClaim(c => c.Type == AuthService.PasswortWechselClaim)
        && !Path.HasExtension(pfad.Value)
        && !pfad.StartsWithSegments("/passwort-aendern") && !pfad.StartsWithSegments("/logout")
        && !pfad.StartsWithSegments("/impressum") && !pfad.StartsWithSegments("/datenschutz")
        && !pfad.StartsWithSegments("/_blazor") && !pfad.StartsWithSegments("/_framework"))
    {
        if (pfad.StartsWithSegments("/api")) { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
        ctx.Response.Redirect("/passwort-aendern");
        return;
    }
    await next();
});
app.UseRateLimiter();

app.UseAntiforgery();

app.MapStaticAssets();
// Gibt nur "Healthy"/"Unhealthy" zurück, keine Details (öffentlich erreichbar)
app.MapHealthChecks("/health").DisableRateLimiting();

app.MapRazorComponents<App>()
    // Blazor setzt selbst "Content-Security-Policy: frame-ancestors 'self'"; strenger: gar nicht einbetten
    .AddInteractiveServerRenderMode(o => o.ContentSecurityFrameAncestorsPolicy = "'none'");

app.MapOfflineFormularApi();
app.MapBackupApi();

// Abmelden nur per POST mit Antiforgery-Token: ein einfacher Link auf einer fremden Seite
// (z. B. ein Bild mit src="/logout") kann so niemanden mehr unbemerkt abmelden
app.MapPost("/logout", async (HttpContext httpContext, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery) =>
{
    if (!await antiforgery.IsRequestValidAsync(httpContext)) return Results.BadRequest();
    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).DisableAntiforgery();

using (var scope = app.Services.CreateScope())
{
    var dbContextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    using var dbContext = dbContextFactory.CreateDbContext();
    dbContext.Database.Migrate();

    if (!dbContext.Users.Any(u => u.Username == "admin"))
    {
        var adminUser = new LegelisteApp.Data.Models.User
        {
            Username = "admin",
            Role = LegelisteApp.Data.Models.UserRole.Admin,
            PasswordHash = ""
        };
        var passwordHasher = new Microsoft.AspNetCore.Identity.PasswordHasher<LegelisteApp.Data.Models.User>();
        adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, adminSeedPassword);
        dbContext.Users.Add(adminUser);
        dbContext.SaveChanges();
    }

    // --- Datenbank-Reparatur (Datenrettung) ---
    var currentAdmin = dbContext.Users.FirstOrDefault(u => u.Username == "admin");
    if (currentAdmin != null)
    {
        // Notfall-Rettung nur auf Wunsch: Umgebungsvariable AdminSeed__ResetOnStart=true setzt beim Start
        // das admin-Passwort auf AdminSeed:Password zurück, aktiviert und entsperrt das Konto.
        // Danach die Variable wieder entfernen. Früher passierte das bei jedem Start; dadurch galt ein im
        // Programm geändertes admin-Passwort nach dem nächsten Neustart nicht mehr.
        if (builder.Configuration.GetValue<bool>("AdminSeed:ResetOnStart"))
        {
            currentAdmin.IsActive = true;
            currentAdmin.FailedLoginCount = 0;
            currentAdmin.LockedUntil = null;
            var passwordHasher = new Microsoft.AspNetCore.Identity.PasswordHasher<LegelisteApp.Data.Models.User>();
            currentAdmin.PasswordHash = passwordHasher.HashPassword(currentAdmin, adminSeedPassword);
            dbContext.SaveChanges();
        }

        var validUserIds = dbContext.Users.Select(u => u.Id).ToList();

        var orphanedCreators = dbContext.DailyEntries
            .Where(e => !validUserIds.Contains(e.CreatorId))
            .ToList();

        foreach (var entry in orphanedCreators)
        {
            entry.CreatorId = currentAdmin.Id;
        }

        var orphanedApprovers = dbContext.DailyEntries
            .Where(e => e.ApprovedById.HasValue && !validUserIds.Contains(e.ApprovedById.Value))
            .ToList();

        foreach (var entry in orphanedApprovers)
        {
            entry.ApprovedById = currentAdmin.Id;
        }

        if (orphanedCreators.Any() || orphanedApprovers.Any())
        {
            dbContext.SaveChanges();
        }
    }
}

app.Run();
