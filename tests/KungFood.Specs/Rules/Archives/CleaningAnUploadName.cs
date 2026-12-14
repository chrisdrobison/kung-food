using KungFood.Domain.Archives;

namespace KungFood.Specs.Rules.Archives;

public class CleaningAnUploadName
{
    [Test]
    [Arguments("kung-food-2026-12-07.zip", "kung-food-2026-12-07.zip")]
    [Arguments("  backup.zip  ", "backup.zip")]
    [Arguments("C:\\Users\\sam\\Downloads\\backup.zip", "backup.zip")]
    [Arguments("../../etc/backup.zip", "backup.zip")]
    [Arguments("back\u0001up.zip", "backup.zip")]
    public async Task A_name_is_its_last_path_segment_trimmed_and_without_control_characters(
        string sent,
        string kept
    ) => await Assert.That(ArchiveRules.CleanFileName(sent)).IsEqualTo(kept);

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("folder/")]
    public async Task A_name_with_nothing_left_is_no_name(string? sent) =>
        await Assert.That(ArchiveRules.CleanFileName(sent)).IsNull();

    [Test]
    public async Task A_name_is_cut_to_the_longest_a_name_may_be()
    {
        var kept = ArchiveRules.CleanFileName(new string('a', ArchiveRules.FileNameMaxLength + 50));

        await Assert.That(kept!.Length).IsEqualTo(ArchiveRules.FileNameMaxLength);
    }
}
