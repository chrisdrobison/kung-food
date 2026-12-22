using KungFood.DataSources.YtDlp;

namespace KungFood.YtDlp.Tests;

public class ChoosingCaptions
{
    /// <summary>
    /// Checks one row a case: the captions written, those made automatically, the video's language, the ones chosen and why.
    /// </summary>
    [Test]
    [Arguments("fr,en,de", "de-orig,en", null, "de", "the written one in the video's language")]
    [Arguments("fr,en-GB", "en-orig", null, "en-GB", "a regional written one of that language")]
    [Arguments("en-GB,en", "en-orig", null, "en", "the exact one before a regional one")]
    [Arguments("fr,de-AT", "de-orig", "fr", "de-AT", "the original caption names the language")]
    [Arguments("en", "de-orig,de", null, "de-orig", "what YouTube made before English")]
    [Arguments("fr,de", "", "de", "de", "the stated language when nothing is marked original")]
    [Arguments("fr,en-US", "", "de", "en-US", "written English")]
    [Arguments("fr,en-US,en", "", null, "en", "plain English before a regional one")]
    [Arguments("fr,de", "en,es", null, "fr", "the first written one")]
    [Arguments("", "en,es", "de", null, "a translation alone is not read")]
    [Arguments("", "", "en", null, "no captions")]
    [Arguments("live_chat", "", null, null, "a chat replay is not captions")]
    [Arguments("a b,en.*,fr", "", null, "fr", "a key that is not a language code")]
    public async Task The_best_captions_are_chosen(
        string written,
        string automatic,
        string? language,
        string? chosen,
        string because
    )
    {
        await Assert
            .That(CaptionLanguage.Choose(SplitKeys(written), SplitKeys(automatic), language))
            .IsEqualTo(chosen)
            .Because(because);
    }

    private static string[] SplitKeys(string list) =>
        list.Split(',', StringSplitOptions.RemoveEmptyEntries);
}
