using System.Globalization;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Application.Storage;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.Calendar;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Households;

/// <summary>An owner deleting their own household (issue 465).</summary>
public class DeletingOwnHousehold
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private sealed record SharedHousehold(
        RegisteredAccount Ana,
        Caller Cy,
        RegisteredAccount CySignedUp,
        string Name
    );

    [Test]
    public async Task One_The_owner_deletes_the_household_and_Activity_names_them()
    {
        var kitchen = await CreateSharedHouseholdAsync();
        var id = kitchen.Ana.Caller.HouseholdId;
        var recipe = await App.MakeRecipe(kitchen.Ana.Caller, "Omelette");
        var photos = new PhotoWorld(App, kitchen.Ana.Caller, recipe);
        await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));
        await photos.WaitUntilSettledAsync();

        var asked = await DeleteOwnHouseholdAsync(kitchen.Ana, kitchen.Name);
        await WaitUntilHouseholdDeletedAsync(id);

        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(id)).IsEqualTo(0);
        var entry = (
            await App.Send<Result<AdminActionPage>>(new ListAdminActions(null, id, 1))
        ).Value.Entries.Single(e => e.Action == AdminActionKind.HouseholdDeleted);
        await Assert.That(entry.AdminAccountId).IsEqualTo(kitchen.Ana.AccountId);
        await Assert.That(entry.TargetName).IsEqualTo(kitchen.Name);
    }

    [Test]
    public async Task Two_Every_other_member_gets_a_notice_the_owner_gets_none_and_each_dismisses_only_their_own()
    {
        var kitchen = await CreateSharedHouseholdAsync();
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        await ben.JoinAsync(App, kitchen.Ana);

        await DeleteOwnHouseholdAsync(kitchen.Ana, kitchen.Name);

        var cy = (await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId)).Single();
        await Assert.That(cy.HouseholdName).IsEqualTo(kitchen.Name);
        await Assert.That(cy.DeletedBy).IsEqualTo("Ana");
        await Assert.That(cy.DeletedAt).IsEqualTo(Noon);
        await Assert.That(await ListDeletionNoticesAsync(kitchen.Ana.AccountId)).IsEmpty();
        await Assert.That(await ListDeletionNoticesAsync(ben.AccountId)).HasSingleItem();

        await Dismiss(ben.AccountId, cy.Id);
        await Assert
            .That(await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId))
            .HasSingleItem();

        await Dismiss(kitchen.CySignedUp.AccountId, cy.Id);
        await Dismiss(kitchen.CySignedUp.AccountId, cy.Id);
        await Assert.That(await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId)).IsEmpty();
        await Assert.That(await ListDeletionNoticesAsync(ben.AccountId)).HasSingleItem();
    }

    [Test]
    public async Task Two_A_notice_names_the_owners_email_when_they_have_no_display_name()
    {
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var cy = await RegisteredAccount.RegisterAsync(App, "Cy");
        await cy.JoinAsync(App, ana);
        var name = await GetHouseholdNameAsync(ana.Caller);
        await using (var db = await Databases.Open(App.System, Databases.AdminResource))
            await Databases.Run(
                db,
                """UPDATE "Accounts" SET "DisplayName" = '' WHERE "Id" = @id""",
                ("id", ana.AccountId)
            );
        var email = (await App.Send<Result<Account>>(new GetAccount(ana.AccountId))).Value.Email;

        await DeleteOwnHouseholdAsync(ana, name);

        await Assert
            .That((await ListDeletionNoticesAsync(cy.AccountId)).Single().DeletedBy)
            .IsEqualTo(email);
    }

    [Test]
    public async Task Three_A_member_with_no_other_household_starts_a_new_empty_one_at_once()
    {
        var kitchen = await CreateSharedHouseholdAsync();

        await DeleteOwnHouseholdAsync(kitchen.Ana, kitchen.Name);
        var cy = kitchen.CySignedUp.AccountId;

        await Assert.That(await ListHouseholdsAsync(cy)).IsEmpty();
        var started = (
            await App.Send<Result<IReadOnlyList<Household>>>(new StartHouseholdIfNone(cy))
        ).Value.Single();
        await Assert.That(started.Id).IsNotEqualTo(kitchen.Ana.Caller.HouseholdId);
        await Assert
            .That(started.Members.Select(m => (m.AccountId, m.Role)))
            .IsEquivalentTo([(cy, HouseholdRole.Owner)]);
    }

    [Test]
    public async Task A_member_with_another_household_keeps_it_and_starts_none()
    {
        var kitchen = await CreateSharedHouseholdAsync(cyHasAnother: true);

        await DeleteOwnHouseholdAsync(kitchen.Ana, kitchen.Name);
        var cy = kitchen.CySignedUp.AccountId;

        var listed = await ListHouseholdsAsync(cy);
        await Assert
            .That(listed.Select(h => h.Id))
            .IsEquivalentTo([kitchen.CySignedUp.Caller.HouseholdId]);
        var started = (
            await App.Send<Result<IReadOnlyList<Household>>>(new StartHouseholdIfNone(cy))
        ).Value;
        await Assert
            .That(started.Select(h => h.Id))
            .IsEquivalentTo([kitchen.CySignedUp.Caller.HouseholdId]);
    }

    [Test]
    public async Task Four_A_member_who_is_not_an_owner_is_refused_and_sees_no_preview()
    {
        var kitchen = await CreateSharedHouseholdAsync();

        var asked = await DeleteOwnHouseholdAsync(kitchen.Cy, kitchen.Name);
        var preview = await App.Send<Result<HouseholdDeletionPreview>>(
            new GetHouseholdDeletionPreview(kitchen.Cy)
        );

        await Assert.That(asked.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(preview.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(await ListHouseholdsAsync(kitchen.Ana.AccountId)).HasSingleItem();
        await Assert.That(await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId)).IsEmpty();
    }

    [Test]
    public async Task Five_A_name_that_differs_even_only_in_case_is_refused_and_nothing_changes()
    {
        var kitchen = await CreateSharedHouseholdAsync();

        var asked = await DeleteOwnHouseholdAsync(kitchen.Ana, kitchen.Name.ToLowerInvariant());

        await Assert.That(asked.HasError<HouseholdNameMismatch>()).IsTrue();
        await Assert.That(await ListHouseholdsAsync(kitchen.Ana.AccountId)).HasSingleItem();
        await Assert.That(await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId)).IsEmpty();
    }

    [Test]
    public async Task Six_A_sign_in_that_is_not_recent_is_refused_before_anything_else()
    {
        var kitchen = await CreateSharedHouseholdAsync();
        App.Clock.Set(Noon);

        var old = await App.Send<Result>(
            new DeleteOwnHousehold(kitchen.Ana.Caller, kitchen.Name, Noon.AddMinutes(-6))
        );
        var unknown = await App.Send<Result>(new DeleteOwnHousehold(kitchen.Cy, "wrong", null));

        await Assert.That(old.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(unknown.HasError<RecentSignInRequired>()).IsTrue();
        await Assert.That(await ListHouseholdsAsync(kitchen.Ana.AccountId)).HasSingleItem();
        await Assert.That(await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId)).IsEmpty();
    }

    [Test]
    public async Task The_owner_check_comes_before_the_name_check()
    {
        var kitchen = await CreateSharedHouseholdAsync();

        var asked = await DeleteOwnHouseholdAsync(kitchen.Cy, "Nobody");

        await Assert.That(asked.HasError<NotAnOwner>()).IsTrue();
    }

    [Test]
    public async Task Asking_again_for_a_household_already_being_deleted_sends_the_job_and_writes_no_notice()
    {
        var kitchen = await CreateSharedHouseholdAsync();
        await MarkDeletingAsync(kitchen.Ana.Caller.HouseholdId);
        await Assert.That(await ListHouseholdsAsync(kitchen.Ana.AccountId)).IsEmpty();

        var asked = await DeleteOwnHouseholdAsync(kitchen.Ana, kitchen.Name);
        await WaitUntilHouseholdDeletedAsync(kitchen.Ana.Caller.HouseholdId);

        await Assert.That(asked.IsSuccess).IsTrue();
        await Assert.That(await ListDeletionNoticesAsync(kitchen.CySignedUp.AccountId)).IsEmpty();
    }

    [Test]
    public async Task A_household_marked_as_being_deleted_is_left_out_of_the_account_s_households()
    {
        var kitchen = await CreateSharedHouseholdAsync(cyHasAnother: true);
        await MarkDeletingAsync(kitchen.Ana.Caller.HouseholdId);

        await Assert.That(await ListHouseholdsAsync(kitchen.Ana.AccountId)).IsEmpty();
        await Assert.That(await ListHouseholdsAsync(kitchen.CySignedUp.AccountId)).HasSingleItem();
    }

    [Test]
    public async Task The_preview_counts_members_recipes_photos_and_the_bytes_of_the_ledger()
    {
        var kitchen = await CreateSharedHouseholdAsync();
        var recipe = await App.MakeRecipe(kitchen.Ana.Caller, "Omelette");
        var photos = new PhotoWorld(App, kitchen.Ana.Caller, recipe);
        await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));
        await photos.WaitUntilSettledAsync();
        var bytes = (
            await App.Send<StorageUsedSummary>(new GetStorageUsed(kitchen.Ana.Caller))
        ).Bytes;

        var preview = (
            await App.Send<Result<HouseholdDeletionPreview>>(
                new GetHouseholdDeletionPreview(kitchen.Ana.Caller)
            )
        ).Value;

        await Assert
            .That(preview)
            .IsEqualTo(new HouseholdDeletionPreview(kitchen.Name, 2, 1, 1, bytes));
        await Assert.That(bytes).IsGreaterThan(0);
    }

    /// <summary>Seeds Ana's household with Cy joined; Cy's own is removed unless kept.</summary>
    private async Task<SharedHousehold> CreateSharedHouseholdAsync(bool cyHasAnother = false)
    {
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var cy = await RegisteredAccount.RegisterAsync(App, "Cy");
        var caller = await cy.JoinAsync(App, ana);
        if (!cyHasAnother)
        {
            await using var db = await Databases.Open(App.System, Databases.AdminResource);
            await Databases.Run(
                db,
                """DELETE FROM "Households" WHERE "Id" = @id""",
                ("id", cy.Caller.HouseholdId)
            );
        }

        return new SharedHousehold(ana, caller, cy, await GetHouseholdNameAsync(ana.Caller));
    }

    private Task<Result> DeleteOwnHouseholdAsync(RegisteredAccount owner, string name) =>
        DeleteOwnHouseholdAsync(owner.Caller, name);

    private Task<Result> DeleteOwnHouseholdAsync(Caller caller, string name)
    {
        App.Clock.Set(Noon);
        return App.Send<Result>(new DeleteOwnHousehold(caller, name, Noon.AddMinutes(-1)));
    }

    private async Task<string> GetHouseholdNameAsync(Caller household) =>
        (await App.Send<Result<Household>>(new GetHousehold(household))).Value.Name;

    private async Task<IReadOnlyList<HouseholdDeletionNotice>> ListDeletionNoticesAsync(
        Guid account
    ) =>
        (
            await App.Send<Result<IReadOnlyList<HouseholdDeletionNotice>>>(
                new ListHouseholdDeletionNotices(account)
            )
        ).Value;

    private Task Dismiss(Guid account, Guid notice) =>
        App.Send<Result>(new DismissHouseholdDeletionNotice(account, notice));

    private async Task<IReadOnlyList<Household>> ListHouseholdsAsync(Guid account) =>
        (await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(account))).Value;

    private async Task MarkDeletingAsync(Guid householdId)
    {
        await using var db = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            db,
            """UPDATE "Households" SET "SuspendedAt" = now(), "DeletingAt" = now() WHERE "Id" = @id""",
            ("id", householdId)
        );
    }

    private Task WaitUntilHouseholdDeletedAsync(Guid householdId) =>
        Eventually.MustHoldAsync(
            async () =>
            {
                await using var db = await Databases.Open(App.System, Databases.AdminResource);
                return await Databases.QueryScalarAsync<long>(
                        db,
                        """SELECT count(*) FROM "Households" WHERE "Id" = @id""",
                        ("id", householdId)
                    ) == 0;
            },
            "the household to be deleted",
            60
        );
}
