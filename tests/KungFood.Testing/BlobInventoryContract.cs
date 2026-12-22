using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>What every <see cref="IBlobInventory"/> does over what its <see cref="IBlobStore"/> keeps. The real adapter inherits it.</summary>
public abstract class BlobInventoryContract
{
    protected abstract IBlobStore CreateStore();

    protected abstract IBlobInventory CreateInventory();

    private static Blob CreateBlob(int bytes) => new(new byte[bytes], "application/octet-stream");

    [Test]
    public async Task A_stored_blob_is_listed_under_its_household_with_its_exact_size()
    {
        var household = Guid.NewGuid();
        var id = await CreateStore().StoreAsync(household, CreateBlob(1234));

        var listed = await CreateInventory().ListAsync();

        var mine = listed.Where(b => b.HouseholdId == household).ToList();
        await Assert.That(mine).Count().IsEqualTo(1);
        await Assert.That(mine[0].Blob).IsEqualTo(id);
        await Assert.That(mine[0].Bytes).IsEqualTo(1234);
        await Assert
            .That(DateTimeOffset.UtcNow - mine[0].LastModified)
            .IsLessThan(TimeSpan.FromHours(1));
    }

    [Test]
    public async Task An_empty_blob_is_listed_with_no_bytes()
    {
        var household = Guid.NewGuid();
        await CreateStore().StoreAsync(household, CreateBlob(0));

        var listed = await CreateInventory().ListAsync();

        await Assert.That(listed.Single(b => b.HouseholdId == household).Bytes).IsEqualTo(0);
    }

    [Test]
    public async Task Each_household_s_blobs_are_listed_under_that_household()
    {
        var store = CreateStore();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var inFirst = await store.StoreAsync(first, CreateBlob(10));
        var inSecond = await store.StoreAsync(second, CreateBlob(20));

        var listed = await CreateInventory().ListAsync();

        await Assert
            .That(listed.Where(b => b.HouseholdId == first).Select(b => b.Blob))
            .IsEquivalentTo([inFirst]);
        await Assert
            .That(listed.Where(b => b.HouseholdId == second).Select(b => b.Blob))
            .IsEquivalentTo([inSecond]);
    }

    [Test]
    public async Task A_removed_blob_is_no_longer_listed()
    {
        var store = CreateStore();
        var household = Guid.NewGuid();
        var kept = await store.StoreAsync(household, CreateBlob(1));
        var removed = await store.StoreAsync(household, CreateBlob(2));
        await store.RemoveAsync(household, removed);

        var listed = await CreateInventory().ListAsync();

        await Assert
            .That(listed.Where(b => b.HouseholdId == household).Select(b => b.Blob))
            .IsEquivalentTo([kept]);
    }

    [Test]
    public async Task Every_blob_is_listed_however_many_there_are()
    {
        var store = CreateStore();
        var household = Guid.NewGuid();
        var made = new System.Collections.Concurrent.ConcurrentBag<BlobId>();
        await Parallel.ForEachAsync(
            Enumerable.Range(0, 1005),
            new ParallelOptions { MaxDegreeOfParallelism = 16 },
            async (_, token) => made.Add(await store.StoreAsync(household, CreateBlob(1), token))
        );

        var listed = await CreateInventory().ListAsync();

        await Assert
            .That(listed.Where(b => b.HouseholdId == household).Select(b => b.Blob))
            .IsEquivalentTo(made);
    }

    [Test]
    public async Task The_size_of_a_stored_blob_is_its_byte_count()
    {
        var household = Guid.NewGuid();
        var id = await CreateStore().StoreAsync(household, CreateBlob(777));

        await Assert.That(await CreateInventory().SizeOfAsync(household, id)).IsEqualTo(777);
    }

    [Test]
    public async Task The_size_of_a_blob_nothing_was_stored_under_is_null()
    {
        var size = await CreateInventory().SizeOfAsync(Guid.NewGuid(), new BlobId(Guid.NewGuid()));

        await Assert.That(size).IsNull();
    }

    [Test]
    public async Task The_size_of_a_removed_blob_is_null()
    {
        var store = CreateStore();
        var household = Guid.NewGuid();
        var id = await store.StoreAsync(household, CreateBlob(5));
        await store.RemoveAsync(household, id);

        await Assert.That(await CreateInventory().SizeOfAsync(household, id)).IsNull();
    }

    [Test]
    public async Task Another_household_has_no_size_for_a_blob_it_does_not_hold()
    {
        var owner = Guid.NewGuid();
        var id = await CreateStore().StoreAsync(owner, CreateBlob(5));

        await Assert.That(await CreateInventory().SizeOfAsync(Guid.NewGuid(), id)).IsNull();
    }
}
