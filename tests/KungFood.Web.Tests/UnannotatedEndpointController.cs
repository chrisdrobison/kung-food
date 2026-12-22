using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Tests;

[ApiController]
[Route("/api/recipes")]
public sealed class UnannotatedEndpointController : ControllerBase
{
    [HttpGet]
    public ActionResult<string> Get() => "recipes";
}
