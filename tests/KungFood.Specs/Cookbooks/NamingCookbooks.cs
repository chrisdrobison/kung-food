using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Cookbooks;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Cookbooks;

public class NamingCookbooks
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await AccountsAndHouseholds.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static Task<Result<Cookbook>> Create(
        SpecSystem system,
        SignedUpAccount who,
        string? name,
        string? description = null
    ) => system.Send<Result<Cookbook>>(new CreateCookbook(who.Caller, name!, description));

    [Test]
    public async Task A_name_is_trimmed_and_its_inner_whitespace_collapsed()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await Create(system, sam, "  Grandma's \n  favourites ");

        await Assert.That(made.Value.Name).IsEqualTo("Grandma's favourites");
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("\n\t")]
    public async Task A_blank_name_is_refused_and_says_so(string name)
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await Create(system, sam, name);

        var refusal = (CookbookNameInvalid)made.Errors.Single();
        await Assert.That(refusal.Problem).IsEqualTo(CookbookNameProblem.Blank);
        await Assert
            .That(await system.Send<IReadOnlyList<CookbookListing>>(new ListCookbooks(sam.Caller)))
            .IsEmpty();
    }

    [Test]
    public async Task A_name_of_eighty_characters_is_the_longest_and_one_over_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var edge = await Create(system, sam, new string('n', 80));
        var over = await Create(system, sam, new string('m', 81));
        var paddedEdge = await Create(system, sam, "  " + new string('p', 80) + "  ");

        await Assert.That(edge.IsSuccess).IsTrue();
        await Assert.That(paddedEdge.IsSuccess).IsTrue();
        await Assert
            .That(((CookbookNameInvalid)over.Errors.Single()).Problem)
            .IsEqualTo(CookbookNameProblem.TooLong);
    }

    [Test]
    public async Task A_description_of_five_hundred_characters_is_the_longest_and_a_blank_one_is_none()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var edge = await Create(system, sam, "Edge", new string('d', 500));
        var over = await Create(system, sam, "Over", new string('d', 501));
        var blank = await Create(system, sam, "Blank", "   ");

        await Assert.That(edge.IsSuccess).IsTrue();
        await Assert.That(over.HasError<CookbookDescriptionTooLong>()).IsTrue();
        await Assert.That(blank.Value.Description).IsNull();
    }

    [Test]
    public async Task Two_names_that_differ_only_in_case_accents_or_spacing_are_the_same_name()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Create(system, sam, "Crème brûlée");

        var cased = await Create(system, sam, "CRÈME BRÛLÉE");
        var accents = await Create(system, sam, "creme brulee");
        var spaced = await Create(system, sam, "creme   brulee ");
        var different = await Create(system, sam, "creme brulees");

        await Assert.That(cased.HasError<CookbookNameTaken>()).IsTrue();
        await Assert.That(accents.HasError<CookbookNameTaken>()).IsTrue();
        await Assert.That(spaced.HasError<CookbookNameTaken>()).IsTrue();
        await Assert.That(different.IsSuccess).IsTrue();
    }

    [Test]
    public async Task The_name_key_is_the_one_tags_use()
    {
        await Assert
            .That(
                new Cookbook(
                    Guid.NewGuid(),
                    "  Crème   Brûlée ",
                    null,
                    default,
                    default,
                    []
                ).NameKey
            )
            .IsEqualTo(KungFood.Domain.Recipes.TagKey.Of("creme brulee"));
    }

    [Test]
    public async Task Renaming_to_a_name_another_cookbook_has_is_refused_but_keeping_or_recasing_one_s_own_is_fine()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var weeknights = (await Create(system, sam, "Weeknights")).Value;
        await Create(system, sam, "Holidays");

        var taken = await system.Send<Result<Cookbook>>(
            new UpdateCookbook(sam.Caller, weeknights.Id, "holidays", null)
        );
        var recased = await system.Send<Result<Cookbook>>(
            new UpdateCookbook(sam.Caller, weeknights.Id, "WEEKNIGHTS", "Fast")
        );
        var blank = await system.Send<Result<Cookbook>>(
            new UpdateCookbook(sam.Caller, weeknights.Id, " ", null)
        );

        await Assert.That(taken.HasError<CookbookNameTaken>()).IsTrue();
        await Assert.That(recased.Value.Name).IsEqualTo("WEEKNIGHTS");
        await Assert.That(blank.HasError<CookbookNameInvalid>()).IsTrue();
        var listed = await system.Send<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(sam.Caller)
        );
        await Assert.That(listed.Select(c => c.Name)).IsEquivalentTo(["Holidays", "WEEKNIGHTS"]);
    }

    [Test]
    public async Task A_deleted_cookbook_frees_its_name()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = (await Create(system, sam, "Weeknights")).Value;
        await system.Send<Result>(new DeleteCookbook(sam.Caller, made.Id));

        var again = await Create(system, sam, "weeknights");

        await Assert.That(again.IsSuccess).IsTrue();
    }
}
