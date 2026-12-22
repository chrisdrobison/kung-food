using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.CookbookSharing;

/// <summary>Sections of a cookbook A shares with B to read or edit (issue 378).</summary>
public class SectionsOfASharedCookbook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(
        Cookbook Cookbook,
        CookbookSection Soups,
        CookbookSection Bakes,
        Guid Ants,
        Guid Beans
    )> SetUpAsync(Domain.Households.Caller a, Domain.Households.Caller b, CookbookShareRole role)
    {
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var ants = await App.MakeRecipe(a, "Ants");
        var beans = await App.MakeRecipe(a, "Beans");
        await App.Add(a, cookbook, ants);
        await App.Add(a, cookbook, beans);
        var soups = await App.MakeSection(a, cookbook, "Soups");
        var bakes = await App.MakeSection(a, cookbook, "Bakes");
        await App.SetCookbookOrderAsync(a, cookbook, [ants.Id], (soups, [beans.Id]), (bakes, []));
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, role));
        return (cookbook, soups, bakes, ants.Id, beans.Id);
    }

    [Test]
    public async Task Nine_A_household_that_reads_the_cookbook_sees_its_sections_empty_ones_too()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, soups, bakes, ants, beans) = await SetUpAsync(
            a,
            b,
            CookbookShareRole.Viewer
        );

        var read = await App.ReadAsync(b, cookbook);

        await Assert.That(read.Sections.JoinSectionNames()).IsEqualTo("Soups, Bakes");
        await Assert.That(read.Sections[0].Id).IsEqualTo(soups.Id);
        await Assert.That(read.Sections[0].RecipeIds).IsEquivalentTo([beans]);
        await Assert.That(read.Sections[1].Id).IsEqualTo(bakes.Id);
        await Assert.That(read.Sections[1].RecipeIds).IsEmpty();
        await Assert
            .That(read.Recipes.Select(r => r.Id))
            .IsEquivalentTo([ants, beans], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Nine_An_editing_household_moves_a_recipe_between_sections_and_changes_the_order_of_sections()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, soups, bakes, ants, beans) = await SetUpAsync(
            a,
            b,
            CookbookShareRole.Editor
        );

        var ordered = await App.Send<Result>(
            new SetSharedCookbookOrder(
                b,
                cookbook.Id,
                [],
                [new(bakes.Id, [beans]), new(soups.Id, [ants])]
            )
        );

        await Assert.That(ordered.IsSuccess).IsTrue();
        var stored = await App.GetStoredCookbookAsync(a, cookbook);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Bakes, Soups");
        await Assert.That(stored.Sections[0].RecipeIds).IsEquivalentTo([beans]);
        await Assert.That(stored.Sections[1].RecipeIds).IsEquivalentTo([ants]);
        await Assert.That(stored.UnsectionedRecipeIds).IsEmpty();
    }

    [Test]
    public async Task Nine_An_order_that_does_not_hold_every_section_is_refused()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, soups, _, ants, beans) = await SetUpAsync(a, b, CookbookShareRole.Editor);

        var refused = await App.Send<Result>(
            new SetSharedCookbookOrder(b, cookbook.Id, [ants], [new(soups.Id, [beans])])
        );

        await Assert.That(refused.HasError<CookbookOrderMismatch>()).IsTrue();
        await Assert
            .That((await App.GetStoredCookbookAsync(a, cookbook)).Sections.JoinSectionNames())
            .IsEqualTo("Soups, Bakes");
    }

    [Test]
    public async Task Nine_A_household_that_may_only_read_is_refused_an_order_as_before()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, soups, bakes, ants, beans) = await SetUpAsync(
            a,
            b,
            CookbookShareRole.Viewer
        );

        var refused = await App.Send<Result>(
            new SetSharedCookbookOrder(
                b,
                cookbook.Id,
                [],
                [new(bakes.Id, [beans]), new(soups.Id, [ants])]
            )
        );

        await Assert.That(refused.HasError<CookbookReadOnly>()).IsTrue();
        await Assert
            .That((await App.GetStoredCookbookAsync(a, cookbook)).Sections.JoinSectionNames())
            .IsEqualTo("Soups, Bakes");
    }
}
