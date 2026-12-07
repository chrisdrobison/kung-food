using KungFood.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Controllers;

/// <summary>Tells a caller the API is up.</summary>
[ApiController]
[Route("/api/ping")]
public sealed class PingController : ControllerBase
{
    /// <summary>Answers with pong.</summary>
    /// <response code="200">The API is reachable.</response>
    [HttpGet(Name = "Ping")]
    [AllowAnonymous]
    [ProducesResponseType<Pong>(StatusCodes.Status200OK)]
    public ActionResult<Pong> Get() => new Pong("pong");
}
