using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>A token, an assistant's recipe and the save call the tests share.</summary>
internal static class AssistantRecipes
{
    public static readonly AssistantSource Laptop = new(
        Guid.Parse("00000000-0000-0000-0000-0000000000a1"),
        "Claude Code on my laptop"
    );

    public static IReadOnlyList<AssistantIngredientGroup> CreateLentilIngredients() =>
        [
            new AssistantIngredientGroup(
                null,
                ["1½ cups brown lentils, rinsed", "2 tbsp olive oil", "1 onion, diced"]
            ),
            new AssistantIngredientGroup("To finish", ["Salt, to taste"]),
        ];

    public static IReadOnlyList<AssistantStepGroup> CreateSimmerSteps() =>
        [new AssistantStepGroup(null, ["Heat the oil.", "Simmer the lentils for 25 minutes."])];

    public static SaveRecipeFromAssistant CreateSaveCommand(
        Caller caller,
        string title = "Smoky lentil stew",
        IReadOnlyList<AssistantIngredientGroup>? ingredients = null,
        IReadOnlyList<AssistantStepGroup>? steps = null,
        AssistantSource? token = null,
        string? yield = "4 servings",
        string? sourceUrl = null,
        IReadOnlyList<string>? tags = null
    ) =>
        new(
            caller,
            token ?? Laptop,
            null,
            null,
            title,
            ingredients ?? CreateLentilIngredients(),
            steps ?? CreateSimmerSteps(),
            yield,
            10,
            30,
            40,
            ["Keeps for three days."],
            tags ?? ["dinner", "Soup"],
            sourceUrl
        );

    public static async Task<AssistantRecipeSaved> Save(
        UseCaseSystem app,
        SaveRecipeFromAssistant command
    ) => (await app.Send<Result<AssistantRecipeSaved>>(command)).Value;

    public static Task<Result<AssistantRecipeSaved>> TrySave(
        UseCaseSystem app,
        SaveRecipeFromAssistant command
    ) => app.Send<Result<AssistantRecipeSaved>>(command);

    public static Task<Result<Recipe>> Read(UseCaseSystem app, Caller who, Guid id) =>
        app.Send<Result<Recipe>>(new GetRecipe(who, id));

    public static (Quantity? Quantity, string? Food, string? Note) DescribeLine(
        IngredientLine line
    ) => (line.Quantity, line.Food, line.Note);
}
