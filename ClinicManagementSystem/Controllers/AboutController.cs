using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicManagementSystem.Controllers;

[AllowAnonymous]
public class AboutController : Controller
{
    public IActionResult Index() => View();
}
