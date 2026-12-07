using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Tests;

[ApiController]
[Route("/api/recipes")]
public sealed class RecipesController : ControllerBase
{
    [HttpGet]
    public ActionResult<string> Get() => "recipes";
}
