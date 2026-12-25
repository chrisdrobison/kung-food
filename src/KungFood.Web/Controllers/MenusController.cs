using FluentResults;
using KungFood.Application.Menus;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Menus;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's menus: a name, a day, a serving time and recipes at a scale, with a timeline counted back from serving.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/menus")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class MenusController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the household's menus, each with its dishes and when the first is begun.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The menus by date, then serving time.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Name = "ListMenus")]
    [ProducesResponseType<IReadOnlyList<MenuListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<MenuListItem>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<IReadOnlyList<MenuView>>(
                    new ListMenus(HttpContext.GetCaller()),
                    cancellationToken
                )
            )
                .Select(m => m.ToListItem())
                .ToList()
        );

    /// <summary>Makes a menu with no dishes.</summary>
    /// <remarks>A household has at most 100 menus. A name need not be unique.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The name, day, serving time and people.</param>
    /// <response code="201">The menu.</response>
    /// <response code="400">The name is blank or over 80 characters (`menu-name-invalid`), the people are not 1 to 100 (`menu-people-invalid`), or the serving time is not `HH:mm`. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="409">The household already has 100 menus (`too-many-menus`).</response>
    [HttpPost(Name = "CreateMenu")]
    [ProducesResponseType<MenuDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<MenuDetail>> Create(
        Guid householdId,
        NewMenu request,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<MenuView>>(
            request.ToCommand(HttpContext.GetCaller()),
            cancellationToken
        );
        return result.IsSuccess
            ? Created(
                $"/api/households/{householdId}/menus/{result.Value.Menu.Id}",
                result.Value.ToDetail()
            )
            : ToRefusal(result.Errors[0]);
    }

    /// <summary>Reads a menu.</summary>
    /// <remarks>The timeline is worked out now from each recipe's stored times: a recipe's total time, or its prep and cook together, before serving.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="menuId">The menu's id.</param>
    /// <response code="200">The menu with its dishes and timeline.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such menu in it (`no-such-menu`).</response>
    [HttpGet("{menuId:guid}", Name = "GetMenu")]
    [ProducesResponseType<MenuDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<MenuDetail>> Get(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<MenuView>>(
                new GetMenu(HttpContext.GetCaller(), menuId),
                cancellationToken
            )
        );

    /// <summary>Changes a menu's name, day, serving time and people.</summary>
    /// <remarks>Changing the people from one number to another rescales each dish that served exactly the old number.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="menuId">The menu's id.</param>
    /// <param name="request">The new name, day, serving time and people. Its dishes stay.</param>
    /// <response code="200">The menu as it is now.</response>
    /// <response code="400">The name is blank or over 80 characters (`menu-name-invalid`), the people are not 1 to 100 (`menu-people-invalid`), or the serving time is not `HH:mm`. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such menu in it (`no-such-menu`).</response>
    [HttpPut("{menuId:guid}", Name = "ChangeMenu")]
    [ProducesResponseType<MenuDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<MenuDetail>> Change(
        Guid householdId,
        Guid menuId,
        MenuChanges request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<MenuView>>(
                request.ToCommand(HttpContext.GetCaller(), menuId),
                cancellationToken
            )
        );

    /// <summary>Deletes a menu and its dishes.</summary>
    /// <remarks>The recipes stay.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="menuId">The menu's id.</param>
    /// <response code="204">The menu is gone.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such menu in it (`no-such-menu`).</response>
    [HttpDelete("{menuId:guid}", Name = "DeleteMenu")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new DeleteMenu(HttpContext.GetCaller(), menuId),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result.Errors[0]);
    }

    /// <summary>Puts a recipe on a menu.</summary>
    /// <remarks>The recipe's title is copied now, so the dish can still be named if the recipe is deleted. A menu has at most 30 dishes and a recipe is on it once. It goes last unless a position is given. With no scale it gets the one that serves the menu's people, counted from the recipe's servings, else 1.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="menuId">The menu's id.</param>
    /// <param name="request">The recipe, its scale and its position.</param>
    /// <response code="200">The menu as it is now.</response>
    /// <response code="400">The scale is not above 0 or a part is over 1,000,000 (`dish-scale-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such menu (`no-such-menu`), or no such recipe in the household (`no-such-recipe`).</response>
    /// <response code="409">The menu has 30 dishes (`menu-full`), or the recipe is already on it (`recipe-already-on-menu`).</response>
    [HttpPost("{menuId:guid}/dishes", Name = "AddMenuDish")]
    [ProducesResponseType<MenuDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<MenuDetail>> AddDish(
        Guid householdId,
        Guid menuId,
        NewMenuDish request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<MenuView>>(
                request.ToCommand(HttpContext.GetCaller(), menuId),
                cancellationToken
            )
        );

    /// <summary>Changes a dish's scale.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="menuId">The menu's id.</param>
    /// <param name="dishId">The dish's id.</param>
    /// <param name="request">The new scale. Omitted means 1.</param>
    /// <response code="200">The menu as it is now.</response>
    /// <response code="400">The scale is not above 0 or a part is over 1,000,000 (`dish-scale-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such menu (`no-such-menu`), or no such dish on it (`no-such-dish`).</response>
    [HttpPut("{menuId:guid}/dishes/{dishId:guid}", Name = "ChangeMenuDish")]
    [ProducesResponseType<MenuDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<MenuDetail>> ChangeDish(
        Guid householdId,
        Guid menuId,
        Guid dishId,
        MenuDishChanges request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<MenuView>>(
                request.ToCommand(HttpContext.GetCaller(), menuId, dishId),
                cancellationToken
            )
        );

    /// <summary>Takes a dish off a menu.</summary>
    /// <remarks>This is also how a dish whose recipe was deleted goes.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="menuId">The menu's id.</param>
    /// <param name="dishId">The dish's id.</param>
    /// <response code="200">The menu as it is now.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such menu (`no-such-menu`), or no such dish on it (`no-such-dish`).</response>
    [HttpDelete("{menuId:guid}/dishes/{dishId:guid}", Name = "RemoveMenuDish")]
    [ProducesResponseType<MenuDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<MenuDetail>> RemoveDish(
        Guid householdId,
        Guid menuId,
        Guid dishId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<MenuView>>(
                new RemoveMenuDish(HttpContext.GetCaller(), menuId, dishId),
                cancellationToken
            )
        );

    private ActionResult<MenuDetail> ToResponse(Result<MenuView> result) =>
        result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);

    private ActionResult ToRefusal(IError error) =>
        error switch
        {
            MenuPeopleInvalid refusal => StatusCode(
                Problems.MenuPeopleInvalid.Status,
                Problems.MenuPeopleInvalid.CreateProblemDetails(
                    $"A menu is for 1 to {refusal.Limit} people."
                )
            ),
            MenuNameInvalid refusal => StatusCode(
                Problems.MenuNameInvalid.Status,
                Problems.MenuNameInvalid.CreateProblemDetails(
                    $"A menu's name is 1 to {refusal.Limit} characters."
                )
            ),
            TooManyMenus refusal => StatusCode(
                Problems.TooManyMenus.Status,
                Problems.TooManyMenus.CreateProblemDetails(
                    $"A household has at most {refusal.Limit} menus."
                )
            ),
            MenuFull refusal => StatusCode(
                Problems.MenuFull.Status,
                Problems.MenuFull.CreateProblemDetails(
                    $"A menu has at most {refusal.Limit} dishes."
                )
            ),
            RecipeAlreadyOnMenu => StatusCode(
                Problems.RecipeAlreadyOnMenu.Status,
                Problems.RecipeAlreadyOnMenu.CreateProblemDetails(
                    "That recipe is already on the menu."
                )
            ),
            DishScaleInvalid refusal => StatusCode(
                Problems.DishScaleInvalid.Status,
                Problems.DishScaleInvalid.CreateProblemDetails(
                    $"The scale must be above 0, with a numerator and a denominator of at most {refusal.Limit}."
                )
            ),
            NoSuchDish => StatusCode(
                Problems.NoSuchDish.Status,
                Problems.NoSuchDish.CreateProblemDetails(
                    "There is no dish with that id on this menu."
                )
            ),
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails(
                    "There is no recipe with that id in this household."
                )
            ),
            NoSuchMenu => StatusCode(
                Problems.NoSuchMenu.Status,
                Problems.NoSuchMenu.CreateProblemDetails(
                    "There is no menu with that id in this household."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
