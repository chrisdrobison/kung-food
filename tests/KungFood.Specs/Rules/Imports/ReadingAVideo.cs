using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class ReadingAVideo
{
    private static readonly Video Noodles = new(
        "aB3_dE-6gH9",
        "Peanut Noodles",
        "Example Cook",
        "200 g noodles\n2 tbsp lime juice",
        "today we boil the noodles\nthen we toss them",
        "https://images.example/noodles.jpg"
    );

    [Test]
    public async Task The_text_is_the_title_the_description_and_the_transcript()
    {
        await Assert
            .That(VideoReading.BuildText(Noodles))
            .IsEqualTo(
                "Peanut Noodles\n200 g noodles\n2 tbsp lime juice\ntoday we boil the noodles\nthen we toss them"
            );
    }

    [Test]
    public async Task A_part_the_video_lacks_is_left_out_of_the_text()
    {
        await Assert
            .That(VideoReading.BuildText(Noodles with { Description = "", Transcript = null }))
            .IsEqualTo("Peanut Noodles");
    }

    [Test]
    public async Task A_long_text_is_cut_as_a_pages_is()
    {
        var long_ = Noodles with
        {
            Transcript = string.Join('\n', Enumerable.Repeat("stir the pot", 5_000)),
        };

        var text = VideoReading.BuildText(long_);

        await Assert.That(text.Length).IsLessThanOrEqualTo(ReadableText.MaxCharacters);
        await Assert.That(text).EndsWith("stir the pot");
    }

    [Test]
    public async Task A_video_gives_its_title_channel_picture_and_address_and_no_recipe_of_its_own()
    {
        var extracted = VideoReading.CreateExtractedRecipe(Noodles);

        await Assert.That(extracted.Title).IsEqualTo("Peanut Noodles");
        await Assert.That(extracted.Author).IsEqualTo("Example Cook");
        await Assert.That(extracted.ImageUrl).IsEqualTo("https://images.example/noodles.jpg");
        await Assert
            .That(extracted.SourceUrl)
            .IsEqualTo("https://www.youtube.com/watch?v=aB3_dE-6gH9");
        await Assert.That(extracted.Method).IsEqualTo(ExtractionSource.PageText);
        await Assert.That(extracted.Ingredients).IsEmpty();
        await Assert.That(extracted.StepSections).IsEmpty();
    }
}
