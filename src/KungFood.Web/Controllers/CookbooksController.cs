using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Cookbooks;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;
using CookbookDuplicates = KungFood.Contracts.CookbookDuplicates;

namespace KungFood.Web.Controllers;

/// <summary>A household's cookbooks: named, ordered collections of its recipes.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class CookbooksController(IMessageBus bus) : ControllerBase
{
    private const string SectionRoute = "cookbooks/{cookbookId:guid}/sections/{sectionId:guid}";
    private const string AcceptedSectionsRoute = "cookbooks/{cookbookId:guid}/sections/accepted";
    private const string AcceptedTagsRoute = "cookbooks/{cookbookId:guid}/tags/accepted";
    private const string RecipeInCookbook = "cookbooks/{cookbookId:guid}/recipes/{recipeId:guid}";

    /// <summary>Lists the household's cookbooks.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The cookbooks by name, each with how many recipes it holds.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("cookbooks", Name = "ListCookbooks")]
    [ProducesResponseType<IReadOnlyList<CookbookListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<CookbookListItem>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(HttpContext.GetCaller()),
            cancellationToken
        );
        return Ok((IReadOnlyList<CookbookListItem>)[.. listed.Select(c => c.ToListItem())]);
    }

    /// <summary>Reads one cookbook with its recipes in the cookbook's order.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The cookbook and its recipes, shaped as the recipe list shows them.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpGet("cookbooks/{cookbookId:guid}", Name = "GetCookbook")]
    [ProducesResponseType<CookbookDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CookbookDetail>> Get(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<CookbookContents>>(
            new GetCookbook(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read);
    }

    /// <summary>Starts an empty cookbook.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The cookbook's name and optional description.</param>
    /// <response code="201">The new cookbook, with no recipes.</response>
    /// <response code="400">The name is blank or over 80 characters, or the description is over 500, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="409">Another cookbook of the household has the same name, ignoring case and accents.</response>
    [HttpPost("cookbooks", Name = "CreateCookbook")]
    [ProducesResponseType<CookbookListItem>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CookbookListItem>> Create(
        Guid householdId,
        NewCookbook request,
        CancellationToken cancellationToken
    )
    {
        var created = await bus.InvokeAsync<Result<Cookbook>>(
            new CreateCookbook(HttpContext.GetCaller(), request.Name ?? "", request.Description),
            cancellationToken
        );
        return created.IsSuccess
            ? CreatedAtRoute(
                "GetCookbook",
                new { householdId, cookbookId = created.Value.Id },
                created.Value.ToNewListItem()
            )
            : ToRefusal(created);
    }

    /// <summary>Renames a cookbook, replaces its description and, when one is given, its colour.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">What the name, description and colour become.</param>
    /// <response code="200">The cookbook as changed.</response>
    /// <response code="400">The name is blank or over 80 characters, or the description is over 500, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="409">Another cookbook of the household has the same name, ignoring case and accents.</response>
    [HttpPut("cookbooks/{cookbookId:guid}", Name = "UpdateCookbook")]
    [ProducesResponseType<CookbookListItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CookbookListItem>> Update(
        Guid householdId,
        Guid cookbookId,
        CookbookChanges request,
        CancellationToken cancellationToken
    )
    {
        var updated = await bus.InvokeAsync<Result<CookbookListing>>(
            new UpdateCookbook(
                HttpContext.GetCaller(),
                cookbookId,
                request.Name ?? "",
                request.Description,
                request.Colour?.ToDomain()
            ),
            cancellationToken
        );
        return updated.IsSuccess ? Ok(updated.Value.ToListItem()) : ToRefusal(updated);
    }

    /// <summary>Chooses which recipe's picture a cookbook shows.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The recipe, or null to go back to the first with a photo.</param>
    /// <response code="204">The cookbook shows that recipe's picture while the recipe is in it.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such cookbook in it, or the recipe is not in the cookbook.</response>
    [HttpPut("cookbooks/{cookbookId:guid}/cover", Name = "SetCookbookCover")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SetCover(
        Guid householdId,
        Guid cookbookId,
        CookbookCoverChange request,
        CancellationToken cancellationToken
    )
    {
        var set = await bus.InvokeAsync<Result>(
            new SetCookbookCover(HttpContext.GetCaller(), cookbookId, request.RecipeId),
            cancellationToken
        );
        return set.IsSuccess ? NoContent() : ToRefusal(set);
    }

    /// <summary>Says that recipes found as likely duplicates are different, or takes that back.</summary>
    /// <remarks>
    /// It is kept for the household, for every two of the recipes, and holds in every cookbook. Marking recipes already marked is fine.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The recipes and which way.</param>
    /// <response code="204">The household's pairs are as asked.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="409">The ids are not 2 to 50 recipes of the cookbook, each once. Nothing changed.</response>
    [HttpPut("cookbooks/{cookbookId:guid}/duplicates/different", Name = "SetRecipesDifferent")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> SetDifferent(
        Guid householdId,
        Guid cookbookId,
        CookbookDifferentRecipes request,
        CancellationToken cancellationToken
    )
    {
        var set = await bus.InvokeAsync<Result>(
            new SetRecipesDifferent(
                HttpContext.GetCaller(),
                cookbookId,
                request.RecipeIds ?? [],
                request.Different
            ),
            cancellationToken
        );
        return set.IsSuccess ? NoContent() : ToRefusal(set);
    }

    /// <summary>Deletes a cookbook. Its recipes are kept.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="204">The cookbook is gone; its recipes are still in the household.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpDelete("cookbooks/{cookbookId:guid}", Name = "DeleteCookbook")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var deleted = await bus.InvokeAsync<Result>(
            new DeleteCookbook(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return deleted.IsSuccess ? NoContent() : ToRefusal(deleted);
    }

    /// <summary>Puts a recipe at the end of a cookbook.</summary>
    /// <remarks>A recipe that is already in the cookbook stays where it is and the answer is still 204.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The recipe is in the cookbook.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such cookbook in it, or no such recipe in it.</response>
    /// <response code="409">The cookbook already holds 500 recipes.</response>
    [HttpPut(RecipeInCookbook, Name = "AddRecipeToCookbook")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> AddRecipe(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result>(
            new AddRecipeToCookbook(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return added.IsSuccess ? NoContent() : ToRefusal(added);
    }

    /// <summary>Takes a recipe out of a cookbook. The recipe itself is kept.</summary>
    /// <remarks>A recipe that is not in the cookbook is left as it is and the answer is still 204.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The recipe is not in the cookbook.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpDelete(RecipeInCookbook, Name = "RemoveRecipeFromCookbook")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> RemoveRecipe(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemoveRecipeFromCookbook(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : ToRefusal(removed);
    }

    /// <summary>Sets the order of a cookbook's recipes and sections.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The recipes in no section, then each section with its recipes: every recipe and every section the cookbook holds, each once.</param>
    /// <response code="204">The cookbook lists its recipes and sections in that order.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="409">The ids are not exactly the recipes and sections the cookbook holds now, each once. Nothing changed.</response>
    [HttpPut("cookbooks/{cookbookId:guid}/order", Name = "SetCookbookOrder")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> SetOrder(
        Guid householdId,
        Guid cookbookId,
        CookbookOrder request,
        CancellationToken cancellationToken
    )
    {
        var ordered = await bus.InvokeAsync<Result>(
            new SetCookbookOrder(
                HttpContext.GetCaller(),
                cookbookId,
                request.RecipeIds ?? [],
                request.ToDomain()
            ),
            cancellationToken
        );
        return ordered.IsSuccess ? NoContent() : ToRefusal(ordered);
    }

    /// <summary>Makes an empty section at the end of a cookbook.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The section's name.</param>
    /// <response code="201">The new section, with no recipes.</response>
    /// <response code="400">The name is blank or over 80 characters, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="409">Another section of the cookbook has the same name, ignoring case and accents, or the cookbook already has 50 sections.</response>
    [HttpPost("cookbooks/{cookbookId:guid}/sections", Name = "AddCookbookSection")]
    [ProducesResponseType<CookbookSectionItem>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CookbookSectionItem>> AddSection(
        Guid householdId,
        Guid cookbookId,
        CookbookSectionName request,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result<CookbookSection>>(
            new AddCookbookSection(HttpContext.GetCaller(), cookbookId, request.Name ?? ""),
            cancellationToken
        );
        return added.IsSuccess
            ? CreatedAtRoute("GetCookbook", new { householdId, cookbookId }, added.Value.ToItem())
            : ToRefusal(added);
    }

    /// <summary>Finds the recipes of a cookbook that look like the same dish.</summary>
    /// <remarks>
    /// Code compares them, as an import is compared with the household's recipes; no model is asked and nothing is saved.
    /// Two recipes look alike when they were saved from one page, have the same title words, or have similar titles and nearly the same foods.
    /// Recipes linked directly or through another are one group. A cookbook with fewer than 2 recipes answers no groups.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The groups, in the cookbook's order of their first recipe, each with its recipes in the cookbook's order and why they look alike.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpGet("cookbooks/{cookbookId:guid}/duplicates", Name = "FindCookbookDuplicates")]
    [ProducesResponseType<CookbookDuplicates>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CookbookDuplicates>> FindDuplicates(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var found = await bus.InvokeAsync<Result<IReadOnlyList<DuplicateGroup>>>(
            new FindCookbookDuplicates(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return found.IsSuccess ? Ok(found.Value.ToDuplicates()) : ToRefusal(found);
    }

    /// <summary>Suggests sections for the recipes of a cookbook that are in no section.</summary>
    /// <remarks>
    /// A model sorts them into the sections the cookbook has or new ones, and code guards the answer; nothing is saved.
    /// Fewer than 2 recipes in no section answer no sections, and no model is asked. A recipe in a section is never sent or moved.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The suggested sections, those the cookbook has first, each with its recipes in the cookbook's order.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("cookbooks/{cookbookId:guid}/section-suggestions", Name = "SuggestCookbookSections")]
    [ProducesResponseType<CookbookSectionSuggestions>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<CookbookSectionSuggestions>> SuggestSections(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var suggested = await bus.InvokeAsync<Result<IReadOnlyList<SuggestedSection>>>(
            new SuggestCookbookSections(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return suggested.IsSuccess ? Ok(suggested.Value.ToSuggestions()) : ToRefusal(suggested);
    }

    /// <summary>Puts recipes in no section into sections of a cookbook, making new sections at its end.</summary>
    /// <remarks>
    /// All or nothing. Each new section is made in the order sent, with its recipes; recipes for a section the cookbook has go at its end.
    /// Every other recipe keeps its place and order, and who added a recipe and when are kept.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The sections to add recipes to, as `section-suggestions` answered them, in whole or in part.</param>
    /// <response code="200">The cookbook's sections as they are now, with their recipes, in order.</response>
    /// <response code="400">A new section's name is blank or over 80 characters (`cookbook-section-name-invalid`), or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="409">The sections do not fit the cookbook as it is now (`cookbook-sections-mismatch`), a new name is another section's or is used twice (`cookbook-section-name-taken`), or the cookbook would have over 50 sections (`cookbook-sections-full`). Nothing changed.</response>
    [HttpPost(AcceptedSectionsRoute, Name = "AddSuggestedCookbookSections")]
    [ProducesResponseType<IReadOnlyList<CookbookSectionItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<CookbookSectionItem>>> AddSuggestedSections(
        Guid householdId,
        Guid cookbookId,
        AcceptedCookbookSections request,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result<IReadOnlyList<CookbookSection>>>(
            new AddSuggestedCookbookSections(
                HttpContext.GetCaller(),
                cookbookId,
                request.ToDomain()
            ),
            cancellationToken
        );
        return added.IsSuccess
            ? Ok((IReadOnlyList<CookbookSectionItem>)[.. added.Value.Select(x => x.ToItem())])
            : ToRefusal(added);
    }

    /// <summary>Suggests tags for the recipes of a cookbook.</summary>
    /// <remarks>
    /// A model suggests tags and code guards the answer; nothing is saved. A cookbook with no recipe answers no tags, and no model is asked.
    /// Tags are only added: none is removed or renamed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The suggested tags, those the household has first, each with its recipes in the cookbook's order.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("cookbooks/{cookbookId:guid}/tag-suggestions", Name = "SuggestCookbookTags")]
    [ProducesResponseType<CookbookTagSuggestions>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<CookbookTagSuggestions>> SuggestTags(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var suggested = await bus.InvokeAsync<Result<IReadOnlyList<SuggestedTag>>>(
            new SuggestCookbookTags(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return suggested.IsSuccess ? Ok(suggested.Value.ToSuggestions()) : ToRefusal(suggested);
    }

    /// <summary>Puts suggested tags on recipes of a cookbook.</summary>
    /// <remarks>
    /// Each recipe that gains a tag is saved as its next version, by the caller, one at a time, as renaming a tag does; the new tags go after the recipe's own, in the order sent.
    /// A recipe that has a tag already is skipped, so asking again finishes a change that stopped part way. Everything is checked before the first save.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The tags to put on recipes, as `tag-suggestions` answered them, in whole or in part.</param>
    /// <response code="200">How many recipes gained a tag.</response>
    /// <response code="400">A label is blank, over 40 characters, or has a comma or a control character (`tag-name-invalid`), or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    /// <response code="409">The tags do not fit the cookbook as it is now (`cookbook-tags-mismatch`), or a recipe kept changing while it was saved (`recipe-changed`); ask again to finish.</response>
    [HttpPost(AcceptedTagsRoute, Name = "AddSuggestedCookbookTags")]
    [ProducesResponseType<CookbookTagsAdded>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CookbookTagsAdded>> AddSuggestedTags(
        Guid householdId,
        Guid cookbookId,
        AcceptedCookbookTags request,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result<int>>(
            new AddSuggestedCookbookTags(HttpContext.GetCaller(), cookbookId, request.ToDomain()),
            cancellationToken
        );
        return added.IsSuccess ? Ok(new CookbookTagsAdded(added.Value)) : ToRefusal(added);
    }

    /// <summary>Renames a section.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <param name="request">The section's new name.</param>
    /// <response code="200">The section as changed.</response>
    /// <response code="400">The name is blank or over 80 characters, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such cookbook in it, or no such section in the cookbook.</response>
    /// <response code="409">Another section of the cookbook has the same name, ignoring case and accents.</response>
    [HttpPut(SectionRoute, Name = "RenameCookbookSection")]
    [ProducesResponseType<CookbookSectionItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CookbookSectionItem>> RenameSection(
        Guid householdId,
        Guid cookbookId,
        Guid sectionId,
        CookbookSectionName request,
        CancellationToken cancellationToken
    )
    {
        var renamed = await bus.InvokeAsync<Result<CookbookSection>>(
            new RenameCookbookSection(
                HttpContext.GetCaller(),
                cookbookId,
                sectionId,
                request.Name ?? ""
            ),
            cancellationToken
        );
        return renamed.IsSuccess ? Ok(renamed.Value.ToItem()) : ToRefusal(renamed);
    }

    /// <summary>Removes a section. Its recipes stay in the cookbook, at the end of those in no section.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="sectionId">The section's id.</param>
    /// <response code="204">The section is gone; its recipes are still in the cookbook.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such cookbook in it, or no such section in the cookbook.</response>
    [HttpDelete(SectionRoute, Name = "RemoveCookbookSection")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> RemoveSection(
        Guid householdId,
        Guid cookbookId,
        Guid sectionId,
        CancellationToken cancellationToken
    )
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemoveCookbookSection(HttpContext.GetCaller(), cookbookId, sectionId),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : ToRefusal(removed);
    }

    /// <summary>Lists the cookbooks a recipe is in.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The cookbooks that hold the recipe, by name.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("recipes/{recipeId:guid}/cookbooks", Name = "ListCookbooksOfRecipe")]
    [ProducesResponseType<IReadOnlyList<RecipeCookbookItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeCookbookItem>>> ListOfRecipe(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok(
                (IReadOnlyList<RecipeCookbookItem>)
                    [.. listed.Value.Select(c => new RecipeCookbookItem(c.Id, c.Name))]
            )
            : ToRefusal(listed);
    }

    private ActionResult ToRefusal(ResultBase result)
    {
        switch (result.Errors[0])
        {
            case CookbookNameInvalid refusal:
                var invalid = Problems.CookbookNameInvalid.CreateProblemDetails(
                    refusal.Problem == CookbookNameProblem.Blank
                        ? "A cookbook needs a name."
                        : $"A cookbook's name is at most {CookbookRules.NameMaxLength} characters."
                );
                invalid.Extensions["reason"] =
                    refusal.Problem == CookbookNameProblem.Blank ? "blank" : "too-long";
                return StatusCode(Problems.CookbookNameInvalid.Status, invalid);
            case CookbookSectionNameInvalid refusal:
                var sectionInvalid = Problems.CookbookSectionNameInvalid.CreateProblemDetails(
                    refusal.Problem == CookbookNameProblem.Blank
                        ? "A section needs a name."
                        : $"A section's name is at most {CookbookRules.NameMaxLength} characters."
                );
                sectionInvalid.Extensions["reason"] =
                    refusal.Problem == CookbookNameProblem.Blank ? "blank" : "too-long";
                return StatusCode(Problems.CookbookSectionNameInvalid.Status, sectionInvalid);
            case CookbookSectionNameTaken:
                return StatusCode(
                    Problems.CookbookSectionNameTaken.Status,
                    Problems.CookbookSectionNameTaken.CreateProblemDetails(
                        "Another section of the cookbook has that name, ignoring case and accents."
                    )
                );
            case CookbookSectionsFull refusal:
                return StatusCode(
                    Problems.CookbookSectionsFull.Status,
                    Problems.CookbookSectionsFull.CreateProblemDetails(
                        $"A cookbook has at most {refusal.Limit} sections."
                    )
                );
            case SuggestedSectionsMismatch:
                return StatusCode(
                    Problems.CookbookSectionsMismatch.Status,
                    Problems.CookbookSectionsMismatch.CreateProblemDetails(
                        "Those sections no longer fit the cookbook. Read it again."
                    )
                );
            case CookbookDuplicatesMismatch:
                return StatusCode(
                    Problems.CookbookDuplicatesMismatch.Status,
                    Problems.CookbookDuplicatesMismatch.CreateProblemDetails(
                        "Those recipes no longer fit the cookbook. Read it again."
                    )
                );
            case SuggestedTagsMismatch:
                return StatusCode(
                    Problems.CookbookTagsMismatch.Status,
                    Problems.CookbookTagsMismatch.CreateProblemDetails(
                        "Those tags no longer fit the cookbook. Read it again."
                    )
                );
            case TagNameInvalid refusal:
                var nameProblem = Problems.TagNameInvalid.CreateProblemDetails(
                    $"A tag name is not valid: {RecipeRefusals.DescribeTagProblem(refusal.Problem)}."
                );
                nameProblem.Extensions["reason"] = RecipeRefusals.GetTagReasonCode(refusal.Problem);
                return StatusCode(Problems.TagNameInvalid.Status, nameProblem);
            case RecipeVersionConflict:
                var changed = RecipeRefusals.ToProblem(result.Errors[0])!;
                return StatusCode(changed.Status!.Value, changed);
            case NoSuchCookbookSection:
                return StatusCode(
                    Problems.NoSuchCookbookSection.Status,
                    Problems.NoSuchCookbookSection.CreateProblemDetails(
                        "There is no section with that id in this cookbook."
                    )
                );
            case CookbookNameTaken:
                return StatusCode(
                    Problems.CookbookNameTaken.Status,
                    Problems.CookbookNameTaken.CreateProblemDetails(
                        "Another cookbook of the household has that name, ignoring case and accents."
                    )
                );
            case CookbookDescriptionTooLong refusal:
                return StatusCode(
                    Problems.CookbookDescriptionTooLong.Status,
                    Problems.CookbookDescriptionTooLong.CreateProblemDetails(
                        $"A cookbook's description is at most {refusal.Limit} characters."
                    )
                );
            case CookbookOrderMismatch:
                return StatusCode(
                    Problems.CookbookOrderMismatch.Status,
                    Problems.CookbookOrderMismatch.CreateProblemDetails(
                        "The order must hold exactly the recipes and sections the cookbook has now, each once."
                    )
                );
            case CookbookFull refusal:
                return StatusCode(
                    Problems.CookbookFull.Status,
                    Problems.CookbookFull.CreateProblemDetails(
                        $"A cookbook holds at most {refusal.Limit} recipes."
                    )
                );
            case NoSuchCookbook:
                return StatusCode(
                    Problems.NoSuchCookbook.Status,
                    Problems.NoSuchCookbook.CreateProblemDetails(
                        "There is no cookbook with that id in this household."
                    )
                );
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.CreateProblemDetails(
                        "There is no recipe with that id in this household."
                    )
                );
            default:
                return ModelRefusals.ToProblem(result.Errors[0]) is { Status: { } status } model
                    ? StatusCode(status, model)
                    : StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
