using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.PublicCookbooks;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.PublicCookbooks;

/// <summary>Publishing a cookbook by public link (issue 370).</summary>
public class PublishingACookbook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_cookbook_has_no_public_page_until_a_member_turns_it_on_and_the_same_link_is_shown_again()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");

        var before = await App.Send<Result<PublicCookbookLink?>>(
            new GetPublicCookbookLink(a, cookbook.Id)
        );
        var on = await App.Send<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(a, cookbook.Id)
        );
        var again = await App.Send<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(a, cookbook.Id)
        );
        var shown = await App.Send<Result<PublicCookbookLink?>>(
            new GetPublicCookbookLink(a, cookbook.Id)
        );

        await Assert.That(before.Value).IsNull();
        await Assert.That(PublicCookbookRules.IsToken(on.Value.Token)).IsTrue();
        await Assert.That(again.Value).IsEqualTo(on.Value);
        await Assert.That(shown.Value).IsEqualTo(on.Value);
        await Assert.That(on.Value.CookbookId).IsEqualTo(cookbook.Id);
    }

    [Test]
    public async Task Two_members_turning_it_on_at_once_get_the_same_link()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");

        var both = await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .Select(_ =>
                    App.Send<Result<PublicCookbookLink>>(
                        new TurnOnPublicCookbookLink(a, cookbook.Id)
                    )
                )
        );

        await Assert.That(both.Select(r => r.Value.Token).Distinct().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task Three_Turning_it_off_ends_the_page_at_once_and_turning_it_on_again_makes_a_different_link()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.PublishCookbookAsync(a, "Weeknights", "Pie");
        var first = cookbook.Link.Token;

        var off = await App.Send<Result>(new TurnOffPublicCookbookLink(a, cookbook.Cookbook.Id));
        var offAgain = await App.Send<Result>(
            new TurnOffPublicCookbookLink(a, cookbook.Cookbook.Id)
        );
        var gone = await App.Send<Result<PublicCookbookPage>>(new ReadPublicCookbook(first));
        var shown = await App.Send<Result<PublicCookbookLink?>>(
            new GetPublicCookbookLink(a, cookbook.Cookbook.Id)
        );
        var second = await App.Send<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(a, cookbook.Cookbook.Id)
        );
        var stillGone = await App.Send<Result<PublicCookbookPage>>(new ReadPublicCookbook(first));

        await Assert.That(off.IsSuccess).IsTrue();
        await Assert.That(offAgain.IsSuccess).IsTrue();
        await Assert.That(gone.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(shown.Value).IsNull();
        await Assert.That(second.Value.Token).IsNotEqualTo(first);
        await Assert.That(stillGone.HasError<NoSuchPublicPage>()).IsTrue();
    }

    [Test]
    public async Task Four_Deleting_the_cookbook_ends_the_page()
    {
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.PublishCookbookAsync(a, "Weeknights", "Pie");

        await App.Send<Result>(new DeleteCookbook(a, cookbook.Cookbook.Id));

        await Assert
            .That(
                (
                    await App.Send<Result<PublicCookbookPage>>(
                        new ReadPublicCookbook(cookbook.Link.Token)
                    )
                ).HasError<NoSuchPublicPage>()
            )
            .IsTrue();
    }

    [Test]
    public async Task Ten_Another_household_cannot_turn_on_see_or_turn_off_the_page_even_when_it_reads_or_edits_the_cookbook()
    {
        var (a, c) = await App.CreateTwoHouseholdsAsync();
        var (b, _) = await App.CreateTwoHouseholdsAsync();
        var published = await App.PublishCookbookAsync(a, "Weeknights", "Pie");
        var cookbook = published.Cookbook;
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, CookbookShareRole.Editor));

        foreach (var other in new[] { b, c })
        {
            var shown = await App.Send<Result<PublicCookbookLink?>>(
                new GetPublicCookbookLink(other, cookbook.Id)
            );
            var on = await App.Send<Result<PublicCookbookLink>>(
                new TurnOnPublicCookbookLink(other, cookbook.Id)
            );
            var off = await App.Send<Result>(new TurnOffPublicCookbookLink(other, cookbook.Id));

            await Assert.That(shown.HasError<NoSuchCookbook>()).IsTrue();
            await Assert.That(on.HasError<NoSuchCookbook>()).IsTrue();
            await Assert.That(off.HasError<NoSuchCookbook>()).IsTrue();
        }

        await Assert
            .That(
                (
                    await App.Send<Result<PublicCookbookPage>>(
                        new ReadPublicCookbook(published.Link.Token)
                    )
                ).IsSuccess
            )
            .IsTrue();
    }
}
