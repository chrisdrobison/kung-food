using KungFood.Domain.Storage;

namespace KungFood.Specs.Rules.Storage;

public class StorageQuotaRules
{
    private const long Mb = 1_048_576;

    [Test]
    [Arguments(1)]
    [Arguments(1024)]
    [Arguments(1_048_576)]
    public async Task A_quota_from_one_megabyte_to_a_terabyte_is_valid(int mb) =>
        await Assert.That(StorageQuota.IsValidMegabytes(mb)).IsTrue();

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(1_048_577)]
    public async Task A_quota_below_one_megabyte_or_above_a_terabyte_is_not(int mb) =>
        await Assert.That(StorageQuota.IsValidMegabytes(mb)).IsFalse();

    [Test]
    public async Task A_quota_in_megabytes_is_that_many_mebibytes_in_bytes()
    {
        await Assert.That(StorageQuota.OfMegabytes(1).LimitBytes).IsEqualTo(Mb);
        await Assert.That(StorageQuota.OfMegabytes(1024).LimitBytes).IsEqualTo(1024 * Mb);
    }

    [Test]
    public async Task Zero_saved_is_no_limit_and_other_amounts_are_quotas()
    {
        await Assert.That(StorageQuota.FromSaved(0)).IsEqualTo(StorageQuota.NoLimit);
        await Assert.That(StorageQuota.FromSaved(5).LimitBytes).IsEqualTo(5 * Mb);
        await Assert.That(StorageQuota.NoLimit.LimitBytes).IsNull();
    }

    [Test]
    [Arguments(0L, false)]
    [Arguments(10 * Mb - 1, false)]
    [Arguments(10 * Mb, true)]
    [Arguments(11 * Mb, true)]
    public async Task An_upload_is_refused_when_the_household_has_used_the_quota(
        long used,
        bool reached
    ) => await Assert.That(StorageQuota.OfMegabytes(10).IsReached(used)).IsEqualTo(reached);

    [Test]
    public async Task With_no_limit_the_quota_is_never_reached_and_everything_fits()
    {
        await Assert.That(StorageQuota.NoLimit.IsReached(long.MaxValue)).IsFalse();
        await Assert.That(StorageQuota.NoLimit.Fits(long.MaxValue, long.MaxValue)).IsTrue();
    }

    [Test]
    [Arguments(4 * Mb, 6 * Mb, true)]
    [Arguments(4 * Mb, 6 * Mb + 1, false)]
    [Arguments(10 * Mb, 1L, false)]
    [Arguments(12 * Mb, 1L, false)]
    public async Task An_archive_fits_when_it_is_no_larger_than_what_is_left(
        long used,
        long archive,
        bool fits
    ) => await Assert.That(StorageQuota.OfMegabytes(10).Fits(used, archive)).IsEqualTo(fits);
}
