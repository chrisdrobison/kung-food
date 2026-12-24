using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class NamingCookbooks
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    [Arguments(" \n\t", CookbookNameProblem.Blank)]
    [Arguments(
        "eighty-one characters eighty-one characters eighty-one characters eighty-one char",
        CookbookNameProblem.TooLong
    )]
    public async Task A_name_the_rules_refuse_is_refused_with_its_problem_and_makes_nothing(
        string name,
        CookbookNameProblem problem
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await App.Send<Result<Cookbook>>(new CreateCookbook(sam, name, null));

        await Assert.That(((CookbookNameInvalid)made.Errors.Single()).Problem).IsEqualTo(problem);
        await Assert.That(await App.ListCookbooksAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task The_longest_name_and_description_are_kept_as_typed_and_a_description_one_longer_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var name = new string('é', CookbookRules.NameMaxLength);
        var description = new string('日', CookbookRules.DescriptionMaxLength);

        var edge = await App.Send<Result<Cookbook>>(new CreateCookbook(sam, name, description));
        var over = await App.Send<Result<Cookbook>>(
            new CreateCookbook(sam, "Over", description + "日")
        );

        await Assert.That(over.HasError<CookbookDescriptionTooLong>()).IsTrue();
        var read = (await App.OpenCookbookAsync(sam, edge.Value)).Cookbook;
        await Assert.That(read.Name).IsEqualTo(name);
        await Assert.That(read.Description).IsEqualTo(description);
        await Assert.That((await App.ListCookbooksAsync(sam)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_second_cookbook_whose_name_differs_only_in_case_accents_and_spacing_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.MakeCookbook(sam, "Crème brûlée");

        var same = await App.Send<Result<Cookbook>>(
            new CreateCookbook(sam, " CREME   brulee ", null)
        );
        var different = await App.Send<Result<Cookbook>>(
            new CreateCookbook(sam, "creme brulees", null)
        );

        await Assert.That(same.HasError<CookbookNameTaken>()).IsTrue();
        await Assert.That(different.IsSuccess).IsTrue();
        await Assert
            .That((await App.ListCookbooksAsync(sam)).Select(c => c.Name))
            .IsEquivalentTo(["Crème brûlée", "creme brulees"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Renaming_to_a_name_another_cookbook_has_or_to_a_bad_name_is_refused_but_recasing_one_s_own_is_fine()
    {
        var sam = await App.CreateHouseholdAsync();
        var weeknights = await App.MakeCookbook(sam, "Weeknights");
        await App.MakeCookbook(sam, "Holidays");

        var taken = await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, weeknights.Id, "holidays", null)
        );
        var blank = await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, weeknights.Id, " ", null)
        );
        var afterRefusals = (await App.OpenCookbookAsync(sam, weeknights)).Cookbook.Name;
        var recased = await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, weeknights.Id, "WEEKNIGHTS", "Fast")
        );

        await Assert.That(taken.HasError<CookbookNameTaken>()).IsTrue();
        await Assert.That(blank.HasError<CookbookNameInvalid>()).IsTrue();
        await Assert.That(afterRefusals).IsEqualTo("Weeknights");
        await Assert.That(recased.Value.Name).IsEqualTo("WEEKNIGHTS");
        await Assert
            .That((await App.ListCookbooksAsync(sam)).Select(c => $"{c.Name}:{c.Description}"))
            .IsEquivalentTo(["Holidays:", "WEEKNIGHTS:Fast"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_renamed_cookbook_and_a_deleted_one_free_their_names()
    {
        var sam = await App.CreateHouseholdAsync();
        var weeknights = await App.MakeCookbook(sam, "Weeknights");
        var sundays = await App.MakeCookbook(sam, "Sundays");
        await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, weeknights.Id, "Late suppers", null)
        );
        await App.Send<Result>(new DeleteCookbook(sam, sundays.Id));

        var afterRename = await App.Send<Result<Cookbook>>(
            new CreateCookbook(sam, "weeknights", null)
        );
        var afterDelete = await App.Send<Result<Cookbook>>(
            new CreateCookbook(sam, "SUNDAYS", null)
        );

        await Assert.That(afterRename.IsSuccess).IsTrue();
        await Assert.That(afterDelete.IsSuccess).IsTrue();
        await Assert
            .That((await App.ListCookbooksAsync(sam)).Select(c => c.Name))
            .IsEquivalentTo(["Late suppers", "SUNDAYS", "weeknights"], CollectionOrdering.Matching);
    }
}
