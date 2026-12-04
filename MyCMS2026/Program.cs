using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using MyCMS2026.Infrastructure;
using MyCMS2026.Services;

var builder = WebApplication.CreateBuilder(args);

// DataProtection: Keys in Datei speichern, damit Auth-Cookies App-Pool-Neustarts
// und Deploys überleben (sonst sind nach jedem Recycle alle Benutzer abgemeldet).
// Der Ordner wird nie publiziert (siehe .csproj), damit lokale Keys die Server-Keys nicht überschreiben.
var keysFolder = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys");
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysFolder))
    .SetApplicationName("MyCMS2026");

// Rate-Limiting: schützt Login und Passwort-Reset vor Brute Force.
// Max. 10 Requests pro Minute pro Client-IP auf Seiten mit Policy "auth".
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window      = TimeSpan.FromMinutes(1),
                QueueLimit  = 0
            }));
    // MasBot-Daten-Schnittstelle (Infrastructure/MasBotApi.cs)
    options.AddMasBotApiRateLimit();
});

builder.Services.AddRazorPages(options =>
    options.Conventions.ConfigureFilter(
        new Microsoft.AspNetCore.Mvc.TypeFilterAttribute(typeof(ActivityPageFilter))));
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.PropertyNameCaseInsensitive = true);

// Cookie-Authentication
builder.Services.AddAuthentication("MyCMSCookies")
    .AddCookie("MyCMSCookies", options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.Name = ".MyCMS.Auth";
    });

builder.Services.AddAuthorization();

// Services
builder.Services.AddSingleton<UserService>();
builder.Services.AddSingleton<NavigationService>();
builder.Services.AddSingleton<SiteService>();
builder.Services.AddSingleton<EmailService>();
builder.Services.AddSingleton<PendenzService>();
builder.Services.AddSingleton<RoleService>();
builder.Services.AddSingleton<TodoService>();
builder.Services.AddSingleton<MeetingService>();
builder.Services.AddSingleton<DownloadService>();
builder.Services.AddSingleton<OkrService>();
builder.Services.AddSingleton<KlassenService>();
builder.Services.AddSingleton<GruppenService>();
builder.Services.AddSingleton<KontextService>();
builder.Services.AddSingleton<VaultService>();
builder.Services.AddSingleton<ProjectService>();
builder.Services.AddSingleton<WeeklyMailService>();
builder.Services.AddSingleton<PccLinkService>();
builder.Services.AddSingleton<MasBotService>();
builder.Services.AddSingleton<GruppenZugriff>();
builder.Services.AddSingleton<MasBotDatenService>();
builder.Services.AddSingleton<ActivityService>();
builder.Services.AddHostedService<WeeklyMailBackgroundService>();

// HTML-Sanitizer: entschärft von Benutzern erfasste Rich-Text-Inhalte
// (Meetings, Projekt-Journal) beim Rendern — Schutz vor Stored XSS.
// Instanz ist thread-safe solange die Konfiguration nicht verändert wird.
builder.Services.AddSingleton(new Ganss.Xss.HtmlSanitizer());

var app = builder.Build();

var pathBase = app.Configuration["PathBase"] ?? "";
if (!string.IsNullOrWhiteSpace(pathBase))
    app.UsePathBase(pathBase);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Setup-Middleware: leitet auf /Setup um solange App_Data/setup-complete fehlt
app.Use(async (ctx, next) =>
{
    var path      = ctx.Request.Path.Value ?? "";
    var setupFlag = Path.Combine(
        ctx.RequestServices.GetRequiredService<IWebHostEnvironment>().ContentRootPath,
        "App_Data", "setup-complete");

    if (!File.Exists(setupFlag) &&
        !path.StartsWith("/Setup", StringComparison.OrdinalIgnoreCase) &&
        // /Error durchlassen: sonst schickt der ExceptionHandler bei einem Fehler
        // auf /Setup (z.B. App_Data nicht beschreibbar) endlos auf /Setup zurück
        !path.StartsWith("/Error", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/css",   StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/js",    StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/_",     StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect(ctx.Request.PathBase + "/Setup");
        return;
    }
    await next();
});

// Suchmaschinen-Indexierung verbieten
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();

// Offline-Sperre: Nicht-Administratoren werden blockiert wenn Status = "Offline"
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? "";

    // Account-Seiten und statische Dateien immer durchlassen
    if (!path.StartsWith("/Account", StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/css",     StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/js",      StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/img",     StringComparison.OrdinalIgnoreCase) &&
        !path.StartsWith("/_",       StringComparison.OrdinalIgnoreCase))
    {
        var siteSvc = ctx.RequestServices.GetRequiredService<SiteService>();
        var site    = await siteSvc.GetAsync();

        if (site.Status == "Offline")
        {
            var isAdmin = ctx.User.IsInRole("Administrator");
            if (!isAdmin)
            {
                ctx.Response.StatusCode = 503;
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.WriteAsync(@"<!DOCTYPE html>
<html lang='de'><head><meta charset='utf-8'/>
<meta name='viewport' content='width=device-width,initial-scale=1'/>
<title>Offline</title>
<link rel='stylesheet' href='/css/mycms.css'/>
</head><body class='login-body'>
<div class='login-wrapper'>
  <div class='login-brand-icon'><i class='bi bi-moon-stars-fill'></i></div>
  <div class='card login-card'>
    <div class='card-body p-4 text-center'>
      <h5 class='fw-bold mb-2'>Momentan offline</h5>
      <p class='text-muted'>Diese Anwendung ist vorübergehend nicht verfügbar.<br>Bitte versuchen Sie es später erneut.</p>
    </div>
  </div>
</div>
<link rel='stylesheet' href='https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css'/>
</body></html>");
                return;
            }
        }
    }
    await next();
});

app.UseAuthorization();
app.MapRazorPages();
app.MapMasBotApi();

// Bilder aus App_Data/uploads/images/ ausliefern (persistent über Deploys)
app.MapGet("/img/{fileName}", (string fileName, IWebHostEnvironment env) =>
{
    // Sicherheit: nur erlaubte Zeichen im Dateinamen
    if (!System.Text.RegularExpressions.Regex.IsMatch(fileName, @"^[\w\-\.]+$"))
        return Results.NotFound();

    var ext = Path.GetExtension(fileName).ToLowerInvariant();
    var contentType = ext switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png"            => "image/png",
        ".gif"            => "image/gif",
        ".webp"           => "image/webp",
        // kein SVG: kann Skripte enthalten (XSS-Risiko)
        _                 => null
    };
    if (contentType is null) return Results.NotFound();

    var filePath = Path.Combine(env.ContentRootPath, "App_Data", "uploads", "images", fileName);
    return File.Exists(filePath)
        ? Results.File(filePath, contentType)
        : Results.NotFound();
}).RequireAuthorization();


app.Run();
