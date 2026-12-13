using KungFood.Domain.CookLog;

namespace KungFood.Specs.Rules.CookLog;

public class CookLogNotes
{
    [Test]
    public async Task A_note_is_trimmed()
    {
        await Assert.That(CookLogRules.CleanNote("  Good  ")).IsEqualTo("Good");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task A_blank_note_is_none(string? typed)
    {
        await Assert.That(CookLogRules.CleanNote(typed)).IsNull();
    }
}
