using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Domain.Admin;
using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Storage;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Reading one household by id for an admin.</summary>
public class ReadingOneAdminHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_suspended_household_and_then_one_being_deleted_is_read_by_id_as_the_list_shows_it()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var token = Guid.NewGuid().ToString("N");
        var ben = await RegisteredAccount.RegisterAsync(App, $"Ben {token}");
        var id = ben.Caller.HouseholdId;
        await App.Send<Result>(new SetHouseholdModelBudget(admin, id, 3m));
        await App.Send<Result>(new SetHouseholdStorageQuota(admin, id, 1));
        await App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                id,
                new Blob(new byte[1_000], "application/octet-stream"),
                BlobKind.Photo
            )
        );
        await App.Send<Result>(new SuspendHousehold(admin, id));

        var suspended = await ReadAsync(id);
        var listed = (
            await App.Send<Result<AdminHouseholdPage>>(
                new ListAdminHouseholds(token, AdminHouseholdSort.Newest, 1)
            )
        ).Value.Households.Single();
        await MarkDeletingAsync(id);
        var deleting = await ReadAsync(id);

        await Assert.That(suspended.Value.OwnerEmails).IsEquivalentTo(listed.OwnerEmails);
        await Assert
            .That(suspended.Value with { OwnerEmails = listed.OwnerEmails })
            .IsEqualTo(listed);
        await Assert.That(listed.StorageUsedBytes).IsEqualTo(1_000);
        await Assert.That(deleting.Value.Deleting).IsTrue();
    }

    [Test]
    public async Task An_unknown_id_is_no_such_household()
    {
        var read = await ReadAsync(Guid.NewGuid());

        await Assert.That(read.Errors.Single()).IsTypeOf<NoSuchHousehold>();
    }

    private Task<Result<AdminHousehold>> ReadAsync(Guid id) =>
        App.Send<Result<AdminHousehold>>(new GetAdminHousehold(id));

    private async Task MarkDeletingAsync(Guid householdId)
    {
        await using var admin = await Databases.Open(App.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """UPDATE "Households" SET "DeletingAt" = now() WHERE "Id" = @id""",
            ("id", householdId)
        );
    }
}
