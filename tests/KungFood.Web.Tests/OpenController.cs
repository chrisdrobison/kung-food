using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Tests;

[ApiController]
[Route("/api/open")]
[AllowAnonymous]
public sealed class OpenController : ControllerBase
{
    [HttpGet]
    public ActionResult<string> Get() => "open";
}
