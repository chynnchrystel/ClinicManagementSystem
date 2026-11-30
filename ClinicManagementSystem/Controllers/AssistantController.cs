using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicManagementSystem.Controllers;

/// <summary>Endpoint used by the floating chat widget. Anti-forgery protected like every POST.</summary>
[Authorize]
public class AssistantController : Controller
{
    private readonly IAssistantService _assistant;

    public AssistantController(IAssistantService assistant) => _assistant = assistant;

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask([FromBody] AssistantRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(new { answer = "Please type a question (up to 500 characters)." });
        var reply = await _assistant.AskAsync(request.Message, ct);
        return Json(new { answer = reply.Answer, source = reply.Source });
    }
}
