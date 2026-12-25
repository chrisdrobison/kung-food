using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.Blobs;
using KungFood.Web.PublicPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>
/// The public pages of a cookbook, read by anyone with its link and no account: the token in the address is the only credential.
/// Every way of not being there is the same 404 page. They answer HEAD as GET, for the services that preview a link.
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[AllowAnonymous]
public sealed class PublicCookbookPagesController(
    IMessageBus bus,
    PublicPageRenderer renderer,
    PublicPageSettings settings
) : ControllerBase
{
    private const string Html = "text/html; charset=utf-8";

    /// <summary>Shows a cookbook and its recipes.</summary>
    /// <response code="200">The page, as HTML.</response>
    /// <response code="404">The link is unknown, was turned off, or its cookbook was deleted: all the same 404 page.</response>
    [AcceptVerbs("GET", "HEAD", Route = "/c/{token}", Name = "ReadPublicCookbook")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult<string>> ShowCookbook(
        string token,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<PublicCookbookPage>>(
            new ReadPublicCookbook(token),
            cancellationToken
        );
        if (read.HasError<NoSuchPublicPage>())
            return await RenderNotFoundAsync();

        var (head, model) = PublicPageViews.BuildCookbookPage(read.Value, token, settings.Origin);
        return await RenderPageAsync<CookbookPage>(
            new() { [nameof(CookbookPage.Head)] = head, [nameof(CookbookPage.Model)] = model }
        );
    }

    /// <summary>Shows a recipe of the cookbook.</summary>
    /// <response code="200">The page, as HTML.</response>
    /// <response code="404">The link is unknown or turned off, or the recipe is not in the cookbook now: all the same 404 page.</response>
    [AcceptVerbs("GET", "HEAD", Route = "/c/{token}/{recipeId:guid}", Name = "ReadPublicRecipe")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult<string>> ShowRecipe(
        string token,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<PublicRecipePage>>(
            new ReadPublicRecipe(token, recipeId, settings.Origin),
            cancellationToken
        );
        if (read.HasError<NoSuchPublicPage>())
            return await RenderNotFoundAsync();

        var (head, model) = PublicPageViews.BuildRecipePage(read.Value, token, settings.Origin);
        return await RenderPageAsync<RecipePage>(
            new() { [nameof(RecipePage.Head)] = head, [nameof(RecipePage.Model)] = model }
        );
    }

    /// <summary>Reads one sized copy of a recipe's photo.</summary>
    /// <response code="200">The image.</response>
    /// <response code="404">The link is unknown or turned off, the recipe is not in the cookbook, or it has no such photo that is ready: all the same 404 page.</response>
    [AcceptVerbs(
        "GET",
        "HEAD",
        Route = "/c/{token}/{recipeId:guid}/photo/{variant}",
        Name = "ReadPublicRecipePhotoImage"
    )]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/avif", "image/webp")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult> GetPhotoImage(
        string token,
        Guid recipeId,
        string variant,
        [FromQuery] string? v,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Blob>>(
            new ReadPublicRecipePhotoImage(token, recipeId, variant),
            cancellationToken
        );
        if (read.HasError<NoSuchPublicPage>())
            return await RenderNotFoundAsync();

        PublicPageHeaders.Apply(Response, page: false);
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(read.Value.Content, read.Value.ContentType);
    }

    /// <summary>Reads one of the fonts the pages are set in.</summary>
    /// <response code="200">The font.</response>
    /// <response code="404">There is no such font: the same 404 page.</response>
    [AcceptVerbs("GET", "HEAD", Route = "/c/fonts/{name}", Name = "ReadPublicFont")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "font/woff2")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult> GetFont(string name)
    {
        if (!PublicFonts.Files.TryGetValue(name, out var font))
            return await RenderNotFoundAsync();

        PublicPageHeaders.Apply(Response, page: false);
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(font, "font/woff2");
    }

    /// <summary>Any other address under <c>/c/</c> is the same 404 page, and does not fall through to the app.</summary>
    /// <response code="404">The 404 page.</response>
    [AcceptVerbs("GET", "HEAD", Route = "/c/{**rest}", Name = "ReadNoPublicPage")]
    [ProducesResponseType<string>(StatusCodes.Status404NotFound, "text/html")]
    public async Task<ActionResult<string>> ShowNotFound(string? rest) =>
        await RenderNotFoundAsync();

    private async Task<ContentResult> RenderPageAsync<TComponent>(
        Dictionary<string, object?> parameters
    )
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        PublicPageHeaders.Apply(Response, page: true);
        return Content(await renderer.RenderAsync<TComponent>(parameters), Html);
    }

    private async Task<ContentResult> RenderNotFoundAsync()
    {
        PublicPageHeaders.Apply(Response, page: true, gone: true);
        Response.StatusCode = StatusCodes.Status404NotFound;
        return Content(await renderer.RenderAsync<NotFoundPage>([]), Html);
    }
}
