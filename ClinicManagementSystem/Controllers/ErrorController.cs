using System.Diagnostics;
using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClinicManagementSystem.Controllers;

/// <summary>Friendly error pages. Exception details are logged, never shown to users.</summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken] // error pages change nothing; a re-executed POST (e.g. a 429) must still render
[Route("Error")]
public class ErrorController : Controller
{
    private readonly ILogger<ErrorController> _logger;

    public ErrorController(ILogger<ErrorController> logger) => _logger = logger;

    [Route("")]
    public IActionResult Index()
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        if (feature?.Error is not null)
            _logger.LogError(feature.Error, "Unhandled exception at {Path}", feature.Path);
        return View("~/Views/Shared/Error.cshtml",
            new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier, StatusCode = 500 });
    }

    [Route("{code:int}")]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code;
        return View("~/Views/Shared/Error.cshtml",
            new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier, StatusCode = code });
    }
}
