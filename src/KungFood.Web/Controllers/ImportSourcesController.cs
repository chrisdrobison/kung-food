using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Imports;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Controllers;

/// <summary>Which outside places a member may import from, and what the browser needs to reach them.</summary>
[ApiController]
[Route("/api/import-sources")]
[Authorize(Policy = SignedInPolicy.Name)]
public sealed class ImportSourcesController(DriveImportAvailability drive) : ControllerBase
{
    /// <summary>Says what the browser needs to open Google's Picker for a Google Drive import.</summary>
    /// <remarks>The values are public: the Picker sends them to Google. The answer is 404 when this server is not set up for Drive, so the import page knows not to offer it.</remarks>
    /// <response code="200">The sign-in client, the Picker's developer key and the Cloud project number.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">Google Drive is not set up on this server.</response>
    [HttpGet("google-drive", Name = "GetGoogleDriveSettings")]
    [ProducesResponseType<DrivePickerSettings>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public ActionResult<DrivePickerSettings> GetDrivePickerSettings() =>
        drive.Picker is { } picker
            ? Ok(picker)
            : StatusCode(
                Problems.DriveNotConfigured.Status,
                Problems.DriveNotConfigured.CreateProblemDetails(
                    "Google Drive is not set up on this server."
                )
            );
}
