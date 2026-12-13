using Microsoft.AspNetCore.Mvc;

namespace SampleShop.Api.Controllers;

// No [Route] and no [ApiController]: reached through the conventional route in Program.cs.
public sealed class StatusController : Controller
{
    public IActionResult Index() => Content("ok");

    [HttpGet]
    public IActionResult Version() => Content("1.0");
}
