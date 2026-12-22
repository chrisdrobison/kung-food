using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class NamingADriveFile
{
    [Test]
    [Arguments("1AbC_d-9")]
    [Arguments("1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms")]
    public async Task A_run_of_letters_digits_underscores_and_dashes_is_a_file_id(string id) =>
        await Assert.That(DriveFileIds.IsValid(id)).IsTrue();

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("abc/def")]
    [Arguments("abc?alt=media")]
    [Arguments("abc def")]
    [Arguments("..")]
    public async Task Anything_else_is_not_a_file_id(string? id) =>
        await Assert.That(DriveFileIds.IsValid(id)).IsFalse();

    [Test]
    public async Task An_id_is_at_most_200_characters()
    {
        await Assert.That(DriveFileIds.IsValid(new string('a', 200))).IsTrue();
        await Assert.That(DriveFileIds.IsValid(new string('a', 201))).IsFalse();
    }
}
