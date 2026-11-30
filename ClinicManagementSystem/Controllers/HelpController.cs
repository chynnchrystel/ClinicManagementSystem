using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicManagementSystem.Controllers;

/// <summary>"How it works" guide, tailored to the signed-in user's role.</summary>
[Authorize]
public class HelpController : Controller
{
    public IActionResult Index() => View();
}
