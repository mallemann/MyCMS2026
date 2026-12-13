using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MyCMS2026.Models;
using MyCMS2026.Services;

namespace MyCMS2026.Pages.Vault;

[Authorize]
public class VaultIndexModel : PageModel
{
    private readonly VaultService _vault;
    private readonly NavigationService _nav;

    public VaultIndexModel(VaultService vault, NavigationService nav)
    {
        _vault = vault;
        _nav   = nav;
    }

    public List<VaultFolder> Folders { get; private set; } = new();
    public string? Gruppe  { get; private set; }
    public string? Search  { get; private set; }

    /// <summary>
    /// Administrator oder Bearbeiterrolle der Vault-Seite: darf Ordner erstellen, umbenennen und löschen
    /// sowie Dateien hochladen, umbenennen, beschreiben und löschen.
    /// </summary>
    public bool CanEdit { get; private set; }

    public async Task<IActionResult> OnGetAsync(string? gruppe, string? search)
    {
        if (!await CanAccessAsync(gruppe)) return Forbid();

        Gruppe = gruppe;
        Search = search;
        CanEdit = await CanAccessAsync(gruppe, requireExtended: true);
        await LoadAsync();
        return Page();
    }

    // ── Datei hochladen ──────────────────────────────────────────────────

    public async Task<IActionResult> OnPostUploadAsync(IFormFile uploadFile, string? description, string? subfolder, string? gruppe)
    {
        // Hochladen erfordert erweiterte Rechte auf der zugehörigen Vault-Seite
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();

        if (uploadFile != null && uploadFile.Length > 0)
            await _vault.UploadAsync(gruppe ?? "", uploadFile, description ?? "", User.Identity?.Name ?? "", subfolder ?? "");
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── Datei löschen ────────────────────────────────────────────────────

    public async Task<IActionResult> OnPostDeleteAsync(string fileName, string? subfolder, string? gruppe)
    {
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();
        _vault.DeleteFile(gruppe ?? "", fileName, subfolder ?? "");
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── Datei umbenennen ─────────────────────────────────────────────────

    public async Task<IActionResult> OnPostRenameAsync(string fileName, string newName, string? subfolder, string? gruppe)
    {
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();
        _vault.RenameFile(gruppe ?? "", fileName, newName ?? fileName, subfolder ?? "");
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── Beschreibung aktualisieren ───────────────────────────────────────

    public async Task<IActionResult> OnPostUpdateDescriptionAsync(string fileName, string? description, string? subfolder, string? gruppe)
    {
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();
        _vault.UpdateDescription(gruppe ?? "", fileName, description ?? "", subfolder ?? "");
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── Ordner erstellen ─────────────────────────────────────────────────

    public async Task<IActionResult> OnPostCreateFolderAsync(string folderName, string? gruppe)
    {
        // Wie beim Hochladen: erweiterte Rechte auf der zugehörigen Vault-Seite
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();
        _vault.CreateFolder(gruppe ?? "", folderName ?? "");
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── Ordner löschen ───────────────────────────────────────────────────

    public async Task<IActionResult> OnPostDeleteFolderAsync(string folderName, string? gruppe, bool mitDateien = false)
    {
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();
        // Einen Ordner mit Dateien löscht der Dienst nur mit mitDateien=true (zweite Bestätigung)
        _vault.DeleteFolder(gruppe ?? "", folderName ?? "", mitDateien);
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── Ordner umbenennen ────────────────────────────────────────────────

    public async Task<IActionResult> OnPostRenameFolderAsync(string folderName, string newName, string? gruppe)
    {
        if (!await CanAccessAsync(gruppe, requireExtended: true)) return Forbid();
        _vault.RenameFolder(gruppe ?? "", folderName ?? "", newName ?? "");
        return RedirectToPage(new { gruppe = NullIfEmpty(gruppe) });
    }

    // ── intern ───────────────────────────────────────────────────────────

    /// <summary>Gruppenzugriff anhand der Nav-Berechtigungen (wVault-Einträge) prüfen.</summary>
    private Task<bool> CanAccessAsync(string? gruppe, bool requireExtended = false)
    {
        var roles = User.Claims
            .Where(c => c.Type == System.Security.Claims.ClaimTypes.Role)
            .Select(c => c.Value);
        return _nav.CanAccessVaultGruppeAsync(gruppe, roles, requireExtended);
    }

    private async Task LoadAsync()
    {
        await Task.CompletedTask;
        var folders = _vault.GetFolders(Gruppe ?? "");

        if (!string.IsNullOrWhiteSpace(Search))
        {
            foreach (var f in folders)
                f.Files = f.Files.Where(fi =>
                    fi.FileName.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
                    fi.Description.Contains(Search, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        Folders = folders;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
