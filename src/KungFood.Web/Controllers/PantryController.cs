using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Pantry;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using KungFood.Web.Pantry;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The household's pantry: locations it names itself and the foods in them as have, low or out.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/pantry")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class PantryController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the pantry.</summary>
    /// <remarks>The pantry is made on first use, so a household that never used it reads one with no locations.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The locations in the household's order, each with its stock by food name.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Name = "GetPantry")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new GetPantry(HttpContext.GetCaller()),
                cancellationToken
            )
        );

    /// <summary>Reads what the pantry says of each recipe.</summary>
    /// <remarks>
    /// Each ingredient line is on hand (its catalogue food is have or low in some location), to buy (not on hand and not a staple, or a staple the pantry lists as out everywhere), a staple (a spice, oil or fat, or baking staple the pantry does not list) or unrecognised (the catalogue does not know its food). A recipe's missing foods are the distinct foods of its to-buy lines. Amounts are not compared. A recipe's `useSoon` lists the foods of its own lines that are have or low and whose soonest use-by date from `today` on is today or one of the next 6 days. Nothing is made or changed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="today">The caller's own date, `yyyy-MM-dd`.</param>
    /// <response code="200">Whether the pantry has any food on hand and, when it has, each recipe with ingredient lines and what it needs. No recipes when nothing is on hand.</response>
    /// <response code="400">The date `today` is missing or is not a date.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet("recipes", Name = "GetRecipePantryFits")]
    [ProducesResponseType<RecipePantryFitsDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipePantryFitsDetail>> GetRecipeFits(
        Guid householdId,
        [FromQuery] [BindRequired] DateOnly today,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<PantryRecipeFits>>(
            new ListRecipePantryFits(HttpContext.GetCaller(), today),
            cancellationToken
        );
        return result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);
    }

    /// <summary>Reads what the pantry says of one recipe, line by line.</summary>
    /// <remarks>The same rule as `GET .../pantry/recipes`. When nothing is on hand, `stocked` is false and the rest is empty. Lines with no text are left out.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="today">The caller's own date, `yyyy-MM-dd`.</param>
    /// <response code="200">Whether the pantry has any food on hand, the missing foods, the count of unrecognised lines, the foods due soon and the fit of each line.</response>
    /// <response code="400">The date `today` is missing or is not a date.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it (`no-such-recipe`).</response>
    [HttpGet("recipes/{recipeId:guid}", Name = "GetRecipePantryFit")]
    [ProducesResponseType<RecipePantryFitDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipePantryFitDetail>> GetRecipeFit(
        Guid householdId,
        Guid recipeId,
        [FromQuery] [BindRequired] DateOnly today,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<RecipePantryFit>>(
            new GetRecipePantryFit(HttpContext.GetCaller(), recipeId, today),
            cancellationToken
        );
        return result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);
    }

    /// <summary>Reads the recipes that use one item of the pantry.</summary>
    /// <remarks>
    /// A recipe uses a food when the food catalogue reads one of its ingredient lines as that food, and an own item when a line the catalogue does not know has the item's words. The item may be have, low or out. Fewest to buy first (missing and unrecognised lines), then fewest substitutes, then by title; what a recipe needs is judged as `GET .../pantry/recipes` judges it. Linked recipes are not looked into. Nothing is made or changed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The id of the item in the pantry.</param>
    /// <response code="200">At most 20 recipes, each with its photo, time and what it needs.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such item in its pantry (`no-such-pantry-stock`).</response>
    [HttpGet("stock/{stockId:guid}/recipes", Name = "GetPantryStockRecipes")]
    [ProducesResponseType<PantryStockRecipesDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryStockRecipesDetail>> GetStockRecipes(
        Guid householdId,
        Guid stockId,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<IReadOnlyList<PantryStockRecipe>>>(
            new ListRecipesUsingPantryStock(HttpContext.GetCaller(), stockId),
            cancellationToken
        );
        return result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);
    }

    /// <summary>Asks a model what on hand could stand in for the foods a recipe has to buy.</summary>
    /// <remarks>
    /// It costs money and changes nothing but the household's recorded model usage, and keeps nothing. The model is asked once, only for the lines whose fit is to buy (not a line with a substitute, a staple, on hand or unrecognised), and is given only foods that are have or low and that every eater eats; it names no id and no amount. Each food it names is matched to one catalogue food by code and must be one of those given, 1 to 3 of them. A suggestion that fails is left out whole; a sentence that is empty, over 90 characters, holds a digit or does not end in a full stop is left out and the foods are kept. When no line is to buy or no food is left to suggest, the model is not asked and the answer is empty. The recipe's fit does not change.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The suggestions that passed, one for each line that has one.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it (`no-such-recipe`).</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("recipes/{recipeId:guid}/suggestions", Name = "SuggestRecipeSubstitutes")]
    [ProducesResponseType<SubstituteSuggestionsDetail>(StatusCodes.Status200OK)]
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
    public async Task<ActionResult<SubstituteSuggestionsDetail>> SuggestSubstitutes(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var suggested = await bus.InvokeAsync<Result<IReadOnlyList<SubstituteSuggestion>>>(
            new SuggestRecipeSubstitutes(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return suggested.IsSuccess
            ? Ok(suggested.Value.ToDetail())
            : ToRefusal(suggested.Errors[0]);
    }

    /// <summary>Reads what the pantry might hold after a recipe is cooked, for the member to confirm.</summary>
    /// <remarks>
    /// One row for each catalogue food of the recipe's lines that is have or low somewhere, once, with the one stock it would be taken from: the earliest use-by date, then the first location in the household's order. A stock with an exact amount is proposed with what is left after the recipe's lines at the scale are taken off (zero is out, with no amount); a fraction with a denominator above 1000 is rounded to the nearest thousandth. When that cannot be worked out the stock is proposed unchanged. A stock with no amount of a vegetable, fruit, meat, poultry or seafood goes one step down; any other food stays. Rows with a proposed change come first. Nothing is changed: put the answer in with `PUT .../pantry/stock`.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="scaleNumerator">The scale cooked at, numerator. Omit both parts for 1.</param>
    /// <param name="scaleDenominator">The scale cooked at, denominator. Omit both parts for 1.</param>
    /// <response code="200">The rows, empty when nothing the recipe uses is on hand.</response>
    /// <response code="400">The scale is not above 0, or only one part is given, or a part is above 1,000,000 (`cook-log-scale-invalid`).</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it (`no-such-recipe`).</response>
    [HttpGet("recipes/{recipeId:guid}/use", Name = "GetRecipePantryUse")]
    [ProducesResponseType<RecipePantryUseDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipePantryUseDetail>> GetRecipeUse(
        Guid householdId,
        Guid recipeId,
        [FromQuery] long? scaleNumerator,
        [FromQuery] long? scaleDenominator,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<PantryUseProposal>>(
            new GetRecipePantryUse(
                HttpContext.GetCaller(),
                recipeId,
                scaleNumerator,
                scaleDenominator
            ),
            cancellationToken
        );
        return result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);
    }

    /// <summary>Adds a location, last in the household's order.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The name.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The name is missing or too long (`pantry-name-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="409">Another location has that name, ignoring case (`pantry-name-taken`).</response>
    [HttpPost("locations", Name = "AddPantryLocation")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> AddLocation(
        Guid householdId,
        NewPantryLocation request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new AddPantryLocation(HttpContext.GetCaller(), request.Name),
                cancellationToken
            )
        );

    /// <summary>Puts the locations in an order.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">Every location's id once, in the order to show them.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The ids are not each of the household's locations once (`pantry-order-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpPut("locations/order", Name = "ReorderPantryLocations")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> ReorderLocations(
        Guid householdId,
        PantryLocationOrder request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new ReorderPantryLocations(HttpContext.GetCaller(), request.LocationIds ?? []),
                cancellationToken
            )
        );

    /// <summary>Renames a location.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="locationId">The location's id.</param>
    /// <param name="request">The new name.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The name is missing or too long (`pantry-name-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such location in its pantry.</response>
    /// <response code="409">Another location has that name, ignoring case (`pantry-name-taken`).</response>
    [HttpPut("locations/{locationId:guid}", Name = "RenamePantryLocation")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> RenameLocation(
        Guid householdId,
        Guid locationId,
        PantryLocationRename request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new RenamePantryLocation(HttpContext.GetCaller(), locationId, request.Name),
                cancellationToken
            )
        );

    /// <summary>Removes a location and the stock in it.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="locationId">The location's id.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such location in its pantry.</response>
    [HttpDelete("locations/{locationId:guid}", Name = "RemovePantryLocation")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> RemoveLocation(
        Guid householdId,
        Guid locationId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new RemovePantryLocation(HttpContext.GetCaller(), locationId),
                cancellationToken
            )
        );

    /// <summary>Puts a catalogue food in a location.</summary>
    /// <remarks>A food is in a location once, and can be in several locations. The amount is optional and kept exactly.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="locationId">The location's id.</param>
    /// <param name="request">The food, its state and an optional amount.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The food is not in the catalogue (`pantry-food-unknown`), the food and name are not one valid thing (`pantry-item-name-invalid`), or the amount is not valid (`pantry-amount-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such location in its pantry.</response>
    /// <response code="409">The location already holds that food (`pantry-food-already-stocked`).</response>
    [HttpPost("locations/{locationId:guid}/stock", Name = "StockPantryFood")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> StockFood(
        Guid householdId,
        Guid locationId,
        NewPantryStock request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                request.ToCommand(HttpContext.GetCaller(), locationId),
                cancellationToken
            )
        );

    /// <summary>Puts catalogue foods and own items in locations as have, in one change.</summary>
    /// <remarks>Each food is added to its location when absent, or turned to have when low or out; an exact amount already on a stock is left as it is. An entry's `barcode`, when given, is remembered for the household as that entry's food in the same change, replacing the food an earlier one remembered. All or nothing: one refused entry changes none. A request that changes nothing answers the pantry as it is, with no new version.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">1 to 100 entries, each a food and a location, and optionally the barcode scanned; a food at most once per location.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">There are no entries, more than 100, or a food twice for one location (`pantry-entries-invalid`); a food is not in the catalogue (`pantry-food-unknown`); an entry's food and name are not one valid thing (`pantry-item-name-invalid`); a barcode is not valid (`pantry-barcode-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or an entry names no such location in its pantry.</response>
    [HttpPost("stock", Name = "StockPantryFoods")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> StockFoods(
        Guid householdId,
        PantryPlacements request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                request.ToCommand(HttpContext.GetCaller()),
                cancellationToken
            )
        );

    /// <summary>Sets the state, amount and use-by day of several stocks, in one change.</summary>
    /// <remarks>Each entry replaces the state, amount and use-by day of its stock. All or nothing: one refused entry changes none. One version step and one notice; a request that changes nothing answers the pantry as it is, with no new version. Undo is the same call with the earlier values.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">1 to 100 entries, each stock at most once.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">There are no entries, more than 100, or a stock twice (`pantry-entries-invalid`); an amount is not an exact fraction above 0 with a unit we know or none (`pantry-amount-invalid`); a use-by day is out of range or on a stock set to out (`pantry-use-by-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or an entry names no such stock in its pantry (`no-such-pantry-stock`).</response>
    [HttpPut("stock", Name = "SetPantryStocks")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> SetStocks(
        Guid householdId,
        PantryStockUpdates request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                request.ToCommand(HttpContext.GetCaller()),
                cancellationToken
            )
        );

    /// <summary>Reads photos of a shelf and proposes the catalogue foods in them, for the member to confirm.</summary>
    /// <remarks>
    /// Send 1 to 3 `multipart/form-data` parts named `files`: JPEG, PNG or HEIC photos up to 20 MB each, judged from their bytes. An AI model names the foods it can clearly see; each name is matched to one catalogue food by code, and the model names no id and no amount.
    /// The answer lists each catalogue food once, with the first location in the household's order that already stocks it, and the names that matched no food, as plain text. It changes nothing and keeps nothing, not even the photos: put foods in with `POST .../pantry/stock`.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="files">The photos.</param>
    /// <response code="200">The foods proposed and the names not matched.</response>
    /// <response code="400">There are no photos or more than 3, or one is empty, not a JPEG, PNG or HEIC photo, or cannot be read (`pantry-photos-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="413">A photo is larger than 20 MB, or the body is larger than three of them (`pantry-photo-too-large`).</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("photos", Name = "ProposePantryFoodsFromPhotos")]
    [Consumes("multipart/form-data")]
    [PantryPhotoSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = PantryPhotoSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<PantryPhotoProposalDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<PantryPhotoProposalDetail>> ProposeFromPhotos(
        Guid householdId,
        IFormFileCollection? files,
        CancellationToken cancellationToken
    )
    {
        List<byte[]> photos = [];
        foreach (var file in files ?? (IEnumerable<IFormFile>)[])
        {
            await using var stream = file.OpenReadStream();
            var content = new byte[file.Length];
            await stream.ReadExactlyAsync(content, cancellationToken);
            photos.Add(content);
        }

        var proposed = await bus.InvokeAsync<Result<PantryPhotoProposal>>(
            new ProposePantryFoodsFromPhotos(HttpContext.GetCaller(), photos),
            cancellationToken
        );
        return proposed.IsSuccess ? Ok(proposed.Value.ToDetail()) : ToRefusal(proposed.Errors[0]);
    }

    /// <summary>Reads photos of a shop receipt and proposes the catalogue foods on it, for the member to confirm.</summary>
    /// <remarks>
    /// Send 1 to 3 `multipart/form-data` parts named `files`: JPEG, PNG or HEIC photos up to 20 MB each, judged from their bytes. An AI model reads the receipt's food lines and names each food, expanding the shop's abbreviations; each name is matched to one catalogue food by code, and the model names no id and no amount.
    /// The answer lists each catalogue food once, with the first location in the household's order that already stocks it, and the names that matched no food, as plain text. It changes nothing and keeps nothing, not even the photos: put foods in with `POST .../pantry/stock`.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="files">The photos of the receipt, a long one in parts.</param>
    /// <response code="200">The foods proposed and the names not matched.</response>
    /// <response code="400">There are no photos or more than 3, or one is empty, not a JPEG, PNG or HEIC photo, or cannot be read (`pantry-photos-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="413">A photo is larger than 20 MB, or the body is larger than three of them (`pantry-photo-too-large`).</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("receipts", Name = "ProposePantryFoodsFromReceipt")]
    [Consumes("multipart/form-data")]
    [PantryPhotoSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = PantryPhotoSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<PantryPhotoProposalDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<PantryPhotoProposalDetail>> ProposeFromReceipt(
        Guid householdId,
        IFormFileCollection? files,
        CancellationToken cancellationToken
    )
    {
        List<byte[]> photos = [];
        foreach (var file in files ?? (IEnumerable<IFormFile>)[])
        {
            await using var stream = file.OpenReadStream();
            var content = new byte[file.Length];
            await stream.ReadExactlyAsync(content, cancellationToken);
            photos.Add(content);
        }

        var proposed = await bus.InvokeAsync<Result<PantryPhotoProposal>>(
            new ProposePantryFoodsFromReceipt(HttpContext.GetCaller(), photos),
            cancellationToken
        );
        return proposed.IsSuccess ? Ok(proposed.Value.ToDetail()) : ToRefusal(proposed.Errors[0]);
    }

    /// <summary>Looks up a scanned barcode and proposes the catalogue food it is, for the member to confirm.</summary>
    /// <remarks>
    /// The code is the digits as read from the product: 8 (EAN-8), 12 (UPC-A) or 13 (EAN-13), with the GS1 check digit holding; a UPC-A is answered as 13 digits with a leading 0. The food the household confirmed for the barcode before is proposed first (`household`), and nobody outside is asked; otherwise Open Food Facts is asked (`openFoodFacts`, with the product's name), unless the instance has switched it off. Nothing is stored: put the food in with `POST .../pantry/stock`, giving the barcode on the entry so the household remembers it.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="code">The barcode's digits.</param>
    /// <response code="200">Where the answer came from, the food proposed or none, and the product's name when Open Food Facts gave one.</response>
    /// <response code="400">The code is not a barcode (`pantry-barcode-invalid`).</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="503">Open Food Facts could not be reached and the household had not confirmed the barcode (`barcode-lookup-unavailable`).</response>
    [HttpGet("barcodes/{code}", Name = "LookUpPantryBarcode")]
    [ProducesResponseType<PantryBarcodeLookupDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<PantryBarcodeLookupDetail>> LookUpBarcode(
        Guid householdId,
        string code,
        CancellationToken cancellationToken
    )
    {
        var found = await bus.InvokeAsync<Result<PantryBarcodeLookup>>(
            new LookUpPantryBarcode(HttpContext.GetCaller(), code),
            cancellationToken
        );
        return found.IsSuccess ? Ok(found.Value.ToDetail()) : ToRefusal(found.Errors[0]);
    }

    /// <summary>Sets a stock to have, low or out.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The stock's id.</param>
    /// <param name="request">The state.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such stock in its pantry.</response>
    [HttpPut("stock/{stockId:guid}/state", Name = "SetPantryStockState")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> SetStockState(
        Guid householdId,
        Guid stockId,
        PantryStockStateChange request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new SetPantryStockState(HttpContext.GetCaller(), stockId, request.State.ToDomain()),
                cancellationToken
            )
        );

    /// <summary>Sets or clears the exact amount of a stock.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The stock's id.</param>
    /// <param name="request">The amount, or none to clear it.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The amount is not valid (`pantry-amount-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such stock in its pantry.</response>
    [HttpPut("stock/{stockId:guid}/amount", Name = "SetPantryStockAmount")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> SetStockAmount(
        Guid householdId,
        Guid stockId,
        PantryStockAmountChange request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                request.ToCommand(HttpContext.GetCaller(), stockId),
                cancellationToken
            )
        );

    /// <summary>Sets or clears the use-by date of a stock.</summary>
    /// <remarks>A stock that is out has no date: marking it out clears it. A past date is allowed; the year is from 2000 to 2100. Setting the date it has changes nothing.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The stock's id.</param>
    /// <param name="request">The day, or null to clear it.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The date is out of range or the stock is out (`pantry-use-by-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such stock in its pantry.</response>
    [HttpPut("stock/{stockId:guid}/use-by", Name = "SetPantryStockUseBy")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> SetStockUseBy(
        Guid householdId,
        Guid stockId,
        PantryStockUseByChange request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new SetPantryStockUseBy(HttpContext.GetCaller(), stockId, request.UseBy),
                cancellationToken
            )
        );

    /// <summary>Moves a stock to another location, keeping its state, amount and use-by date.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The stock's id.</param>
    /// <param name="request">The location to move it to.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such stock in its pantry, or no such location (`no-such-pantry-location`).</response>
    /// <response code="409">The location already holds that food (`pantry-food-already-stocked`).</response>
    [HttpPut("stock/{stockId:guid}/location", Name = "MovePantryStock")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> MoveStock(
        Guid householdId,
        Guid stockId,
        PantryStockMove request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new MovePantryStock(HttpContext.GetCaller(), stockId, request.LocationId),
                cancellationToken
            )
        );

    /// <summary>Turns an own item into a catalogue food.</summary>
    /// <remarks>The stock keeps its id, state, amount and use-by day.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The id of an own item's stock.</param>
    /// <param name="request">The catalogue food.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The food is missing or not in the catalogue (`pantry-food-unknown`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no own item with that id in its pantry (`no-such-pantry-stock`).</response>
    /// <response code="409">The location already holds that food (`pantry-food-already-stocked`).</response>
    [HttpPut("stock/{stockId:guid}/food", Name = "LinkPantryStock")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> LinkStock(
        Guid householdId,
        Guid stockId,
        PantryStockFoodLink request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new LinkPantryStock(HttpContext.GetCaller(), stockId, request.FoodId),
                cancellationToken
            )
        );

    /// <summary>Removes a stock.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="stockId">The stock's id.</param>
    /// <response code="200">The pantry as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such stock in its pantry.</response>
    [HttpDelete("stock/{stockId:guid}", Name = "RemovePantryStock")]
    [ProducesResponseType<PantryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PantryDetail>> RemoveStock(
        Guid householdId,
        Guid stockId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<PantryView>>(
                new RemovePantryStock(HttpContext.GetCaller(), stockId),
                cancellationToken
            )
        );

    private ActionResult<PantryDetail> ToResponse(Result<PantryView> result) =>
        result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);

    private ActionResult ToRefusal(IError error)
    {
        switch (error)
        {
            case PantryPhotosInvalid:
                return StatusCode(
                    Problems.PantryPhotosInvalid.Status,
                    Problems.PantryPhotosInvalid.CreateProblemDetails(
                        "Choose 1 to 3 photos, each a JPEG, PNG or HEIC picture."
                    )
                );
            case PantryBarcodeInvalid:
                return StatusCode(
                    Problems.PantryBarcodeInvalid.Status,
                    Problems.PantryBarcodeInvalid.CreateProblemDetails(
                        "That is not a valid barcode number."
                    )
                );
            case BarcodeLookupUnavailable:
                return StatusCode(
                    Problems.BarcodeLookupUnavailable.Status,
                    Problems.BarcodeLookupUnavailable.CreateProblemDetails(
                        "Open Food Facts could not be reached. Choose the food yourself."
                    )
                );
            case PantryPhotoTooLarge:
                return StatusCode(
                    Problems.PantryPhotoTooLarge.Status,
                    Problems.PantryPhotoTooLarge.CreateProblemDetails(
                        PantryPhotoSizeLimitAttribute.TooLargeDetail
                    )
                );
            case CookLogScaleInvalid refusal:
                return StatusCode(
                    Problems.CookLogScaleInvalid.Status,
                    Problems.CookLogScaleInvalid.CreateProblemDetails(
                        $"The scale must be above 0, with a numerator and a denominator of at most {refusal.Limit}."
                    )
                );
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.CreateProblemDetails(
                        "There is no recipe with that id in this household."
                    )
                );
            case PantryNameInvalid refusal:
                var name = Problems.PantryNameInvalid.CreateProblemDetails(
                    refusal.Problem == PantryProblem.NameMissing
                        ? "Say what to call the location."
                        : $"A location's name is at most {PantryRules.NameMaxLength} characters."
                );
                name.Extensions["reason"] =
                    refusal.Problem == PantryProblem.NameMissing ? "missing" : "too-long";
                return StatusCode(Problems.PantryNameInvalid.Status, name);
            case PantryNameTaken:
                return StatusCode(
                    Problems.PantryNameTaken.Status,
                    Problems.PantryNameTaken.CreateProblemDetails(
                        "Another location of this household's pantry has that name."
                    )
                );
            case NoSuchPantryLocation:
                return StatusCode(
                    Problems.NoSuchPantryLocation.Status,
                    Problems.NoSuchPantryLocation.CreateProblemDetails(
                        "There is no location with that id in this household's pantry."
                    )
                );
            case NoSuchPantryStock:
                return StatusCode(
                    Problems.NoSuchPantryStock.Status,
                    Problems.NoSuchPantryStock.CreateProblemDetails(
                        "There is no stock with that id in this household's pantry."
                    )
                );
            case PantryFoodUnknown:
                return StatusCode(
                    Problems.PantryFoodUnknown.Status,
                    Problems.PantryFoodUnknown.CreateProblemDetails(
                        "Name a food of the catalogue by its id."
                    )
                );
            case PantryItemNameInvalid:
                return StatusCode(
                    Problems.PantryItemNameInvalid.Status,
                    Problems.PantryItemNameInvalid.CreateProblemDetails(
                        "Give a food, or a name of 1 to 100 characters with a letter or digit."
                    )
                );
            case PantryFoodAlreadyStocked:
                return StatusCode(
                    Problems.PantryFoodAlreadyStocked.Status,
                    Problems.PantryFoodAlreadyStocked.CreateProblemDetails(
                        "That food is already in the location."
                    )
                );
            case PantryAmountInvalid:
                return StatusCode(
                    Problems.PantryAmountInvalid.Status,
                    Problems.PantryAmountInvalid.CreateProblemDetails(
                        "The amount must be an exact fraction above 0, with a unit we know or none."
                    )
                );
            case PantryUseByInvalid:
                return StatusCode(
                    Problems.PantryUseByInvalid.Status,
                    Problems.PantryUseByInvalid.CreateProblemDetails(
                        "Give a day from 2000 to 2100 for a stock that is have or low, or none to clear it."
                    )
                );
            case PantryEntriesInvalid:
                return StatusCode(
                    Problems.PantryEntriesInvalid.Status,
                    Problems.PantryEntriesInvalid.CreateProblemDetails(
                        "Give 1 to 100 entries, each food at most once per location."
                    )
                );
            case PantryOrderInvalid:
                return StatusCode(
                    Problems.PantryOrderInvalid.Status,
                    Problems.PantryOrderInvalid.CreateProblemDetails(
                        "Give the id of every location of the household once."
                    )
                );
            default:
                return ModelRefusals.ToProblem(error) is { Status: { } status } model
                    ? StatusCode(status, model)
                    : StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
