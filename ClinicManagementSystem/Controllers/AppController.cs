using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClinicManagementSystem.Controllers;

/// <summary>Small shared helpers for all controllers (toast messages, actor name, enum dropdowns).</summary>
public abstract class AppController : Controller
{
    protected const int PageSize = 10;

    /// <summary>Queues a Bootstrap toast rendered by _Layout after the redirect.</summary>
    protected void Toast(string message, string type = "success")
    {
        TempData["ToastMessage"] = message;
        TempData["ToastType"] = type;
    }

    /// <summary>
    /// Friendly page for a Doctor/Patient login that is not linked to a doctor or patient record yet
    /// (instead of a bare 403/404 that does not tell the user what to do).
    /// </summary>
    protected IActionResult NoProfile() => View("~/Views/Dashboard/NoProfile.cshtml");

    protected string Actor => User.Identity?.Name ?? "System";

    protected bool IsAjaxRequest =>
        string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    protected static IEnumerable<SelectListItem> EnumOptions<TEnum>(TEnum? selected = null) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(e => new SelectListItem(e.ToString(), e.ToString(), selected.HasValue && selected.Value.Equals(e)));
}
