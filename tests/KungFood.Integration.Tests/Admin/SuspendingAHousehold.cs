using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Admin;
using KungFood.Application.Calendar;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Households;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Admin;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Calendar;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.PublicCookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Suspending and resuming a household; scenario numbers are issue 458.</summary>
public class SuspendingAHousehold
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task One_A_member_is_refused_a_suspended_household_while_their_other_household_works_and_resuming_restores_it()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var samInAlexs = await sam.JoinAsync(App, alex);

        await Suspend(admin, sam.Caller);
        var suspended = await Resolve(sam.AccountId, sam.Caller.HouseholdId);
        var other = await Resolve(sam.AccountId, samInAlexs.HouseholdId);
        var listed = (
            await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(sam.AccountId))
        ).Value.ToDictionary(h => h.Id);
        await Resume(admin, sam.Caller);
        var resumed = await Resolve(sam.AccountId, sam.Caller.HouseholdId);

        await Assert.That(suspended.HasError<HouseholdSuspended>()).IsTrue();
        await Assert.That(other.IsSuccess).IsTrue();
        await Assert.That(listed[sam.Caller.HouseholdId].IsSuspended).IsTrue();
        await Assert.That(listed[samInAlexs.HouseholdId].IsSuspended).IsFalse();
        await Assert.That(resumed.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Five_Someone_who_is_not_a_member_gets_no_such_household_whether_it_is_suspended_or_not()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var stranger = await RegisteredAccount.RegisterAsync(App, "Stranger");

        var before = await Resolve(stranger.AccountId, sam.Caller.HouseholdId);
        await Suspend(admin, sam.Caller);
        var during = await Resolve(stranger.AccountId, sam.Caller.HouseholdId);

        await Assert.That(before.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(during.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(during.HasError<HouseholdSuspended>()).IsFalse();
    }

    [Test]
    public async Task Six_Suspending_and_resuming_are_recorded_with_the_household_and_repeating_either_records_nothing()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var name = (await App.Send<Result<Household>>(new GetHousehold(sam.Caller))).Value.Name;
        App.Clock.Set(Noon);

        var resumedFirst = await Resume(admin, sam.Caller);
        await Suspend(admin, sam.Caller);
        App.Clock.Set(Noon.AddMinutes(1));
        var suspendedAgain = await Suspend(admin, sam.Caller);
        await Resume(admin, sam.Caller);
        var resumedAgain = await Resume(admin, sam.Caller);

        await Assert.That(resumedFirst.IsSuccess).IsTrue();
        await Assert.That(suspendedAgain.IsSuccess).IsTrue();
        await Assert.That(resumedAgain.IsSuccess).IsTrue();
        var entries = await ListAdminActionsAsync(admin, sam.Caller.HouseholdId);
        await Assert
            .That(entries.Select(e => e.Action))
            .IsEquivalentTo([AdminActionKind.HouseholdResumed, AdminActionKind.HouseholdSuspended]);
        await Assert.That(entries.All(e => e.TargetKind == AdminTargetKind.Household)).IsTrue();
        await Assert.That(entries.All(e => e.TargetName == name)).IsTrue();
        await Assert.That(entries.All(e => e.Details is null)).IsTrue();
        await Assert
            .That(entries.Single(e => e.Action == AdminActionKind.HouseholdSuspended).At)
            .IsEqualTo(Noon);
    }

    [Test]
    public async Task A_household_that_does_not_exist_is_refused_for_both_and_nothing_is_recorded()
    {
        var admin = await RegisterAdminAsync();
        var missing = Guid.NewGuid();

        var suspended = await App.Send<Result>(new SuspendHousehold(admin, missing));
        var resumed = await App.Send<Result>(new ResumeHousehold(admin, missing));

        await Assert.That(suspended.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(resumed.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(await ListAdminActionsAsync(admin, missing)).IsEmpty();
    }

    [Test]
    [Repeat(3)]
    public async Task Two_admins_suspending_at_the_same_moment_record_it_once()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        await Task.WhenAll(Suspend(admin, sam.Caller), Suspend(admin, sam.Caller));

        await Assert
            .That(await ListAdminActionsAsync(admin, sam.Caller.HouseholdId))
            .HasSingleItem();
    }

    [Test]
    public async Task The_admins_list_marks_a_suspended_household()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, $"Sam {Guid.NewGuid():N}");
        var samName = (await App.Send<Result<Household>>(new GetHousehold(sam.Caller))).Value.Name;

        var before = await ListAdminHouseholdsAsync(samName);
        await Suspend(admin, sam.Caller);
        var during = await ListAdminHouseholdsAsync(samName);
        await Resume(admin, sam.Caller);
        var after = await ListAdminHouseholdsAsync(samName);

        await Assert.That(before.Suspended).IsFalse();
        await Assert.That(during.Suspended).IsTrue();
        await Assert.That(after.Suspended).IsFalse();
    }

    [Test]
    public async Task Four_A_members_access_token_is_refused_while_the_household_is_suspended_and_works_again_when_it_is_resumed()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var made = (
            await App.Send<Result<IssuedAccessToken>>(new CreateAccessToken(sam.Caller, "Laptop"))
        ).Value;

        await Suspend(admin, sam.Caller);
        var during = await ResolveTokenAsync(made.Secret);
        await Resume(admin, sam.Caller);
        var after = await ResolveTokenAsync(made.Secret);

        await Assert.That(during.HasError<HouseholdSuspended>()).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Two_And_Three_A_public_cookbooks_pages_and_photos_read_as_missing_while_it_is_suspended_and_work_again_when_it_is_resumed()
    {
        var admin = await RegisterAdminAsync();
        var (a, _) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, link) = await App.PublishCookbookAsync(a, "Weeknights", "Pie");
        var recipe = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single();

        await Suspend(admin, a);
        var during = await ReadPublicAsync(link.Token, recipe.Id);
        await Resume(admin, a);
        var after = await ReadPublicAsync(link.Token, recipe.Id);

        await Assert.That(during.Cookbook.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(during.Recipe.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(during.Photo.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(after.Cookbook.IsSuccess).IsTrue();
        await Assert.That(after.Recipe.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_cookbook_shared_to_another_household_is_missing_there_while_the_owner_is_suspended_and_back_when_it_is_resumed()
    {
        var admin = await RegisterAdminAsync();
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.ShareCookbookAsync(a, b, "Weeknights", "Pie");
        var recipe = (await App.OpenCookbookAsync(a, cookbook)).Recipes.Single();

        await Suspend(admin, a);
        var listed = await App.Send<IReadOnlyList<SharedCookbookListing>>(
            new ListSharedCookbooks(b)
        );
        var opened = await App.Send<Result<SharedCookbookContents>>(
            new GetSharedCookbook(b, cookbook.Id)
        );
        var read = await App.Send<Result<Recipe>>(new GetSharedRecipe(b, cookbook.Id, recipe.Id));
        var copied = await App.Send<Result<Recipe>>(
            new SaveCopyOfSharedRecipe(b, cookbook.Id, recipe.Id)
        );
        await Resume(admin, a);
        var listedAfter = await App.Send<IReadOnlyList<SharedCookbookListing>>(
            new ListSharedCookbooks(b)
        );
        var openedAfter = await App.Send<Result<SharedCookbookContents>>(
            new GetSharedCookbook(b, cookbook.Id)
        );

        await Assert.That(listed).IsEmpty();
        await Assert.That(opened.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(read.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(copied.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(listedAfter.Select(c => c.Id)).IsEquivalentTo([cookbook.Id]);
        await Assert.That(openedAfter.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_share_link_of_a_suspended_household_cannot_be_accepted_until_it_is_resumed()
    {
        var admin = await RegisterAdminAsync();
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var token = await App.LinkAsync(a, cookbook);

        await Suspend(admin, a);
        var during = await App.AcceptAsync(b, token);
        await Resume(admin, a);
        var after = await App.AcceptAsync(b, token);

        await Assert.That(during.IsFailed).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
    }

    [Test]
    public async Task The_calendar_feed_of_a_suspended_household_reads_as_missing_until_it_is_resumed()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();
        var secret = await App.TurnOn(sam);

        await Suspend(admin, sam);
        var during = await App.ReadFeed(secret);
        await Resume(admin, sam);
        var after = await App.ReadFeed(secret);

        await Assert.That(during.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
    }

    private async Task<Guid> RegisterAdminAsync() =>
        await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"), "Ana");

    private Task<Result> Suspend(Guid admin, Caller household) =>
        App.Send<Result>(new SuspendHousehold(admin, household.HouseholdId));

    private Task<Result> Resume(Guid admin, Caller household) =>
        App.Send<Result>(new ResumeHousehold(admin, household.HouseholdId));

    private Task<Result<Caller>> Resolve(Guid account, Guid household) =>
        App.Send<Result<Caller>>(new ResolveCaller(account, household));

    /// <summary>Resolves an access token to its caller, as every MCP and API call does.</summary>
    private async Task<Result<Caller>> ResolveTokenAsync(string secret)
    {
        var owner = await App.Send<Result<AccessTokenOwner>>(new ResolveAccessToken(secret));
        return await Resolve(owner.Value.AccountId, owner.Value.HouseholdId);
    }

    private async Task<(
        Result<PublicCookbookPage> Cookbook,
        Result<PublicRecipePage> Recipe,
        Result<Blob> Photo
    )> ReadPublicAsync(string token, Guid recipeId) =>
        (
            await App.Send<Result<PublicCookbookPage>>(new ReadPublicCookbook(token)),
            await App.Send<Result<PublicRecipePage>>(
                new ReadPublicRecipe(token, recipeId, "https://kung.example")
            ),
            await App.Send<Result<Blob>>(
                new ReadPublicRecipePhotoImage(token, recipeId, "320.webp")
            )
        );

    private async Task<AdminHousehold> ListAdminHouseholdsAsync(string name) =>
        (
            await App.Send<Result<AdminHouseholdPage>>(
                new ListAdminHouseholds(name, AdminHouseholdSort.Newest, 1)
            )
        ).Value.Households.Single();

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(
        Guid admin,
        Guid household
    ) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, household, 1)))
            .Value
            .Entries;
}
