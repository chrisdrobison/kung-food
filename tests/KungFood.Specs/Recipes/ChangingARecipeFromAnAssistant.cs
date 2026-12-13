using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Specs.Archives;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Recipes;

public class ChangingARecipeFromAnAssistant
{
    private static SaveRecipeFromAssistant Change(
        SignedUpAccount who,
        Recipe current,
        string title = "Lentil stew",
        AssistantSource? token = null
    ) =>
        new(
            who.Caller,
            token ?? new AssistantSource(Guid.NewGuid(), "Another token"),
            current.Id,
            current.Version,
            title,
            [new AssistantIngredientGroup(null, ["2 cups red lentils", "1 tsp cumin"])],
            [new AssistantStepGroup(null, ["Simmer everything."])]
        );

    [Test]
    public async Task A_change_keeps_the_photo()
    {
        var (system, sam, _) = await BringingIn.StartAsync();
        await using var _ = system;
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));
        await BringingIn.Photograph(system, sam, made.Recipe.Recipe);

        var changed = await AssistantRecipes.Save(system, Change(sam, made.Recipe.Recipe));

        var read = (await AssistantRecipes.Read(system, sam, changed.Recipe.Recipe.Id)).Value;
        await Assert.That(read.Photo).IsNotNull();
    }
}
