using System.Security.Cryptography;
using System.Text;

namespace MyCMS2026.Services;

/// <summary>
/// Bindet geschützte MasBot-Chatbots (masdrive.ch/masbot) in MyCMS-Seiten ein (Widget wChatBot)
/// und prüft die Tokens, mit denen MasBot die Daten-Schnittstelle (/api/masbot) aufruft.
///
/// Ein Bot mit eingeschaltetem „Zugangsschutz“ öffnet sich nur mit einem signierten,
/// zeitlich begrenzten Token. Dieser Dienst erzeugt es serverseitig für die
/// angemeldeten Benutzer – den Schlüssel sieht der Browser nie.
///
/// Konfiguration in appsettings.Production.json der jeweiligen Instanz (nicht in Git):
///   "MasBot": {
///     "BaseUrl":    "https://masdrive.ch/masbot/",
///     "TokenHours": 8,
///     "Bots": { "&lt;bot-id&gt;": "&lt;schlüssel aus MasBot → Einbinden → Zugangsschutz&gt;" }
///   }
///
/// Unabhängig von AlbatrosEnabled: Ohne Abschnitt (bzw. ohne Bot) steht das Widget
/// in der Navigation nicht zur Auswahl.
///
/// Token (seit Datenquelle): "&lt;ablauf&gt;.&lt;gruppen&gt;.&lt;hmac&gt;"
///   ablauf  = Unix-Sekunden
///   gruppen = Base64url von "g:" + Gruppenliste (kommagetrennt; "*" = Administrator, alles)
///   hmac    = HMAC-SHA256 (hex) über "masbot|&lt;bot-id&gt;|&lt;ablauf&gt;|&lt;gruppen&gt;"
/// MasBot prüft das Token und reicht es unverändert an /api/masbot weiter; die
/// Gruppen wertet nur MyCMS aus. Höchstens 24 Stunden gültig (gleich wie MasBot).
/// Das ältere Format "&lt;ablauf&gt;.&lt;hmac&gt;" (ohne Gruppen) erzeugt MyCMS nicht mehr.
/// </summary>
public class MasBotService
{
    public const int MaxTokenSekunden = 24 * 3600;

    private readonly IConfiguration _config;

    public MasBotService(IConfiguration config) => _config = config;

    /// <summary>Basis-URL der MasBot-App, ohne abschliessenden Schrägstrich.</summary>
    private string BaseUrl => (_config["MasBot:BaseUrl"] ?? "").Trim().TrimEnd('/');

    private int TokenHours => Math.Clamp(_config.GetValue("MasBot:TokenHours", 8), 1, 24);

    /// <summary>True, wenn BaseUrl und mindestens ein Bot mit Schlüssel eingetragen sind.</summary>
    public bool IsConfigured =>
        BaseUrl.Length > 0 &&
        _config.GetSection("MasBot:Bots").GetChildren().Any(c => !string.IsNullOrWhiteSpace(c.Value));

    /// <summary>Ist für diese Bot-ID ein Schlüssel hinterlegt?</summary>
    public bool HasBot(string botId) => GetSecret(botId) != null;

    /// <summary>
    /// iFrame-Adresse für den Chat (mode=inline) mit frischem Token, oder null,
    /// wenn die Bot-ID ungültig oder nicht konfiguriert ist.
    /// </summary>
    /// <param name="gruppen">Effektive Gruppen des Benutzers (GruppenZugriff.GruppenAsync).</param>
    public string? BuildChatUrl(string botId, IEnumerable<string> gruppen)
    {
        botId = (botId ?? "").Trim();
        var secret = GetSecret(botId);
        if (secret == null || BaseUrl.Length == 0) return null;

        var ablauf = DateTimeOffset.UtcNow.AddHours(TokenHours).ToUnixTimeSeconds();
        var g = EncodeGruppen(gruppen);
        var sig = ComputeSignature($"masbot|{botId}|{ablauf}|{g}", secret);
        return $"{BaseUrl}/chat.php?bot={Uri.EscapeDataString(botId)}&mode=inline&t={ablauf}.{g}.{sig}";
    }

    /// <summary>
    /// Prüft ein Token mit Gruppen (Aufrufe von MasBot an /api/masbot).
    /// Gibt die Gruppen zurück oder null, wenn Bot, Signatur oder Ablauf nicht stimmen.
    /// </summary>
    public List<string>? VerifyToken(string botId, string token)
    {
        botId = (botId ?? "").Trim();
        var secret = GetSecret(botId);
        if (secret == null || string.IsNullOrEmpty(token) || token.Length > 1200) return null;

        var teile = token.Split('.');
        if (teile.Length != 3 || !long.TryParse(teile[0], out var ablauf)) return null;
        var jetzt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (ablauf < jetzt || ablauf > jetzt + MaxTokenSekunden + 300) return null;

        var erwartet = ComputeSignature($"masbot|{botId}|{ablauf}|{teile[1]}", secret);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(erwartet), Encoding.ASCII.GetBytes(teile[2])))
            return null;

        return DecodeGruppen(teile[1]);
    }

    private string? GetSecret(string botId)
    {
        // Gleiche Regel wie MasBot bot_id_gueltig(): 6–32 Zeichen a-z / 0-9
        if (botId.Length < 6 || botId.Length > 32 || !botId.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9')) return null;
        var secret = _config[$"MasBot:Bots:{botId}"];
        return string.IsNullOrWhiteSpace(secret) ? null : secret.Trim();
    }

    private static string EncodeGruppen(IEnumerable<string> gruppen)
    {
        var liste = gruppen.Contains("*")
            ? "*"
            : string.Join(",", gruppen.Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g.Trim().Replace(",", "")).Distinct());
        return Convert.ToBase64String(Encoding.UTF8.GetBytes("g:" + liste))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static List<string>? DecodeGruppen(string g)
    {
        try
        {
            var b64 = g.Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
            if (!text.StartsWith("g:")) return null;
            return text[2..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string ComputeSignature(string daten, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(daten))).ToLowerInvariant();
    }
}
