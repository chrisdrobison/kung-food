using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>What every <see cref="IBlobStore"/> does. The real adapter inherits it.</summary>
public abstract class BlobStoreContract
{
    protected abstract IBlobStore CreateStore();

    private static Guid CreateHouseholdId() => Guid.NewGuid();

    private static Blob CreatePhotoBlob(byte[]? content = null) =>
        new(content ?? [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46], "image/jpeg");

    [Test]
    public async Task A_stored_blob_reads_back_with_the_same_bytes_and_content_type()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();
        var photo = CreatePhotoBlob();

        var id = await store.StoreAsync(household, photo);
        var read = await store.ReadAsync(household, id);

        await Assert.That(read).IsNotNull();
        await Assert.That(read!.Content).IsEquivalentTo(photo.Content);
        await Assert.That(read.ContentType).IsEqualTo("image/jpeg");
    }

    [Test]
    public async Task Every_byte_value_survives_a_round_trip()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();
        var everyByte = Enumerable.Range(0, 256).Select(value => (byte)value).ToArray();

        var id = await store.StoreAsync(household, CreatePhotoBlob(everyByte));
        var read = await store.ReadAsync(household, id);

        await Assert.That(read!.Content).IsEquivalentTo(everyByte);
    }

    [Test]
    public async Task A_blob_of_several_megabytes_reads_back_byte_for_byte()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();
        var large = new byte[5 * 1024 * 1024 + 7];
        new Random(42).NextBytes(large);

        var id = await store.StoreAsync(household, CreatePhotoBlob(large));
        var read = await store.ReadAsync(household, id);

        await Assert.That(read!.Content.AsSpan().SequenceEqual(large)).IsTrue();
    }

    [Test]
    public async Task An_empty_blob_reads_back_empty()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();

        var id = await store.StoreAsync(household, CreatePhotoBlob([]));
        var read = await store.ReadAsync(household, id);

        await Assert.That(read).IsNotNull();
        await Assert.That(read!.Content).IsEmpty();
    }

    [Test]
    public async Task Storing_the_same_bytes_twice_issues_two_ids_and_keeps_both()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();

        var first = await store.StoreAsync(household, CreatePhotoBlob([1, 2, 3]));
        var second = await store.StoreAsync(household, CreatePhotoBlob([1, 2, 3]));
        await store.RemoveAsync(household, first);

        await Assert.That(second).IsNotEqualTo(first);
        await Assert.That(await store.ReadAsync(household, first)).IsNull();
        await Assert.That(await store.ReadAsync(household, second)).IsNotNull();
    }

    [Test]
    public async Task An_id_nothing_was_stored_under_reads_as_null()
    {
        var store = CreateStore();

        var read = await store.ReadAsync(CreateHouseholdId(), new BlobId(Guid.NewGuid()));

        await Assert.That(read).IsNull();
    }

    [Test]
    public async Task Another_household_cannot_read_a_blob_even_with_its_id()
    {
        var store = CreateStore();
        var owner = CreateHouseholdId();
        var id = await store.StoreAsync(owner, CreatePhotoBlob());

        var read = await store.ReadAsync(CreateHouseholdId(), id);

        await Assert.That(read).IsNull();
    }

    [Test]
    public async Task A_removed_blob_no_longer_reads()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();
        var id = await store.StoreAsync(household, CreatePhotoBlob());

        await store.RemoveAsync(household, id);

        await Assert.That(await store.ReadAsync(household, id)).IsNull();
    }

    [Test]
    public async Task Removing_a_blob_that_is_not_there_answers_false()
    {
        var store = CreateStore();

        var removed = await store.RemoveAsync(CreateHouseholdId(), new BlobId(Guid.NewGuid()));

        await Assert.That(removed).IsFalse();
    }

    [Test]
    public async Task Removing_a_stored_blob_answers_true()
    {
        var store = CreateStore();
        var household = CreateHouseholdId();
        var id = await store.StoreAsync(household, CreatePhotoBlob());

        await Assert.That(await store.RemoveAsync(household, id)).IsTrue();
        await Assert.That(await store.RemoveAsync(household, id)).IsFalse();
    }

    [Test]
    public async Task Another_household_cannot_remove_a_blob()
    {
        var store = CreateStore();
        var owner = CreateHouseholdId();
        var id = await store.StoreAsync(owner, CreatePhotoBlob());

        var removed = await store.RemoveAsync(CreateHouseholdId(), id);

        await Assert.That(removed).IsFalse();
        await Assert.That(await store.ReadAsync(owner, id)).IsNotNull();
    }

    [Test]
    public async Task Removing_all_of_a_households_blobs_leaves_every_other_household_untouched()
    {
        var store = CreateStore();
        var leaving = CreateHouseholdId();
        var staying = CreateHouseholdId();
        var gone = new List<BlobId>();
        for (var i = 0; i < 3; i++)
            gone.Add(await store.StoreAsync(leaving, CreatePhotoBlob([(byte)i])));
        var kept = await store.StoreAsync(staying, CreatePhotoBlob([9]));

        await store.RemoveAllAsync(leaving);

        foreach (var id in gone)
            await Assert.That(await store.ReadAsync(leaving, id)).IsNull();
        await Assert.That(await store.ReadAsync(staying, kept)).IsNotNull();
    }

    [Test]
    public async Task Removing_all_of_a_household_with_no_blobs_does_nothing()
    {
        var store = CreateStore();

        await store.RemoveAllAsync(CreateHouseholdId());
    }
}
