using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MyCMS2026.Models;
using MyCMS2026.Services;

namespace MyCMS2026.Pages.Todos;

[Authorize]
public class TodoDetailModel : PageModel
{
    private readonly TodoService _todos;
    private readonly GruppenZugriff _zugriff;
    public TodoDetailModel(TodoService todos, GruppenZugriff zugriff)
    {
        _todos   = todos;
        _zugriff = zugriff;
    }

    public TodoItem? Todo { get; set; }
    public string? ReturnPageId { get; set; }
    public string? ReturnProjectId { get; set; }
    public string? Gruppe { get; set; }

    public async Task<IActionResult> OnGetAsync(string? id, string? returnPageId, string? returnProjectId, string? gruppe)
    {
        if (string.IsNullOrEmpty(id)) return NotFound();
        Todo = await _todos.GetByIdAsync(id);
        if (Todo == null) return NotFound();
        // Gleiche Gruppenregel wie Listen und Suche (auch bei Direktlinks)
        if (!await _zugriff.ErlaubtAsync(User, Todo.Gruppe)) return Forbid();
        ReturnPageId = returnPageId;
        ReturnProjectId = returnProjectId;
        Gruppe = gruppe;
        return Page();
    }
}
