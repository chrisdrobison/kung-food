using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Households;
using KungFood.Application.Menus;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Menus;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Admin;

/// <summary>An admin deleting a household; scenario numbers are issue 461.</summary>
public class DeletingAHousehold
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private sealed record HouseholdWithEverything(
        RegisteredAccount Sam,
        RegisteredAccount Alex,
        string Name,
        RegisteredAccount Elsewhere,
        RegisteredAccount Neighbour,
        Guid CopyId,
        Guid CopiedCookbookId,
        Guid CopiedRecipeId,
        long Bytes
    );

    [Test]
    public async Task One_A_household_that_is_not_suspended_is_refused_and_nothing_changes()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);

        var result = await Delete(admin, sam.Caller, name);

        await Assert.That(result.HasError<HouseholdNotSuspended>()).IsTrue();
        await Assert.That(await ListAdminHouseholdsAsync(name)).HasSingleItem();
        await Assert.That((await ListAdminHouseholdsAsync(name)).Single().Deleting).IsFalse();
        await Assert.That(await ListAdminActionsAsync(admin, sam.Caller.HouseholdId)).IsEmpty();
    }

    [Test]
    public async Task Two_A_name_that_differs_even_only_in_case_is_refused()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        await Suspend(admin, sam.Caller);

        var result = await Delete(admin, sam.Caller, name.ToUpperInvariant());

        await Assert.That(result.HasError<HouseholdNameMismatch>()).IsTrue();
        await Assert.That((await ListAdminHouseholdsAsync(name)).Single().Deleting).IsFalse();
    }

    [Test]
    public async Task Three_A_sign_in_older_than_five_minutes_is_refused_before_anything_else()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        await Suspend(admin, sam.Caller);
        App.Clock.Set(Noon);

        var old = await App.Send<Result>(
            new DeleteSuspendedHousehold(admin, sam.Caller.HouseholdId, name, Noon.AddMinutes(-6))
        );
        var unknown = await App.Send<Result>(
            new DeleteSuspendedHousehold(admin, sam.Caller.HouseholdId, name, null)
        );

        await Assert.That(old.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(unknown.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That((await ListAdminHouseholdsAsync(name)).Single().Deleting).IsFalse();
    }

    [Test]
    public async Task An_unknown_household_is_refused_as_no_such_household()
    {
        var admin = await RegisterAdminAsync();
        App.Clock.Set(Noon);

        var result = await App.Send<Result>(
            new DeleteSuspendedHousehold(admin, Guid.NewGuid(), "Nobody", Noon)
        );

        await Assert.That(result.HasError<NoSuchHousehold>()).IsTrue();
    }

    [Test]
    public async Task Four_The_household_and_what_only_it_held_are_gone_and_what_others_kept_remains()
    {
        var admin = await RegisterAdminAsync();
        var world = await CreateWorldAsync(admin);
        var id = world.Sam.Caller.HouseholdId;

        var asked = await Delete(admin, world.Sam.Caller, world.Name);
        await WaitUntilHouseholdDeletedAsync(id);

        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(await CountHouseholdRowsAsync(id)).IsEqualTo(0);
        await Assert.That(App.Blobs.CountHeldBlobs(id)).IsEqualTo(0);
        await Assert.That(await CountSharesAsync(id)).IsEqualTo(0);
        await Assert
            .That((await GetAccountsAsync(world.Sam, world.Alex)).All(a => a is not null))
            .IsTrue();

        var copy = await App.Send<Result<Recipe>>(
            new GetRecipe(world.Elsewhere.Caller, world.CopyId)
        );
        await Assert.That(copy.IsSuccess).IsTrue();
        await Assert.That(copy.Value.CopiedFrom).IsNotNull();
        var original = await App.Send<Result<Recipe>>(
            new GetSharedRecipe(
                world.Elsewhere.Caller,
                world.CopiedCookbookId,
                world.CopiedRecipeId
            )
        );
        await Assert.That(original.IsFailed).IsTrue();

        var entry = (await ListAdminActionsAsync(admin, id)).Single();
        await Assert.That(entry.Action).IsEqualTo(AdminActionKind.HouseholdDeleted);
        await Assert.That(entry.TargetKind).IsEqualTo(AdminTargetKind.Household);
        await Assert.That(entry.TargetName).IsEqualTo(world.Name);
        await Assert.That(entry.AdminAccountId).IsEqualTo(admin);
        await Assert
            .That(entry.Details)
            .IsEqualTo(
                $"2 members, {world.Bytes.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} bytes freed"
            );
        await Assert.That(world.Bytes).IsGreaterThan(0);
    }

    [Test]
    public async Task Four_A_household_with_one_member_records_the_member_in_the_singular()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        await Suspend(admin, sam.Caller);

        await Delete(admin, sam.Caller, name);
        await WaitUntilHouseholdDeletedAsync(sam.Caller.HouseholdId);

        await Assert
            .That((await ListAdminActionsAsync(admin, sam.Caller.HouseholdId)).Single().Details)
            .IsEqualTo("1 member, 0 bytes freed");
    }

    [Test]
    public async Task Four_The_connections_members_made_in_the_household_end_and_their_others_stay()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        var elsewhere = await RegisteredAccount.RegisterAsync(App, "Elsewhere");
        var inHousehold = await InsertOAuthGrantAsync(sam.AccountId, sam.Caller.HouseholdId);
        var inAnother = await InsertOAuthGrantAsync(sam.AccountId, elsewhere.Caller.HouseholdId);
        await Suspend(admin, sam.Caller);

        await Delete(admin, sam.Caller, name);
        await WaitUntilHouseholdDeletedAsync(sam.Caller.HouseholdId);

        await Assert.That(await GetGrantStatusAsync(inHousehold)).IsEqualTo("revoked");
        await Assert.That(await GetGrantStatusAsync(inAnother)).IsEqualTo("valid");
    }

    [Test]
    public async Task Five_The_job_finishes_after_the_blobs_were_removed_but_the_rows_were_not()
    {
        var admin = await RegisterAdminAsync();
        var world = await CreateWorldAsync(admin);
        var id = world.Sam.Caller.HouseholdId;
        await MarkDeletingAsync(id);
        await App.UsePortAsync<IBlobStore, int>(async blobs =>
        {
            await blobs.RemoveAllAsync(id);
            return 0;
        });

        await App.Send(new PurgeHousehold(id, admin));

        await Assert.That(await CountHouseholdRowsAsync(id)).IsEqualTo(0);
        await Assert
            .That((await ListAdminActionsAsync(admin, id)).Single().Details)
            .IsEqualTo(
                $"2 members, {world.Bytes.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} bytes freed"
            );
    }

    [Test]
    public async Task The_job_leaves_a_household_that_is_not_marked_as_being_deleted()
    {
        var admin = await RegisterAdminAsync();
        var world = await CreateWorldAsync(admin);
        var id = world.Sam.Caller.HouseholdId;
        var blobs = App.Blobs.CountHeldBlobs(id);

        await App.Send(new PurgeHousehold(id, admin));

        await Assert.That(await CountAsync("Households", "Id", id)).IsEqualTo(1);
        await Assert.That(App.Blobs.CountHeldBlobs(id)).IsEqualTo(blobs);
        await Assert.That(blobs).IsGreaterThan(0);
        await Assert.That(await ListAdminActionsAsync(admin, id)).IsEmpty();
    }

    [Test]
    public async Task Five_A_job_run_again_for_a_household_that_is_gone_succeeds_and_records_nothing_more()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        await Suspend(admin, sam.Caller);
        await Delete(admin, sam.Caller, name);
        await WaitUntilHouseholdDeletedAsync(sam.Caller.HouseholdId);

        await App.Send(new PurgeHousehold(sam.Caller.HouseholdId, admin));

        await Assert
            .That(await ListAdminActionsAsync(admin, sam.Caller.HouseholdId))
            .HasSingleItem();
    }

    [Test]
    public async Task Five_Asking_again_for_a_household_being_deleted_sends_the_job_again_and_records_it_once()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        await Suspend(admin, sam.Caller);

        await Task.WhenAll(Delete(admin, sam.Caller, name), Delete(admin, sam.Caller, name));
        await WaitUntilHouseholdDeletedAsync(sam.Caller.HouseholdId);
        var late = await Delete(admin, sam.Caller, name);

        await Assert.That(late.HasError<NoSuchHousehold>()).IsTrue();
        await Assert
            .That(await ListAdminActionsAsync(admin, sam.Caller.HouseholdId))
            .HasSingleItem();
    }

    [Test]
    public async Task Six_A_household_being_deleted_cannot_be_resumed_or_suspended_again()
    {
        var admin = await RegisterAdminAsync();
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var name = await GetHouseholdNameAsync(sam.Caller);
        await Suspend(admin, sam.Caller);
        await MarkDeletingAsync(sam.Caller.HouseholdId);

        var resumed = await App.Send<Result>(new ResumeHousehold(admin, sam.Caller.HouseholdId));
        var suspended = await App.Send<Result>(new SuspendHousehold(admin, sam.Caller.HouseholdId));

        await Assert.That(resumed.HasError<NoSuchHousehold>()).IsTrue();
        await Assert.That(suspended.HasError<NoSuchHousehold>()).IsTrue();
        var row = (await ListAdminHouseholdsAsync(name)).Single();
        await Assert.That(row.Deleting).IsTrue();
        await Assert.That(row.Suspended).IsTrue();
    }

    private async Task<HouseholdWithEverything> CreateWorldAsync(Guid admin)
    {
        var sam = await RegisteredAccount.RegisterAsync(App, CreateUniqueName("Sam"));
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        await alex.JoinAsync(App, sam);
        var elsewhere = await RegisteredAccount.RegisterAsync(App, "Elsewhere");
        var neighbour = await RegisteredAccount.RegisterAsync(App, "Neighbour");

        var recipe = await App.MakeRecipe(sam.Caller, "Omelette");
        var menu = await App.Send<Result<MenuView>>(
            new CreateMenu(
                sam.Caller,
                "Sunday lunch",
                new DateOnly(2026, 12, 27),
                new TimeOnly(13, 0)
            )
        );
        await App.Send<Result<MenuView>>(
            new AddMenuDish(sam.Caller, menu.Value.Menu.Id, recipe.Id, null, null)
        );
        var photos = new PhotoWorld(App, sam.Caller, recipe);
        await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));
        await photos.WaitUntilSettledAsync();

        var toElsewhere = await App.ShareCookbookAsync(
            sam.Caller,
            elsewhere.Caller,
            "Weeknights",
            "Pie"
        );
        var shared = (await App.OpenCookbookAsync(sam.Caller, toElsewhere)).Recipes.Single();
        var copy = (
            await App.Send<Result<Recipe>>(
                new SaveCopyOfSharedRecipe(elsewhere.Caller, toElsewhere.Id, shared.Id)
            )
        ).Value;
        await App.ShareCookbookAsync(neighbour.Caller, sam.Caller, "Soups", "Broth");

        await Suspend(admin, sam.Caller);
        var bytes = (await App.Send<StorageUsedSummary>(new GetStorageUsed(sam.Caller))).Bytes;
        return new HouseholdWithEverything(
            sam,
            alex,
            await GetHouseholdNameAsync(sam.Caller),
            elsewhere,
            neighbour,
            copy.Id,
            toElsewhere.Id,
            shared.Id,
            bytes
        );
    }

    private static string CreateUniqueName(string name) => $"{name} {Guid.NewGuid():N}";

    private async Task<Guid> RegisterAdminAsync() =>
        await App.RegisterAccountAsync(AccountScenes.CreateEmail("ana"), "Ana");

    private async Task<string> GetHouseholdNameAsync(Caller household) =>
        (await App.Send<Result<Household>>(new GetHousehold(household))).Value.Name;

    private Task<Result> Suspend(Guid admin, Caller household) =>
        App.Send<Result>(new SuspendHousehold(admin, household.HouseholdId));

    private Task<Result> Delete(Guid admin, Caller household, string name)
    {
        App.Clock.Set(Noon);
        return App.Send<Result>(
            new DeleteSuspendedHousehold(admin, household.HouseholdId, name, Noon.AddMinutes(-1))
        );
    }

    private Task WaitUntilHouseholdDeletedAsync(Guid householdId) =>
        Eventually.MustHoldAsync(
            async () => await CountAsync("Households", "Id", householdId) == 0,
            "the household to be deleted",
            60
        );

    private async Task<long> CountHouseholdRowsAsync(Guid householdId)
    {
        long rows = await CountAsync("Households", "Id", householdId);
        foreach (
            var table in new[]
            {
                "Recipes",
                "RecipePhotos",
                "Cookbooks",
                "StoredBlobs",
                "HouseholdMembers",
                "Eaters",
                "Menus",
                "MenuDishes",
            }
        )
            rows += await CountAsync(table, "HouseholdId", householdId);
        return rows;
    }

    private async Task<long> CountAsync(string table, string column, Guid id)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<long>(
            db,
            $"""SELECT count(*) FROM "{table}" WHERE "{column}" = @id""",
            ("id", id)
        );
    }

    private async Task<long> CountSharesAsync(Guid householdId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<long>(
            db,
            """SELECT count(*) FROM "CookbookShares" WHERE "HouseholdId" = @id OR "SharedWithHouseholdId" = @id""",
            ("id", householdId)
        );
    }

    private async Task<Account?[]> GetAccountsAsync(params RegisteredAccount[] who) =>
        [
            .. await Task.WhenAll(
                who.Select(async w =>
                    (await App.Send<Result<Account>>(new GetAccount(w.AccountId))).ValueOrDefault
                )
            ),
        ];

    private async Task<Guid> InsertOAuthGrantAsync(Guid accountId, Guid householdId)
    {
        var id = Guid.NewGuid();
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """
            INSERT INTO "OAuthGrants" ("Id", "ConcurrencyToken", "CreationDate", "Properties", "Status", "Subject", "Type")
            VALUES (@id, 'test', now(), @properties, 'valid', @subject, 'permanent')
            """,
            ("id", id),
            (
                "properties",
                $$"""{"kungfood:household":"{{householdId}}","kungfood:permissions":1}"""
            ),
            ("subject", accountId.ToString())
        );
        return id;
    }

    private async Task<string> GetGrantStatusAsync(Guid id)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        return await Databases.QueryScalarAsync<string>(
            db,
            """SELECT "Status" FROM "OAuthGrants" WHERE "Id" = @id""",
            ("id", id)
        );
    }

    private async Task MarkDeletingAsync(Guid householdId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """UPDATE "Households" SET "DeletingAt" = now() WHERE "Id" = @id""",
            ("id", householdId)
        );
    }

    private async Task<IReadOnlyList<AdminHousehold>> ListAdminHouseholdsAsync(string name) =>
        (
            await App.Send<Result<AdminHouseholdPage>>(
                new ListAdminHouseholds(name, AdminHouseholdSort.Newest, 1)
            )
        )
            .Value
            .Households;

    /// <summary>Lists the recorded actions for a household, including its suspension.</summary>
    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(
        Guid admin,
        Guid household
    ) =>
        [
            .. (
                await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, household, 1))
            ).Value.Entries.Where(e => e.Action == AdminActionKind.HouseholdDeleted),
        ];
}
