using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Contracts;
using KungFood.Domain.Shopping;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The household's shopping list: filled from recipes and by hand, merged by food, checked off in the shop.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/shopping-list")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class ShoppingListController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the shopping list.</summary>
    /// <remarks>The list is made on first use, so a household that never used it reads an empty one.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The items grouped by aisle.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Name = "GetShoppingList")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                new GetShoppingList(HttpContext.GetCaller()),
                cancellationToken
            )
        );

    /// <summary>Puts a recipe's ingredient lines on the list.</summary>
    /// <remarks>
    /// Each line is matched to a catalogue food by code. Lines of the same food become one item, keeping what each line added, and an
    /// item's amount is worked out when it is read. Putting a recipe on the list again replaces its earlier lines, so it is never counted twice.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The scale and the lines to leave out.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The scale is not above 0 (`shopping-scale-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpPut("recipes/{recipeId:guid}", Name = "AddRecipeToShoppingList")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> AddRecipe(
        Guid householdId,
        Guid recipeId,
        AddRecipeToShoppingListRequest request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                request.ToCommand(HttpContext.GetCaller(), recipeId),
                cancellationToken
            )
        );

    /// <summary>Takes a recipe's share off the list.</summary>
    /// <remarks>Only what the recipe added goes; an item left with nothing goes too.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no item on the list is for the recipe (`recipe-not-on-shopping-list`).</response>
    [HttpDelete("recipes/{recipeId:guid}", Name = "RemoveRecipeFromShoppingList")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> RemoveRecipe(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                new RemoveRecipeFromShoppingList(HttpContext.GetCaller(), recipeId),
                cancellationToken
            )
        );

    /// <summary>Adds an item by hand.</summary>
    /// <remarks>
    /// The text is read by the ingredient line parser and matched to the catalogue by code; no model is used. When the request has an `id`
    /// and the household's list already has an item or a line with it, nothing changes and the list is returned as it is, so sending the
    /// same item again (after a lost answer, or when a device replays what it kept offline) adds it once.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The text, and an id made by the sender.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The text is missing or too long (`shopping-text-invalid`), or the id is not a GUID (`shopping-item-id-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpPost("items", Name = "AddShoppingItem")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> AddItem(
        Guid householdId,
        NewShoppingItem request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                new AddShoppingItem(HttpContext.GetCaller(), request.Text, request.Id),
                cancellationToken
            )
        );

    /// <summary>Checks or unchecks an item.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="itemId">The item's id.</param>
    /// <param name="request">Whether it is checked.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such item on its list.</response>
    [HttpPut("items/{itemId:guid}/checked", Name = "SetShoppingItemChecked")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> SetChecked(
        Guid householdId,
        Guid itemId,
        ShoppingItemChecked request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                new SetShoppingItemChecked(HttpContext.GetCaller(), itemId, request.Checked),
                cancellationToken
            )
        );

    /// <summary>Changes the amount of an item.</summary>
    /// <remarks>
    /// The amount stands while the lines of the item that have an amount stay the same; when one is added or taken away, the item has
    /// their sum again. Leaving everything out puts the sum back.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="itemId">The item's id.</param>
    /// <param name="request">The amount, or nothing for the sum.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The amount is not valid (`shopping-amount-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such item on its list.</response>
    [HttpPut("items/{itemId:guid}/amount", Name = "ChangeShoppingItemAmount")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> ChangeAmount(
        Guid householdId,
        Guid itemId,
        ShoppingItemAmount request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                request.ToCommand(HttpContext.GetCaller(), itemId),
                cancellationToken
            )
        );

    /// <summary>Deletes an item with everything it holds.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="itemId">The item's id.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such item on its list.</response>
    [HttpDelete("items/{itemId:guid}", Name = "DeleteShoppingItem")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> DeleteItem(
        Guid householdId,
        Guid itemId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                new DeleteShoppingItem(HttpContext.GetCaller(), itemId),
                cancellationToken
            )
        );

    /// <summary>Takes every checked item off the list.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The list as it is now.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpDelete("checked", Name = "ClearCheckedShoppingItems")]
    [ProducesResponseType<ShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ShoppingListDetail>> ClearChecked(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<ShoppingListView>>(
                new ClearCheckedShoppingItems(HttpContext.GetCaller()),
                cancellationToken
            )
        );

    private ActionResult<ShoppingListDetail> ToResponse(Result<ShoppingListView> result)
    {
        if (result.IsSuccess)
            return Ok(result.Value.ToDetail());

        switch (result.Errors[0])
        {
            case ShoppingScaleInvalid refusal:
                return StatusCode(
                    Problems.ShoppingScaleInvalid.Status,
                    Problems.ShoppingScaleInvalid.CreateProblemDetails(
                        $"The scale must be above 0, with a numerator and a denominator of at most {refusal.Limit}."
                    )
                );
            case ShoppingTextInvalid refusal:
                var text = Problems.ShoppingTextInvalid.CreateProblemDetails(
                    refusal.Problem == ShoppingTextProblem.Missing
                        ? "Say what to add."
                        : $"An item is at most {refusal.Limit} characters."
                );
                text.Extensions["reason"] =
                    refusal.Problem == ShoppingTextProblem.Missing ? "missing" : "too-long";
                return StatusCode(Problems.ShoppingTextInvalid.Status, text);
            case ShoppingAmountInvalid:
                return StatusCode(
                    Problems.ShoppingAmountInvalid.Status,
                    Problems.ShoppingAmountInvalid.CreateProblemDetails(
                        "An amount is an exact fraction above 0 with a unit we know or none, and a range goes up."
                    )
                );
            case ShoppingItemIdInvalid:
                return StatusCode(
                    Problems.ShoppingItemIdInvalid.Status,
                    Problems.ShoppingItemIdInvalid.CreateProblemDetails(
                        "The id of an item must be a GUID."
                    )
                );
            case NoSuchShoppingItem:
                return StatusCode(
                    Problems.NoSuchShoppingItem.Status,
                    Problems.NoSuchShoppingItem.CreateProblemDetails(
                        "There is no item with that id on this household's shopping list."
                    )
                );
            case RecipeNotOnShoppingList:
                return StatusCode(
                    Problems.RecipeNotOnShoppingList.Status,
                    Problems.RecipeNotOnShoppingList.CreateProblemDetails(
                        "No item on this household's shopping list is for that recipe."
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
                return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
