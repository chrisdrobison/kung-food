using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Models;
using KungFood.Application.Storage;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Setting default and household storage quotas.</summary>
[NotInParallel]
public class SettingStorageQuotas
{
    private const long Mb = 1_048_576;

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Before(Test)]
    [After(Test)]
    public async Task ForgetTheSavedDefaults()
    {
        await App.ClearSavedStorageQuotaAsync();
        await App.ClearSavedModelBudgetAsync();
    }

    [Test]
    public async Task With_nothing_saved_each_household_has_the_configured_gigabyte()
    {
        var sam = await App.CreateHouseholdAsync();

        await Assert.That((await GetStorageUsedAsync(sam)).QuotaBytes).IsEqualTo(1024 * Mb);
        await Assert.That((await GetServerSettingsAsync()).StorageQuotaMb).IsEqualTo(1024);
    }

    [Test]
    public async Task A_saved_default_is_every_quota_without_its_own_on_the_next_ask_and_is_recorded()
    {
        var admin = await RegisterAdminAsync();
        var plain = await App.CreateHouseholdAsync();
        var own = await App.CreateHouseholdAsync();
        await SetHouseholdAsync(admin.Id, own, 5);

        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, 512, null));

        await Assert.That((await GetServerSettingsAsync()).StorageQuotaMb).IsEqualTo(512);
        await Assert.That((await GetStorageUsedAsync(plain)).QuotaBytes).IsEqualTo(512 * Mb);
        await Assert.That((await GetStorageUsedAsync(own)).QuotaBytes).IsEqualTo(5 * Mb);
        var entry = (await ListAdminActionsAsync(admin.Id)).Single(e =>
            e.Action == AdminActionKind.StorageQuotaDefaultSet
        );
        await Assert.That(entry.TargetKind).IsEqualTo(AdminTargetKind.Server);
        await Assert.That(entry.TargetId).IsEqualTo(Guid.Empty);
        await Assert.That(entry.TargetName).IsEqualTo("Storage quota");
        await Assert.That(entry.Details).IsEqualTo("512 MB");
    }

    [Test]
    public async Task A_default_of_no_limit_is_saved_and_recorded_and_leaves_households_without_a_limit()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();

        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, null, null));

        await Assert.That((await GetServerSettingsAsync()).StorageQuotaMb).IsNull();
        await Assert.That((await GetStorageUsedAsync(sam)).QuotaBytes).IsNull();
        var entry = (await ListAdminActionsAsync(admin.Id)).Single();
        await Assert.That(entry.Action).IsEqualTo(AdminActionKind.StorageQuotaDefaultSet);
        await Assert.That(entry.Details).IsEqualTo("No limit");
    }

    [Test]
    public async Task Saving_the_default_already_saved_succeeds_and_records_nothing()
    {
        var admin = await RegisterAdminAsync();

        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, 512, null));
        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, 512, null));
        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, null, null));
        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, null, null));

        await Assert.That((await ListAdminActionsAsync(admin.Id)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_household_has_its_own_quota_or_no_limit_and_each_is_recorded_with_the_household_and_the_amount()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();

        await SetHouseholdAsync(admin.Id, sam, 2048);
        var set = await GetStorageUsedAsync(sam);
        await App.Send<Result>(new SetHouseholdStorageQuota(admin.Id, sam.HouseholdId, null));
        var unlimited = await GetStorageUsedAsync(sam);

        await Assert.That(set.QuotaBytes).IsEqualTo(2048 * Mb);
        await Assert.That(unlimited.QuotaBytes).IsNull();
        var entries = (await ListAdminActionsAsync(admin.Id))
            .Where(e => e.Action == AdminActionKind.HouseholdStorageQuotaSet)
            .ToList();
        await Assert
            .That(entries.Select(e => e.Details ?? ""))
            .IsEquivalentTo(["No limit", "2048 MB"], CollectionOrdering.Any);
        await Assert.That(entries.All(e => e.TargetId == sam.HouseholdId)).IsTrue();
        await Assert.That(entries.All(e => e.TargetKind == AdminTargetKind.Household)).IsTrue();
        await Assert.That(entries.All(e => e.TargetName.Length > 0)).IsTrue();
    }

    [Test]
    public async Task Clearing_a_household_quota_returns_it_to_the_default_and_is_recorded_with_no_details()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();
        await SetHouseholdAsync(admin.Id, sam, 5);

        await App.Send<Result>(new ClearHouseholdStorageQuota(admin.Id, sam.HouseholdId));

        await Assert.That((await GetStorageUsedAsync(sam)).QuotaBytes).IsEqualTo(1024 * Mb);
        var cleared = (await ListAdminActionsAsync(admin.Id)).Single(e =>
            e.Action == AdminActionKind.HouseholdStorageQuotaCleared
        );
        await Assert.That(cleared.TargetId).IsEqualTo(sam.HouseholdId);
        await Assert.That(cleared.Details).IsNull();
    }

    [Test]
    public async Task Saving_what_a_household_already_has_or_clearing_what_it_does_not_have_succeeds_and_records_nothing()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();

        var cleared = await App.Send<Result>(
            new ClearHouseholdStorageQuota(admin.Id, sam.HouseholdId)
        );
        await SetHouseholdAsync(admin.Id, sam, 5);
        var same = await App.Send<Result>(
            new SetHouseholdStorageQuota(admin.Id, sam.HouseholdId, 5)
        );

        await Assert.That(cleared.IsSuccess).IsTrue();
        await Assert.That(same.IsSuccess).IsTrue();
        await Assert.That((await ListAdminActionsAsync(admin.Id)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_unknown_household_is_refused_and_nothing_is_recorded()
    {
        var admin = await RegisterAdminAsync();

        var set = await App.Send<Result>(new SetHouseholdStorageQuota(admin.Id, Guid.NewGuid(), 5));
        var cleared = await App.Send<Result>(
            new ClearHouseholdStorageQuota(admin.Id, Guid.NewGuid())
        );

        await Assert.That(set.Errors.Single()).IsTypeOf<NoSuchHousehold>();
        await Assert.That(cleared.Errors.Single()).IsTypeOf<NoSuchHousehold>();
        await Assert.That(await ListAdminActionsAsync(admin.Id)).IsEmpty();
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(1_048_577)]
    public async Task An_amount_that_is_not_a_quota_is_refused_for_the_default_and_for_a_household_and_nothing_is_recorded(
        int mb
    )
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();

        var asDefault = await App.Send<Result>(new SetServerSettings(admin.Id, 1m, mb, null));
        var asOwn = await App.Send<Result>(
            new SetHouseholdStorageQuota(admin.Id, sam.HouseholdId, mb)
        );

        await Assert.That(asDefault.Errors.Single()).IsTypeOf<StorageQuotaInvalid>();
        await Assert.That(asOwn.Errors.Single()).IsTypeOf<StorageQuotaInvalid>();
        await Assert.That(await ListAdminActionsAsync(admin.Id)).IsEmpty();
        await Assert.That((await GetStorageUsedAsync(sam)).QuotaBytes).IsEqualTo(1024 * Mb);
    }

    [Test]
    public async Task The_whole_page_is_checked_before_anything_is_saved_and_each_setting_is_recorded_only_when_it_changed()
    {
        var admin = await RegisterAdminAsync();

        var refused = await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 0, null));
        var saved = await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 512, null));
        var again = await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 256, null));

        await Assert.That(refused.Errors.Single()).IsTypeOf<StorageQuotaInvalid>();
        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert
            .That((await ListAdminActionsAsync(admin.Id)).Select(e => e.Action))
            .IsEquivalentTo(
                [AdminActionKind.StorageQuotaDefaultSet, AdminActionKind.StorageQuotaDefaultSet],
                CollectionOrdering.Any
            );
        await Assert.That((await GetServerSettingsAsync()).StorageQuotaMb).IsEqualTo(256);
    }

    private async Task<(Guid Id, string Email)> RegisterAdminAsync()
    {
        var email = AccountScenes.CreateEmail("ana");
        return (await App.RegisterAccountAsync(email, "Ana"), email);
    }

    private Task SetHouseholdAsync(Guid admin, Caller household, int mb) =>
        App.Send<Result>(new SetHouseholdStorageQuota(admin, household.HouseholdId, mb));

    private Task<StorageUsedSummary> GetStorageUsedAsync(Caller caller) =>
        App.Send<StorageUsedSummary>(new GetStorageUsed(caller));

    private async Task<ServerSettingsSummary> GetServerSettingsAsync() =>
        (await App.Send<Result<ServerSettingsSummary>>(new GetServerSettings())).Value;

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value.Entries.Where(e => e.Action != AdminActionKind.ModelBudgetDefaultSet)
            .ToList();
}
