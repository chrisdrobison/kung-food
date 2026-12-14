using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Recipes;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's recipes.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/recipes")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class RecipesController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the household's recipes, or searches them.</summary>
    /// <remarks>
    /// With a non-blank `q` (trimmed, at most 200 characters) only the recipes that match it are listed, best first and at most 50.
    /// A recipe matches when its title, ingredient lines, notes or steps hold the words of `q` in any form ("tomatoes" finds "tomato"),
    /// or when its title or ingredient lines hold a word that nearly spells one, ignoring accents and case. A result whose match is not in
    /// the title says where in `match`. Quotes and a leading minus in `q` work as in a web search; nothing typed is a syntax error.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="q">What to search for. Absent or blank lists every recipe.</param>
    /// <param name="tag">A tag the recipes must have; repeat it for several, at most 10. A recipe is listed only when it has all of them. Tags are compared ignoring case and accents. With `q`, the search runs within the recipes that have the tags.</param>
    /// <param name="cookbook">A cookbook's id; only the recipes in it are listed, together with `q` and `tag`.</param>
    /// <response code="200">The recipes by title, or the matches best first.</response>
    /// <response code="400">The search is longer than 200 characters once trimmed, or more than 10 tags were given.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it, or `cookbook` is not a cookbook of the household.</response>
    [HttpGet(Name = "ListRecipes")]
    [ProducesResponseType<IReadOnlyList<RecipeListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeListItem>>> List(
        Guid householdId,
        [FromQuery] string? q,
        [FromQuery] string[]? tag,
        [FromQuery] Guid? cookbook,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(HttpContext.Caller(), q, tag, cookbook),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<RecipeListItem>)[.. listed.Value.Select(r => r.ToListItem())])
            : Refused(listed);
    }

    /// <summary>Lists the tags in use on the household's recipes.</summary>
    /// <remarks>
    /// Each tag is one entry however its recipes spell it (case and accents ignored), with the spelling of the most recently created recipe that has it,
    /// and how many recipes have it. Most used first, then by label.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The tags, most used first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("tags", Name = "ListRecipeTags")]
    [ProducesResponseType<IReadOnlyList<RecipeTagItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeTagItem>>> ListTags(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var tags = await bus.InvokeAsync<IReadOnlyList<RecipeTagCount>>(
            new ListRecipeTags(HttpContext.Caller()),
            cancellationToken
        );
        return Ok(
            (IReadOnlyList<RecipeTagItem>)[.. tags.Select(t => new RecipeTagItem(t.Label, t.Count))]
        );
    }

    /// <summary>Renames a tag on every recipe of the household that has it, or merges it into another tag.</summary>
    /// <remarks>
    /// Each recipe that has the tag gets the new name in the same place and is saved as a new version, so its history shows the old tag removed and the new one added.
    /// When another tag already has the new name, ignoring case and accents, the two become one: each recipe has the surviving tag once, with its existing spelling.
    /// Other households' tags are not touched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The tag to rename and its new name.</param>
    /// <response code="200">The tag as it is now, with how many recipes have it.</response>
    /// <response code="400">The new name is blank, over 40 characters, or has a comma or a control character.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no recipe of it has the tag.</response>
    /// <response code="409">A recipe was changed by someone else while the tag was being renamed. Ask again to finish.</response>
    [HttpPost("tags/rename", Name = "RenameRecipeTag")]
    [ProducesResponseType<RecipeTagItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeTagItem>> RenameTag(
        Guid householdId,
        TagRename request,
        CancellationToken cancellationToken
    )
    {
        var renamed = await bus.InvokeAsync<Result<RecipeTagCount>>(
            new RenameTag(HttpContext.Caller(), request.From ?? "", request.To ?? ""),
            cancellationToken
        );
        return renamed.IsSuccess
            ? Ok(new RecipeTagItem(renamed.Value.Label, renamed.Value.Count))
            : Refused(renamed);
    }

    /// <summary>Reads one recipe with its groups, lines and steps.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The recipe, its groups, lines and steps in order.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("{recipeId:guid}", Name = "GetRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Get(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Recipe>>(
            new GetRecipe(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : Refused(read);
    }

    /// <summary>Creates a recipe from parts the caller has already structured.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <remarks>
    /// With an `importId` the recipe is saved from that import: it is made from the parts sent, which the member has reviewed, and carries the import's provenance.
    /// Provenance is never taken from the request. The import records that it was saved and as which recipe.
    /// When the import's draft has anything a model filled in (`needsAiReview`), the member must confirm it: send `aiReviewed: true`.
    /// If the import holds a kept copy of its page's photo, the recipe's photo is that copy (processing, then ready) unless `keepPhoto` is false. A photo still being fetched when the recipe is saved is dropped.
    /// </remarks>
    /// <param name="request">The title, ingredient groups and step groups. A step may link ingredient lines by span, naming each line by the `ref` of a line in this request. Optionally the import to save from.</param>
    /// <response code="201">The new recipe.</response>
    /// <response code="400">A part is missing or not valid; the problem's field names it. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household or the signed-in account is not a member of it, or the household has no import with the given id.</response>
    /// <response code="409">The import has no draft, a recipe was already saved from it, or its draft has parts a model filled in and `aiReviewed` is not true (`import-needs-ai-review`). Nothing was saved.</response>
    [HttpPost(Name = "CreateRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Create(
        Guid householdId,
        NewRecipe request,
        CancellationToken cancellationToken
    )
    {
        var created = await bus.InvokeAsync<Result<Recipe>>(
            request.ToCommand(HttpContext.Caller()),
            cancellationToken
        );
        return created.IsSuccess
            ? CreatedAtRoute(
                "GetRecipe",
                new { householdId, recipeId = created.Value.Id },
                created.Value.ToDetail()
            )
            : Refused(created);
    }

    /// <summary>Replaces a recipe's title, ingredient groups, lines and steps, in the order given.</summary>
    /// <remarks>
    /// A group, line or step that carries the id of one in this recipe keeps that id and may move to another group or place.
    /// One without an id is new. One the request leaves out is removed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The version the edit started from, the title, ingredient groups and step groups.</param>
    /// <response code="200">The updated recipe, with the next version.</response>
    /// <response code="400">A part is missing or not valid, or an id is not one of this recipe's or is used twice; the problem's field names it.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    /// <response code="409">The recipe changed since the version the edit started from. Read it again and redo the edit.</response>
    [HttpPut("{recipeId:guid}", Name = "UpdateRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Update(
        Guid householdId,
        Guid recipeId,
        UpdatedRecipe request,
        CancellationToken cancellationToken
    )
    {
        var updated = await bus.InvokeAsync<Result<Recipe>>(
            request.ToCommand(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return updated.IsSuccess ? Ok(updated.Value.ToDetail()) : Refused(updated);
    }

    /// <summary>Lists the saves of a recipe, newest first.</summary>
    /// <remarks>Every save is a version. A recipe saved before history was kept has an empty list.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The saves with who made each and when, newest first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("{recipeId:guid}/versions", Name = "ListRecipeVersions")]
    [ProducesResponseType<IReadOnlyList<RecipeVersionSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeVersionSummary>>> ListVersions(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<RecipeVersionSummary>)[.. listed.Value.Select(v => v.ToSummary())])
            : Refused(listed);
    }

    /// <summary>Tells what changed in a recipe from one saved version to another, in recipe terms.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="version">The version to compare to.</param>
    /// <param name="since">The version to compare from.</param>
    /// <response code="200">The changes from <c>since</c> to <c>version</c>; empty when they match.</response>
    /// <response code="400">The <c>since</c> version is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or the recipe has no saved version with one of those numbers.</response>
    [HttpGet("{recipeId:guid}/versions/{version:int}/changes", Name = "ListRecipeVersionChanges")]
    [ProducesResponseType<IReadOnlyList<RecipeChangeDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeChangeDetail>>> ListVersionChanges(
        Guid householdId,
        Guid recipeId,
        int version,
        [FromQuery] [BindRequired] int since,
        CancellationToken cancellationToken
    )
    {
        var compared = await bus.InvokeAsync<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(HttpContext.Caller(), recipeId, since, version),
            cancellationToken
        );
        return compared.IsSuccess
            ? Ok((IReadOnlyList<RecipeChangeDetail>)[.. compared.Value.Select(c => c.ToDetail())])
            : Refused(compared);
    }

    /// <summary>Makes a recipe match one of its saved versions and saves that as a new version.</summary>
    /// <remarks>The restored parts keep the ids they had in that version.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="version">The saved version to restore.</param>
    /// <param name="request">The version the caller last saw.</param>
    /// <response code="200">The restored recipe, with the next version.</response>
    /// <response code="400">The version the caller last saw is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or the recipe has no saved version with that number.</response>
    /// <response code="409">The recipe changed since the version the caller last saw. Read it again and decide again.</response>
    [HttpPost("{recipeId:guid}/versions/{version:int}/restore", Name = "RestoreRecipeVersion")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> RestoreVersion(
        Guid householdId,
        Guid recipeId,
        int version,
        RestoreRecipe request,
        CancellationToken cancellationToken
    )
    {
        var restored = await bus.InvokeAsync<Result<Recipe>>(
            new RestoreRecipeVersion(HttpContext.Caller(), recipeId, version, request.Version),
            cancellationToken
        );
        return restored.IsSuccess ? Ok(restored.Value.ToDetail()) : Refused(restored);
    }

    /// <summary>Deletes a recipe with its history.</summary>
    /// <remarks>
    /// The recipe's groups, lines, steps, links and saved versions go with it. A recipe saved from an import also takes the page that import kept;
    /// the import stays as a record in the state recipe deleted, with who deleted the recipe and when. Nothing asks for confirmation here: the caller does.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The recipe is deleted.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it, including one that was already deleted.</response>
    [HttpDelete("{recipeId:guid}", Name = "DeleteRecipe")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var deleted = await bus.InvokeAsync<Result>(
            new DeleteRecipe(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return deleted.IsSuccess ? NoContent() : Refused(deleted);
    }

    private static string TagProblemReason(TagProblem problem) =>
        problem switch
        {
            TagProblem.TooLong => "too-long",
            TagProblem.TooMany => "too-many",
            TagProblem.HasComma => "has-comma",
            TagProblem.HasControlCharacter => "has-control-character",
            TagProblem.Blank => "blank",
            _ => "duplicate",
        };

    private static string TagProblemWords(TagProblem problem) =>
        problem switch
        {
            TagProblem.TooLong => $"it is over {RecipeTags.LabelMaxLength} characters",
            TagProblem.TooMany => $"a recipe has at most {RecipeTags.Max} tags",
            TagProblem.HasComma => "it has a comma",
            TagProblem.HasControlCharacter => "it has a control character",
            TagProblem.Blank => "it is blank",
            _ => "another tag is the same ignoring case and accents",
        };

    private ActionResult Refused(ResultBase result)
    {
        switch (result.Errors[0])
        {
            case RecipeInvalid refusal:
                var problem = Problems.RecipeInvalid.Refusing(
                    $"The recipe's {refusal.Field} {refusal.Reason}."
                );
                problem.Extensions["field"] = refusal.Field;
                return StatusCode(Problems.RecipeInvalid.Status, problem);
            case RecipeTagInvalid refusal:
                var tagProblem = Problems.RecipeTagInvalid.Refusing(
                    $"The recipe's {refusal.Field} is not a valid tag: {TagProblemWords(refusal.Problem)}."
                );
                tagProblem.Extensions["field"] = refusal.Field;
                tagProblem.Extensions["reason"] = TagProblemReason(refusal.Problem);
                return StatusCode(Problems.RecipeTagInvalid.Status, tagProblem);
            case TagNameInvalid refusal:
                var nameProblem = Problems.TagNameInvalid.Refusing(
                    $"The new tag name is not valid: {TagProblemWords(refusal.Problem)}."
                );
                nameProblem.Extensions["reason"] = TagProblemReason(refusal.Problem);
                return StatusCode(Problems.TagNameInvalid.Status, nameProblem);
            case NoSuchTag:
                return StatusCode(
                    Problems.NoSuchTag.Status,
                    Problems.NoSuchTag.Refusing("No recipe in this household has that tag.")
                );
            case TooManyTagFilters:
                return StatusCode(
                    Problems.RecipeTagFilterTooMany.Status,
                    Problems.RecipeTagFilterTooMany.Refusing(
                        $"A list can be filtered by at most {RecipeTags.FilterMax} tags."
                    )
                );
            case NoSuchCookbook:
                return StatusCode(
                    Problems.NoSuchCookbook.Status,
                    Problems.NoSuchCookbook.Refusing(
                        "There is no cookbook with that id in this household."
                    )
                );
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.Refusing(
                        "There is no recipe with that id in this household."
                    )
                );
            case NoSuchImport:
                return StatusCode(
                    Problems.NoSuchImport.Status,
                    Problems.NoSuchImport.Refusing(
                        "There is no import with that id in this household."
                    )
                );
            case ImportHasNoDraft:
                return StatusCode(
                    Problems.ImportHasNoDraft.Status,
                    Problems.ImportHasNoDraft.Refusing(
                        "The import has no draft to save a recipe from."
                    )
                );
            case ImportAlreadySaved:
                return StatusCode(
                    Problems.ImportAlreadySaved.Status,
                    Problems.ImportAlreadySaved.Refusing(
                        "A recipe was already saved from that import."
                    )
                );
            case ImportNeedsAiReview:
                return StatusCode(
                    Problems.ImportNeedsAiReview.Status,
                    Problems.ImportNeedsAiReview.Refusing(
                        "Parts of that import's draft were filled in by a model. Check them and send aiReviewed: true to save."
                    )
                );
            case NoSuchRecipeVersion:
                return StatusCode(
                    Problems.NoSuchRecipeVersion.Status,
                    Problems.NoSuchRecipeVersion.Refusing(
                        "The recipe has no saved version with that number."
                    )
                );
            case SearchTooLong:
                return StatusCode(
                    Problems.RecipeSearchTooLong.Status,
                    Problems.RecipeSearchTooLong.Refusing(
                        $"A search can be at most {RecipeRules.SearchMaxLength} characters."
                    )
                );
            case RecipeChanged:
                return StatusCode(
                    Problems.RecipeChanged.Status,
                    Problems.RecipeChanged.Refusing(
                        "The recipe was changed after the version this edit started from."
                    )
                );
            default:
                return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
