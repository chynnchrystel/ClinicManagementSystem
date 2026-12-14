using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClinicManagementSystem.Controllers;

/// <summary>Answers the chat widget shown to signed-in users. The app does not save what is asked.</summary>
[Authorize]
public class AssistantController : AppController
{
    private readonly IAssistantService _assistant;

    public AssistantController(IAssistantService assistant) => _assistant = assistant;

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting(RateLimitPolicies.Assistant)]
    public async Task<IActionResult> Ask([FromBody] AssistantRequest? request, CancellationToken ct)
    {
        if (request is null || !ModelState.IsValid)
            return BadRequest(new { message = $"Please type a question of up to {AssistantService.MaxQuestionLength} characters." });

        var role = Roles.All.FirstOrDefault(User.IsInRole) ?? Roles.Patient;
        var reply = await _assistant.AskAsync(request.Message, role, ct);
        return Json(new { answer = reply.Answer, source = reply.Source });
    }
}
