using System.Security.Claims;

namespace MyCMS2026.Services;

/// <summary>
/// Gruppen-Sichtbarkeit von Meetings, Tasks und Downloads – dieselbe Regel wie in der
/// Suche (_wSearch AllowGruppe) und im Wochenmail:
///   Administrator → alles; sonst nur Daten, deren Gruppe in den effektiven Gruppen des
///   Benutzers steht (Access-Einstellungen minus deaktivierte Kontexte). Daten ohne
///   Gruppe sehen nur Administratoren.
/// Verwendet von den Detail-/Datei-Seiten und der MasBot-Schnittstelle.
/// </summary>
public class GruppenZugriff
{
    private readonly WeeklyMailService _weeklyMail;

    public GruppenZugriff(WeeklyMailService weeklyMail) => _weeklyMail = weeklyMail;

    /// <summary>Effektive Gruppen des angemeldeten Benutzers; Administratoren: ["*"].</summary>
    public async Task<List<string>> GruppenAsync(ClaimsPrincipal user)
    {
        if (user.IsInRole("Administrator")) return new List<string> { "*" };
        return await _weeklyMail.GetAllowedGruppenAsync(user.Identity?.Name ?? "");
    }

    /// <summary>Darf ein Benutzer mit diesen Gruppen Daten der Gruppe <paramref name="gruppe"/> sehen?</summary>
    public static bool Erlaubt(string? gruppe, IReadOnlyCollection<string> gruppen)
    {
        if (gruppen.Contains("*")) return true;
        if (gruppen.Count == 0 || string.IsNullOrEmpty(gruppe)) return false;
        return gruppen.Contains(gruppe, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<bool> ErlaubtAsync(ClaimsPrincipal user, string? gruppe) =>
        Erlaubt(gruppe, await GruppenAsync(user));
}
