using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Models;
using KungFood.Domain.Admin;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Admin;

/// <summary>The server-wide counts on the admin overview.</summary>
[NotInParallel]
public class ReadingTheAdminOverview
{
    public sealed record Proposal(string Title);

    private static readonly DateTimeOffset Noon = new(2031, 3, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [After(Test)]
    public async Task ReopenSignUpsAsync()
    {
        await App.SetSignUpModeAsync(SignUpMode.Open);
        await App.ClearSavedModelCeilingAsync();
    }

    [Test]
    public async Task The_model_ceiling_is_the_saved_one_and_none_when_it_was_never_saved()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var before = await GetOverviewAsync();

        await App.Send<Result>(new SetServerSettings(admin, 1m, null, 20m));
        var after = await GetOverviewAsync();

        await Assert.That(before.ModelCeilingUsd).IsNull();
        await Assert.That(after.ModelCeilingUsd).IsEqualTo(20m);
    }

    [Test]
    public async Task The_spend_is_every_households_calls_this_month_and_not_last_months()
    {
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        App.Clock.Set(Noon);
        var before = await GetOverviewAsync();
        App.Clock.Set(new DateTimeOffset(2031, 2, 27, 9, 0, 0, TimeSpan.Zero));
        await SpendAsync(ana.Caller, 5m);
        App.Clock.Set(Noon);
        await SpendAsync(ana.Caller, 1m);
        await SpendAsync(ben.Caller, 2m);

        var overview = await GetOverviewAsync();

        await Assert.That(overview.SpendUsd - before.SpendUsd).IsEqualTo(3m);
        await Assert
            .That(overview.SpendMonthStart)
            .IsEqualTo(new DateTimeOffset(2031, 3, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Test]
    public async Task The_storage_check_is_the_latest_reconcile_with_what_it_found()
    {
        await ForgetChecksAsync();
        await KeepAsync(CreateStorageCheck(StorageCheckKind.Reconcile, Noon.AddDays(-1), 9, 3));
        await KeepAsync(CreateStorageCheck(StorageCheckKind.Reconcile, Noon, 4, 0));

        var overview = await GetOverviewAsync();

        var check = overview.LatestStorageCheck!;
        await Assert.That(check.Kind).IsEqualTo(StorageCheckKind.Reconcile);
        await Assert.That(check.RanAt).IsEqualTo(Noon);
        await Assert.That(check.UnrecordedCount).IsEqualTo(4);
        await Assert.That(check.UnrecordedBytes).IsEqualTo(12_582_912);
        await Assert.That(check.MissingCount).IsEqualTo(0);
    }

    [Test]
    public async Task A_backfill_after_a_clean_reconcile_is_not_a_check()
    {
        await ForgetChecksAsync();
        await KeepAsync(CreateStorageCheck(StorageCheckKind.Reconcile, Noon, 0, 0));
        await KeepAsync(CreateStorageCheck(StorageCheckKind.Backfill, Noon.AddHours(2), 7, 7));

        var check = (await GetOverviewAsync()).LatestStorageCheck!;

        await Assert.That(check.RanAt).IsEqualTo(Noon);
        await Assert.That(check.UnrecordedCount).IsEqualTo(0);
        await Assert.That(check.MissingCount).IsEqualTo(0);
    }

    [Test]
    public async Task With_no_reconcile_there_is_no_storage_check()
    {
        await ForgetChecksAsync();
        await KeepAsync(CreateStorageCheck(StorageCheckKind.Backfill, Noon, 1, 1));

        await Assert.That((await GetOverviewAsync()).LatestStorageCheck).IsNull();
    }

    [Test]
    public async Task Accounts_and_households_are_counted_with_the_disabled_suspended_and_being_deleted_apart()
    {
        await App.RemoveAllAdminsAsync();
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        await App.MakeAdminAsync(admin);
        var before = await GetOverviewAsync();
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var cy = await RegisteredAccount.RegisterAsync(App, "Cy");
        await App.Send<Result>(new DisableAccount(admin, ben.AccountId));
        await App.Send<Result>(new SuspendHousehold(admin, cy.Caller.HouseholdId));
        var going = await RegisteredAccount.RegisterAsync(App, "Dee");
        await MarkDeletingAsync(going.Caller.HouseholdId);

        var after = await GetOverviewAsync();

        await Assert.That(after.InstanceAdmins).IsEqualTo(1);
        await Assert.That(after.Accounts - before.Accounts).IsEqualTo(3);
        await Assert.That(after.DisabledAccounts - before.DisabledAccounts).IsEqualTo(1);
        await Assert.That(after.Households - before.Households).IsEqualTo(2);
        await Assert.That(after.SuspendedHouseholds - before.SuspendedHouseholds).IsEqualTo(1);
    }

    [Test]
    public async Task Sign_ups_show_the_mode_and_the_invites_open_now_and_not_revoked_or_expired_ones()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        App.Clock.Set(Noon);
        await MakeInviteAsync(admin);
        App.Clock.Set(Noon.AddDays(30));
        var before = await GetOverviewAsync();
        await MakeInviteAsync(admin);
        await MakeInviteAsync(admin);
        var revoked = await MakeInviteAsync(admin);
        await App.Send<Result>(new RevokeSignUpInvite(admin, revoked.Id));
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);

        var after = await GetOverviewAsync();

        await Assert.That(before.SignUpMode).IsEqualTo(SignUpMode.Open);
        await Assert.That(after.SignUpMode).IsEqualTo(SignUpMode.InviteOnly);
        await Assert.That(after.OpenSignUpInvites - before.OpenSignUpInvites).IsEqualTo(2);
    }

    [Test]
    public async Task Storage_used_is_the_exact_sum_of_every_households_ledger()
    {
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        var before = await GetOverviewAsync();
        await StoreAsync(ana.Caller, 1_000);
        await StoreAsync(ben.Caller, 2_000);

        var after = await GetOverviewAsync();

        await Assert.That(after.StorageUsedBytes - before.StorageUsedBytes).IsEqualTo(3_000);
    }

    [Test]
    public async Task Households_are_judged_by_their_own_budget_and_quota_and_one_being_deleted_is_left_out()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        App.Clock.Set(Noon);
        // "!" sorts ahead of the households other tests leave, inside the ten that are answered.
        var roomy = await RegisteredAccount.RegisterAsync(App, "!Roomy");
        var tight = await RegisteredAccount.RegisterAsync(App, "!Tight");
        var full = await RegisteredAccount.RegisterAsync(App, "!Full");
        var going = await RegisteredAccount.RegisterAsync(App, "!Going");
        await App.Send<Result>(new SetHouseholdModelBudget(admin, roomy.Caller.HouseholdId, 5m));
        await App.Send<Result>(new SetHouseholdModelBudget(admin, tight.Caller.HouseholdId, 0.5m));
        await App.Send<Result>(new SetHouseholdStorageQuota(admin, full.Caller.HouseholdId, 1));
        await SpendAsync(roomy.Caller, 1.5m);
        await SpendAsync(tight.Caller, 0.5m);
        await SpendAsync(going.Caller, 1m);
        await StoreAsync(full.Caller, 1_048_576);
        await MarkDeletingAsync(going.Caller.HouseholdId);

        var listed = (await GetOverviewAsync()).HouseholdsToCheck.Households.ToDictionary(h =>
            h.Id
        );

        var spent = listed[tight.Caller.HouseholdId];
        await Assert.That(spent.SpentUsd).IsEqualTo(0.5m);
        await Assert.That(spent.BudgetUsd).IsEqualTo(0.5m);
        await Assert.That(spent.BudgetUse).IsEqualTo(LimitUse.Reached);
        var stored = listed[full.Caller.HouseholdId];
        await Assert.That(stored.StorageUsedBytes).IsEqualTo(1_048_576);
        await Assert.That(stored.StorageQuotaBytes).IsEqualTo(1_048_576);
        await Assert.That(stored.StorageUse).IsEqualTo(LimitUse.Reached);
        await Assert.That(listed.Keys).DoesNotContain(roomy.Caller.HouseholdId);
        await Assert.That(listed.Keys).DoesNotContain(going.Caller.HouseholdId);
    }

    private async Task<AdminOverviewSummary> GetOverviewAsync() =>
        (await App.Send<Result<AdminOverviewSummary>>(new GetAdminOverview())).Value;

    private static StorageCheck CreateStorageCheck(
        StorageCheckKind kind,
        DateTimeOffset at,
        int unrecorded,
        int rowsAdded
    ) =>
        new(
            kind,
            at,
            ObjectsListed: 100,
            RowsAdded: rowsAdded,
            UnrecordedCount: unrecorded,
            UnrecordedBytes: unrecorded * 3_145_728L,
            MissingCount: 0,
            MissingBytes: 0
        );

    private Task<bool> KeepAsync(StorageCheck check) =>
        App.UsePortAsync<IStorageCheckRepository, bool>(async checks =>
        {
            await checks.AddAsync(check);
            return true;
        });

    private async Task ForgetChecksAsync()
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(admin, """DELETE FROM "StorageChecks" """);
    }

    private async Task MarkDeletingAsync(Guid householdId)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """UPDATE "Households" SET "DeletingAt" = now() WHERE "Id" = @id""",
            ("id", householdId)
        );
    }

    private Task StoreAsync(Caller caller, int bytes) =>
        App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                caller.HouseholdId,
                new Blob(new byte[bytes], "application/octet-stream"),
                BlobKind.Photo
            )
        );

    private async Task<CreateSignUpInviteResult> MakeInviteAsync(Guid admin) =>
        (
            await App.Send<Result<CreateSignUpInviteResult>>(
                new CreateSignUpInvite(admin, null, false, "https://kitchen.test/register")
            )
        ).Value;

    private async Task SpendAsync(Caller caller, decimal usd)
    {
        var ask = $"Mix flour {Guid.NewGuid():N}";
        App.Models.Answer(
            ModelAsk.Mentioning(ask),
            new Proposal("A"),
            new ModelUsage("a-model", (long)(usd * 1_000_000m), 0, new ModelPrice(1m, 0m))
        );
        await App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                ask
            )
        );
    }
}
