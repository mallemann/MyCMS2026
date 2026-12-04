using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MyCMS2026.Models;

namespace MyCMS2026.Services;

/// <summary>
/// Lesender Datenzugriff für MasBot-Chatbots (Werkzeuge des Sprachmodells, /api/masbot).
///
/// Jede Methode erhält die Gruppen aus dem geprüften Token und filtert mit derselben
/// Regel wie Suche und Listen (GruppenZugriff.Erlaubt). Nicht erreichbar sind:
/// Pendenzen (persönlich), OKR, Vault, Benutzer und Administration.
///
/// Die Trefferlogik (Matches) ist aus Pages/Widgets/_wSearch.cshtml übernommen, damit der
/// Bot dasselbe findet wie die Suche in MyCMS. Bei Änderungen dort hier nachziehen.
/// </summary>
public class MasBotDatenService
{
    public const int MaxTreffer = 30;
    public const int MaxTextZeichen = 60_000;

    private readonly MeetingService _meetings;
    private readonly TodoService _todos;
    private readonly ProjectService _projects;
    private readonly DownloadService _downloads;

    public MasBotDatenService(MeetingService meetings, TodoService todos, ProjectService projects, DownloadService downloads)
    {
        _meetings  = meetings;
        _todos     = todos;
        _projects  = projects;
        _downloads = downloads;
    }

    // ── Suche ───────────────────────────────────────────────────────────────

    public record SuchAnfrage(string? Begriffe, List<string>? Bereiche, int? JahrVon, int? JahrBis, int? Max);

    public async Task<object> SuchenAsync(SuchAnfrage a, IReadOnlyCollection<string> gruppen, string basis)
    {
        var begriffe = (a.Begriffe ?? "").Trim();
        if (begriffe.Length > 300) begriffe = begriffe[..300];
        var bereiche = (a.Bereiche ?? new()).Select(b => b.ToLowerInvariant()).ToHashSet();
        bool Bereich(string b) => bereiche.Count == 0 || bereiche.Contains(b);
        bool ImJahr(DateTime d) => (a.JahrVon == null || d.Year >= a.JahrVon) && (a.JahrBis == null || d.Year <= a.JahrBis);
        var max = Math.Clamp(a.Max ?? 15, 1, MaxTreffer);
        var m = new Matcher(begriffe);

        var treffer = new List<(DateTime datum, object eintrag)>();

        if (Bereich("meetings"))
        {
            foreach (var x in (await _meetings.GetAllAsync()).Where(x => GruppenZugriff.Erlaubt(x.Gruppe, gruppen) && ImJahr(x.Datum)))
            {
                var text = Text(x.Beschreibung) + "\n" + Text(x.Content);
                var alles = string.Join(" ", x.Thema, x.Leitung, x.Status, x.Klasse, x.Gruppe, text,
                    string.Join(" ", x.Files.Select(f => f.OriginalName)));
                if (!m.Leer && !m.Matches(alles)) continue;
                treffer.Add((x.Datum, new
                {
                    typ = "meeting", id = x.Id, titel = $"Meeting {x.MeetingNr}: {x.Thema}",
                    datum = x.Datum.ToString("yyyy-MM-dd"), gruppe = x.Gruppe, klasse = x.Klasse, status = x.Status,
                    auszug = m.Auszug(text), url = $"{basis}/Meetings/Detail?id={Uri.EscapeDataString(x.Id)}",
                    anhaenge = x.Files.Select(f => new { id = f.Id, name = f.OriginalName, groesse_kb = f.Size / 1024 })
                }));
            }
        }

        if (Bereich("tasks"))
        {
            foreach (var x in (await _todos.GetAllAsync()).Where(x => GruppenZugriff.Erlaubt(x.Gruppe, gruppen) && ImJahr(x.ErledigenBis)))
            {
                var text = Text(x.Beschreibung);
                var alles = string.Join(" ", x.Thema, x.Verantwortlich, text, x.Klasse, x.Gruppe,
                    string.Join(" ", x.Files.Select(f => f.OriginalName)));
                if (!m.Leer && !m.Matches(alles)) continue;
                treffer.Add((x.ErledigenBis, new
                {
                    typ = "task", id = x.Id, titel = $"Task {x.TaskNr}: {x.Thema}",
                    datum = x.ErledigenBis.ToString("yyyy-MM-dd"), gruppe = x.Gruppe, klasse = x.Klasse,
                    status = x.Erledigt ? "erledigt" : "offen", verantwortlich = x.Verantwortlich,
                    auszug = m.Auszug(text), url = $"{basis}/Todos/Detail?id={Uri.EscapeDataString(x.Id)}",
                    anhaenge = x.Files.Select(f => new { id = f.Id, name = f.OriginalName, groesse_kb = f.Size / 1024 })
                }));
            }
        }

        if (Bereich("projekte"))
        {
            foreach (var p in (await _projects.GetAllAsync()).Where(p => GruppenZugriff.Erlaubt(p.Gruppe, gruppen)))
            {
                var journal = p.Journal.Where(j => ImJahr(j.CreatedAt)).ToList();
                var kopf = string.Join(" ", p.Name, Text(p.Beschreibung), p.Projektleiter);
                var jTreffer = m.Leer ? journal : journal.Where(j => m.Matches(j.Titel + " " + Text(j.Content) + " " + j.CreatedBy)).ToList();
                if (!m.Leer && !m.Matches(kopf) && jTreffer.Count == 0) continue;
                var datum = p.StartDatum ?? p.CreatedAt;
                treffer.Add((journal.Count > 0 ? journal.Max(j => j.CreatedAt) : datum, new
                {
                    typ = "projekt", id = p.Id, titel = $"Projekt {p.ProjectNr}: {p.Name}",
                    datum = datum.ToString("yyyy-MM-dd"), gruppe = p.Gruppe, status = p.Status, projektleiter = p.Projektleiter,
                    auszug = m.Auszug(Text(p.Beschreibung)), url = $"{basis}/Projects/Detail/{Uri.EscapeDataString(p.Id)}",
                    journal_treffer = jTreffer.Take(5).Select(j => new { titel = j.Titel, datum = j.CreatedAt.ToString("yyyy-MM-dd") })
                }));
            }
        }

        if (Bereich("downloads"))
        {
            foreach (var d in (await _downloads.GetAllAsync()).Where(d => GruppenZugriff.Erlaubt(d.Gruppe, gruppen) && ImJahr(d.CreatedAt)))
            {
                if (!m.Leer && !m.Matches(string.Join(" ", d.OriginalName, d.Beschreibung, d.Klasse, d.Gruppe))) continue;
                treffer.Add((d.CreatedAt, new
                {
                    typ = "download", id = d.Id, titel = d.OriginalName, datum = d.CreatedAt.ToString("yyyy-MM-dd"),
                    gruppe = d.Gruppe, klasse = d.Klasse, auszug = d.Beschreibung,
                    url = $"{basis}/Downloads/File/{Uri.EscapeDataString(d.StoredName)}/{Uri.EscapeDataString(d.OriginalName)}",
                    anhaenge = new[] { new { id = d.Id, name = d.OriginalName, groesse_kb = d.Size / 1024 } }
                }));
            }
        }

        var sortiert = treffer.OrderByDescending(t => t.datum).ToList();
        return new
        {
            anzahl = sortiert.Count,
            gezeigt = Math.Min(max, sortiert.Count),
            treffer = sortiert.Take(max).Select(t => t.eintrag)
        };
    }

    // ── Einzelne Einträge ───────────────────────────────────────────────────

    public async Task<object?> MeetingAsync(string id, IReadOnlyCollection<string> gruppen, string basis)
    {
        var x = await _meetings.GetByIdAsync(id ?? "");
        if (x == null || !GruppenZugriff.Erlaubt(x.Gruppe, gruppen)) return null;
        return new
        {
            typ = "meeting", id = x.Id, titel = $"Meeting {x.MeetingNr}: {x.Thema}", datum = x.Datum.ToString("yyyy-MM-dd"),
            leitung = x.Leitung, status = x.Status, klasse = x.Klasse, gruppe = x.Gruppe, projekt = x.ProjectName,
            beschreibung = Kuerzen(Text(x.Beschreibung)),
            protokoll = Kuerzen(Text(x.Content)),
            url = $"{basis}/Meetings/Detail?id={Uri.EscapeDataString(x.Id)}",
            anhaenge = x.Files.Select(f => new
            {
                id = f.Id, name = f.OriginalName, groesse_kb = f.Size / 1024,
                url = $"{basis}/Meetings/File/{Uri.EscapeDataString(x.Id)}/{Uri.EscapeDataString(f.Id)}/{Uri.EscapeDataString(f.OriginalName)}"
            })
        };
    }

    public async Task<object?> TaskAsync(string id, IReadOnlyCollection<string> gruppen, string basis)
    {
        var x = await _todos.GetByIdAsync(id ?? "");
        if (x == null || !GruppenZugriff.Erlaubt(x.Gruppe, gruppen)) return null;
        return new
        {
            typ = "task", id = x.Id, titel = $"Task {x.TaskNr}: {x.Thema}", verantwortlich = x.Verantwortlich,
            angelegt = x.Anlagedatum.ToString("yyyy-MM-dd"), erledigen_bis = x.ErledigenBis.ToString("yyyy-MM-dd"),
            status = x.Erledigt ? "erledigt" : "offen", klasse = x.Klasse, gruppe = x.Gruppe, projekt = x.ProjectName,
            beschreibung = Kuerzen(Text(x.Beschreibung)),
            url = $"{basis}/Todos/Detail?id={Uri.EscapeDataString(x.Id)}",
            anhaenge = x.Files.Select(f => new
            {
                id = f.Id, name = f.OriginalName, groesse_kb = f.Size / 1024,
                url = $"{basis}/Todos/File/{Uri.EscapeDataString(x.Id)}/{Uri.EscapeDataString(f.Id)}/{Uri.EscapeDataString(f.OriginalName)}"
            })
        };
    }

    public async Task<object?> ProjektAsync(string id, IReadOnlyCollection<string> gruppen, string basis)
    {
        var p = await _projects.GetByIdAsync(id ?? "");
        if (p == null || !GruppenZugriff.Erlaubt(p.Gruppe, gruppen)) return null;
        var rest = MaxTextZeichen;
        var journal = new List<object>();
        foreach (var j in p.Journal.OrderByDescending(j => j.CreatedAt))
        {
            var inhalt = Text(j.Content);
            if (rest <= 0) { journal.Add(new { titel = j.Titel, datum = j.CreatedAt.ToString("yyyy-MM-dd"), inhalt = "(gekürzt)" }); continue; }
            if (inhalt.Length > rest) inhalt = inhalt[..rest] + " …";
            rest -= inhalt.Length;
            journal.Add(new
            {
                id = j.Id, titel = j.Titel, datum = j.CreatedAt.ToString("yyyy-MM-dd"), von = j.CreatedBy, inhalt,
                kommentare = j.Comments.Select(c => $"{c.CreatedAt:yyyy-MM-dd} {c.CreatedBy}: {c.Text}"),
                anhaenge = j.Files.Select(f => new
                {
                    id = f.Id, journal_id = j.Id, name = f.OriginalName, groesse_kb = f.Size / 1024,
                    url = $"{basis}/Projects/JournalFile/{Uri.EscapeDataString(p.Id)}/{Uri.EscapeDataString(j.Id)}/{Uri.EscapeDataString(f.Id)}"
                })
            });
        }
        return new
        {
            typ = "projekt", id = p.Id, titel = $"Projekt {p.ProjectNr}: {p.Name}", status = p.Status,
            projektleiter = p.Projektleiter, start = p.StartDatum?.ToString("yyyy-MM-dd"), ende = p.EndDatum?.ToString("yyyy-MM-dd"),
            gruppe = p.Gruppe, beschreibung = Kuerzen(Text(p.Beschreibung)),
            url = $"{basis}/Projects/Detail/{Uri.EscapeDataString(p.Id)}",
            journal
        };
    }

    /// <summary>Datei eines Meetings, Tasks, Projekt-Journals oder Downloads – nur mit Recht auf die Gruppe.</summary>
    public async Task<(string pfad, string name)?> AnhangAsync(string typ, string id, string dateiId, string? journalId, IReadOnlyCollection<string> gruppen)
    {
        switch ((typ ?? "").ToLowerInvariant())
        {
            case "meeting":
            {
                var x = await _meetings.GetByIdAsync(id ?? "");
                if (x == null || !GruppenZugriff.Erlaubt(x.Gruppe, gruppen)) return null;
                var f = x.Files.FirstOrDefault(f => f.Id == dateiId);
                return f == null ? null : (_meetings.GetFilePath(x.MeetingNr, f.StoredName), f.OriginalName);
            }
            case "task":
            {
                var x = await _todos.GetByIdAsync(id ?? "");
                if (x == null || !GruppenZugriff.Erlaubt(x.Gruppe, gruppen)) return null;
                var f = x.Files.FirstOrDefault(f => f.Id == dateiId);
                return f == null ? null : (_todos.GetFilePath(x.TaskNr, f.StoredName), f.OriginalName);
            }
            case "projekt":
            {
                var p = await _projects.GetByIdAsync(id ?? "");
                if (p == null || !GruppenZugriff.Erlaubt(p.Gruppe, gruppen)) return null;
                var j = p.Journal.FirstOrDefault(j => j.Id == journalId);
                var f = j?.Files.FirstOrDefault(f => f.Id == dateiId);
                return f == null ? null : (_projects.GetJournalFilePath(p.ProjectNr, j!.JournalNr, f.StoredName), f.OriginalName);
            }
            case "download":
            {
                var d = await _downloads.GetByIdAsync(id ?? "");
                if (d == null || !GruppenZugriff.Erlaubt(d.Gruppe, gruppen)) return null;
                return (_downloads.GetFilePath(d.StoredName), d.OriginalName);
            }
            default:
                return null;
        }
    }

    // ── Hilfen ──────────────────────────────────────────────────────────────

    /// <summary>HTML (TinyMCE) zu lesbarem Text: Absätze und Listen bleiben als Zeilen erhalten.</summary>
    public static string Text(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var s = Regex.Replace(html, @"<(script|style)[^>]*>.*?</\1>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<\s*br\s*/?>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<\s*li[^>]*>", "\n- ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"</\s*(p|div|h[1-6]|tr|table|ul|ol)\s*>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"</\s*t[dh]\s*>", " | ", RegexOptions.IgnoreCase);
        // Inline-Auszeichnung ohne Leerzeichen entfernen („<b>2025</b>.“ → „2025.“), übrige Tags trennen Wörter
        s = Regex.Replace(s, @"</?\s*(b|i|u|em|strong|span|a|sup|sub|mark|small|font)(\s[^>]*)?>", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<[^>]+>", " ");
        s = WebUtility.HtmlDecode(s);
        s = Regex.Replace(s, @"[ \t ]+", " ");
        s = Regex.Replace(s, @" *\n *", "\n");
        s = Regex.Replace(s, @"\n{3,}", "\n\n");
        return s.Trim();
    }

    private static string Kuerzen(string s) => s.Length > MaxTextZeichen ? s[..MaxTextZeichen] + " … (gekürzt)" : s;

    /// <summary>Trefferlogik wie _wSearch (S1 alle Wörter, S2 normalisiert, S3 Wort-Splits).</summary>
    private sealed class Matcher
    {
        private readonly string[] _tokens;
        private readonly string _normQ;

        public Matcher(string q)
        {
            _tokens = Regex.Split(q, @"[^a-zA-Z0-9äöüÄÖÜàáâãèéêëìíîïòóôõùúûý]+").Where(t => t.Length > 0).ToArray();
            _normQ = Norm(q);
        }

        public bool Leer => _tokens.Length == 0;

        private static string Norm(string? s) => string.IsNullOrEmpty(s) ? "" :
            Regex.Replace(s.ToLowerInvariant(), @"[^a-z0-9äöüàáâãèéêëìíîïòóôõùúûý]", "");

        public bool Matches(string combined)
        {
            if (string.IsNullOrEmpty(combined)) return false;
            if (_tokens.All(t => combined.Contains(t, StringComparison.OrdinalIgnoreCase))) return true;
            var normC = Norm(combined);
            if (_normQ.Length > 0 && normC.Contains(_normQ)) return true;
            if (_tokens.Length == 1 && _normQ.Length >= 6)
            {
                for (int i = 3; i <= _normQ.Length - 3; i++)
                    if (normC.Contains(_normQ[..i]) && normC.Contains(_normQ[i..])) return true;
            }
            return false;
        }

        /// <summary>Rund 300 Zeichen um das erste gefundene Wort (sonst Textanfang).</summary>
        public string Auszug(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var pos = _tokens.Select(t => text.IndexOf(t, StringComparison.OrdinalIgnoreCase)).Where(p => p >= 0).DefaultIfEmpty(0).Min();
            var start = Math.Max(0, pos - 100);
            var len = Math.Min(300, text.Length - start);
            var sb = new StringBuilder();
            if (start > 0) sb.Append('…');
            sb.Append(text.AsSpan(start, len).ToString().Replace('\n', ' '));
            if (start + len < text.Length) sb.Append('…');
            return sb.ToString();
        }
    }
}
