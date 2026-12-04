using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MyCMS2026.Services;

namespace MyCMS2026.Pages.Todos;

[Authorize]
public class TodoFileModel : PageModel
{
    private readonly TodoService _todos;
    private readonly GruppenZugriff _zugriff;
    public TodoFileModel(TodoService todos, GruppenZugriff zugriff)
    {
        _todos   = todos;
        _zugriff = zugriff;
    }

    public async Task<IActionResult> OnGetAsync(string id, string fileId, string? fileName = null)
    {
        var todo = await _todos.GetByIdAsync(id);
        if (todo == null) return NotFound();
        if (!await _zugriff.ErlaubtAsync(User, todo.Gruppe)) return Forbid();

        var file = todo.Files.FirstOrDefault(f => f.Id == fileId);
        if (file == null) return NotFound();

        var path = _todos.GetFilePath(todo.TaskNr, file.StoredName);
        if (!System.IO.File.Exists(path)) return NotFound();

        var ext  = Path.GetExtension(file.StoredName).ToLowerInvariant();
        var mime = ext switch
        {
            ".pdf"  => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png"  => "image/png",
            ".zip"  => "application/zip",
            ".txt"  => "text/plain",
            _       => "application/octet-stream"
        };

        FileHelper.SetContentDisposition(Response, file.OriginalName, ext);
        return PhysicalFile(path, mime);
    }
}
