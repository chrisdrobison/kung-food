using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Recipes;

// What the assistant specs share: a token, a recipe written as an assistant would send it and the call that saves it.
internal static class AssistantRecipes
{
    public static readonly AssistantSource Laptop = new(
        Guid.Parse("00000000-0000-0000-0000-0000000000a1"),
        "Claude Code on my laptop"
    );

    public static IReadOnlyList<AssistantIngredientGroup> Lentils() =>
        [
            new AssistantIngredientGroup(
                null,
                ["1½ cups brown lentils, rinsed", "2 tbsp olive oil", "1 onion, diced"]
            ),
            new AssistantIngredientGroup("To finish", ["Salt, to taste"]),
        ];

    public static IReadOnlyList<AssistantStepGroup> Simmer() =>
        [new AssistantStepGroup(null, ["Heat the oil.", "Simmer the lentils for 25 minutes."])];

    public static SaveRecipeFromAssistant Make(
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
            ingredients ?? Lentils(),
            steps ?? Simmer(),
            yield,
            10,
            30,
            40,
            ["Keeps for three days."],
            tags ?? ["dinner", "Soup"],
            sourceUrl
        );

    public static async Task<AssistantRecipeSaved> Save(
        SpecSystem system,
        SaveRecipeFromAssistant command
    ) => (await system.Send<Result<AssistantRecipeSaved>>(command)).Value;

    public static Task<Result<AssistantRecipeSaved>> TrySave(
        SpecSystem system,
        SaveRecipeFromAssistant command
    ) => system.Send<Result<AssistantRecipeSaved>>(command);

    public static Task<Result<Recipe>> Read(SpecSystem system, SignedUpAccount who, Guid id) =>
        system.Send<Result<Recipe>>(new GetRecipe(who.Caller, id));

    public static IReadOnlyList<ImportDraftLine> ParsedByTheImport(params string[] lines) =>
        [.. lines.Select(ImportDraftLine.From)];

    public static (Quantity? Quantity, string? Food, string? Note) Shape(IngredientLine line) =>
        (line.Quantity, line.Food, line.Note);
}
