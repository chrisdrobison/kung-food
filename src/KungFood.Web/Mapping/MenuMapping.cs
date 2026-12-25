using KungFood.Application.Menus;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Domain.Menus;

namespace KungFood.Web.Mapping;

internal static class MenuMapping
{
    public static MenuListItem ToListItem(this MenuView view) =>
        new(
            view.Menu.Id,
            view.Menu.Name,
            view.Menu.Date,
            view.Menu.ServeTime,
            [
                .. view.Dishes.Select(d => new MenuListDish(
                    d.Dish.RecipeId,
                    d.Title,
                    d.RecipeGone,
                    d.Photo?.ToDetail()
                )),
            ],
            view.Menu.People,
            view.Timeline.FirstStartAt
        );

    public static MenuDetail ToDetail(this MenuView view) =>
        new(
            view.Menu.Id,
            view.Menu.Name,
            view.Menu.Date,
            view.Menu.ServeTime,
            [
                .. view.Dishes.Select(d => new MenuDishDetail(
                    d.Dish.Id,
                    d.Dish.RecipeId,
                    d.Title,
                    new Fraction((long)d.Dish.Scale.Numerator, (long)d.Dish.Scale.Denominator),
                    d.RecipeGone,
                    d.Photo?.ToDetail(),
                    d.Yield?.ToDetail()
                )),
            ],
            [
                .. view.Timeline.Entries.Select(e => new MenuTimelineEntryDetail(
                    e.At,
                    e.Kind switch
                    {
                        Domain.Menus.MenuTimelineKind.Start => Contracts.MenuTimelineKind.Start,
                        Domain.Menus.MenuTimelineKind.StartCooking => Contracts
                            .MenuTimelineKind
                            .StartCooking,
                        _ => Contracts.MenuTimelineKind.Serve,
                    },
                    e.DishId,
                    e.Title
                )),
            ],
            view.Timeline.UntimedDishIds,
            view.Menu.People
        );

    public static CreateMenu ToCommand(this NewMenu request, Caller caller) =>
        new(caller, request.Name, request.Date, request.ServeTime, request.People);

    public static UpdateMenu ToCommand(this MenuChanges request, Caller caller, Guid menuId) =>
        new(caller, menuId, request.Name, request.Date, request.ServeTime, request.People);

    public static AddMenuDish ToCommand(this NewMenuDish request, Caller caller, Guid menuId) =>
        new(
            caller,
            menuId,
            request.RecipeId,
            request.Scale?.Numerator,
            request.Scale?.Denominator,
            request.Position
        );

    public static UpdateMenuDish ToCommand(
        this MenuDishChanges request,
        Caller caller,
        Guid menuId,
        Guid dishId
    ) => new(caller, menuId, dishId, request.Scale?.Numerator, request.Scale?.Denominator);
}
