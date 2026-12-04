using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using MyCMS2026.Services;

namespace MyCMS2026.Infrastructure;

/// <summary>
/// Daten-Schnittstelle für MasBot-Chatbots: POST /api/masbot/{werkzeug}
///
/// Aufrufer ist der MasBot-Server (nicht der Browser). Kein Cookie, keine Anmeldung:
/// Zugang nur mit den Köpfen
///   X-MasBot-Bot:   Bot-ID (muss unter MasBot:Bots konfiguriert sein)
///   X-MasBot-Token: Token des Benutzers aus dem Widget wChatBot (mit Gruppen, signiert)
/// Die Gruppen im Token bestimmen, was gelesen werden darf (MasBotDatenService).
/// Nur lesend. Rate-Limit 120 Aufrufe/Minute je Bot.
///
///   ping      → { ok, gruppen }             Verbindungstest der MasBot-Verwaltung
///   suchen    → Treffer (Meetings, Tasks, Projekte, Downloads)
///   meeting   → { id }
///   task      → { id }
///   projekt   → { id }
///   anhang    → { typ, id, datei_id, journal_id? } → Datei (Bytes), max. 25 MB
/// </summary>
public static class MasBotApi
{
    public const long MaxAnhangBytes = 25 * 1024 * 1024;

    public static void AddMasBotApiRateLimit(this RateLimiterOptions options)
    {
        options.AddPolicy("masbot", ctx =>
            RateLimitPartition.GetFixedWindowLimiter(
                ctx.Request.Headers["X-MasBot-Bot"].ToString() is { Length: > 0 } bot ? "bot:" + bot : "ip:" + ctx.Connection.RemoteIpAddress,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    }

    public static void MapMasBotApi(this WebApplication app)
    {
        var api = app.MapGroup("/api/masbot").RequireRateLimiting("masbot");

        api.MapPost("/{werkzeug}", async (string werkzeug, HttpContext ctx, MasBotService bots, MasBotDatenService daten) =>
        {
            ctx.Response.Headers["Cache-Control"] = "no-store";
            var gruppen = bots.VerifyToken(ctx.Request.Headers["X-MasBot-Bot"].ToString(), ctx.Request.Headers["X-MasBot-Token"].ToString());
            if (gruppen == null)
                return Results.Json(new { error = "Kein Zugang (Token ungültig oder abgelaufen)." }, statusCode: 401);

            JsonElement body;
            try
            {
                body = ctx.Request.ContentLength is > 0
                    ? await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body)
                    : JsonDocument.Parse("{}").RootElement;
            }
            catch (JsonException)
            {
                return Results.Json(new { error = "Ungültige Anfrage." }, statusCode: 400);
            }
            string S(string name) => body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            int? I(string name) => body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
            List<string> L(string name) => body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString() ?? "").ToList()
                : new List<string>();

            var basis = $"{ctx.Request.Scheme}://{ctx.Request.Host}{ctx.Request.PathBase}";

            switch (werkzeug.ToLowerInvariant())
            {
                case "ping":
                    return Results.Json(new { ok = true, gruppen });

                case "suchen":
                    return Results.Json(await daten.SuchenAsync(
                        new MasBotDatenService.SuchAnfrage(S("begriffe"), L("bereiche"), I("jahr_von"), I("jahr_bis"), I("max")), gruppen, basis));

                case "meeting":
                    return Ergebnis(await daten.MeetingAsync(S("id"), gruppen, basis));
                case "task":
                    return Ergebnis(await daten.TaskAsync(S("id"), gruppen, basis));
                case "projekt":
                    return Ergebnis(await daten.ProjektAsync(S("id"), gruppen, basis));

                case "anhang":
                {
                    var datei = await daten.AnhangAsync(S("typ"), S("id"), S("datei_id"), S("journal_id"), gruppen);
                    if (datei == null || !File.Exists(datei.Value.pfad))
                        return Results.Json(new { error = "Nicht gefunden oder kein Zugriff." }, statusCode: 404);
                    var info = new FileInfo(datei.Value.pfad);
                    if (info.Length > MaxAnhangBytes)
                        return Results.Json(new { error = $"Datei zu gross ({info.Length / 1024 / 1024} MB, max. {MaxAnhangBytes / 1024 / 1024} MB)." }, statusCode: 413);
                    ctx.Response.Headers["X-MasBot-Dateiname"] = Uri.EscapeDataString(datei.Value.name);
                    return Results.File(datei.Value.pfad, "application/octet-stream");
                }

                default:
                    return Results.Json(new { error = "Unbekanntes Werkzeug." }, statusCode: 404);
            }
        }).DisableAntiforgery();
    }

    private static IResult Ergebnis(object? daten) =>
        daten == null ? Results.Json(new { error = "Nicht gefunden oder kein Zugriff." }, statusCode: 404) : Results.Json(daten);
}
