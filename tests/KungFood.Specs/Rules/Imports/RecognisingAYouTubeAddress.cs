using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class RecognisingAYouTubeAddress
{
    private const string Id = "aB3_dE-6gH9";

    [Test]
    [Arguments("https://www.youtube.com/watch?v=aB3_dE-6gH9")]
    [Arguments("http://youtube.com/watch?v=aB3_dE-6gH9")]
    [Arguments("https://m.youtube.com/watch?v=aB3_dE-6gH9")]
    [Arguments("https://music.youtube.com/watch?v=aB3_dE-6gH9")]
    [Arguments("HTTPS://WWW.YouTube.COM/watch?v=aB3_dE-6gH9")]
    [Arguments("https://www.youtube.com/watch?app=desktop&v=aB3_dE-6gH9&list=PL123&t=42s#top")]
    [Arguments("https://www.youtube.com/shorts/aB3_dE-6gH9")]
    [Arguments("https://youtube.com/live/aB3_dE-6gH9?feature=share")]
    [Arguments("https://www.youtube.com/embed/aB3_dE-6gH9")]
    [Arguments("https://www.youtube-nocookie.com/embed/aB3_dE-6gH9")]
    [Arguments("https://youtube-nocookie.com/embed/aB3_dE-6gH9")]
    [Arguments("https://youtu.be/aB3_dE-6gH9?si=abc&t=10")]
    [Arguments("https://www.youtu.be/aB3_dE-6gH9")]
    public async Task Every_form_of_a_video_address_gives_its_id(string address)
    {
        await Assert.That(YouTubeAddress.FindVideoId(new Uri(address))).IsEqualTo(Id);
    }

    [Test]
    [Arguments("https://youtube.com.evil.example/watch?v=aB3_dE-6gH9")]
    [Arguments("https://notyoutube.com/watch?v=aB3_dE-6gH9")]
    [Arguments("https://www.youtube.com@evil.example/watch?v=aB3_dE-6gH9")]
    [Arguments("https://evil.example/youtu.be/aB3_dE-6gH9")]
    [Arguments("ftp://youtube.com/watch?v=aB3_dE-6gH9")]
    [Arguments("https://www.youtube.com/watch?v=aB3_dE-6gH")]
    [Arguments("https://www.youtube.com/watch?v=aB3_dE-6gH9x")]
    [Arguments("https://www.youtube.com/watch?v=aB3$dE-6gH9")]
    [Arguments("https://www.youtube.com/watch?V=aB3_dE-6gH9")]
    [Arguments("https://www.youtube.com/watch")]
    [Arguments("https://youtu.be/")]
    [Arguments("https://youtu.be/aB3_dE-6gH9/more")]
    [Arguments("https://www.youtube.com/playlist?list=PL123")]
    [Arguments("https://www.youtube.com/@example_cook")]
    [Arguments("https://www.youtube.com/channel/aB3_dE-6gH9")]
    [Arguments("https://www.youtube.com/results?search_query=aB3_dE-6gH9")]
    public async Task Any_other_address_is_not_a_video(string address)
    {
        await Assert.That(YouTubeAddress.FindVideoId(new Uri(address))).IsNull();
    }

    [Test]
    public async Task An_id_with_a_line_end_after_it_is_not_one()
    {
        var address = new Uri("https://www.youtube.com/watch?v=aB3_dE-6gH9%0A", UriKind.Absolute);

        await Assert.That(YouTubeAddress.FindVideoId(address)).IsNull();
    }

    [Test]
    public async Task A_videos_page_is_its_watch_address()
    {
        await Assert
            .That(YouTubeAddress.BuildWatchUrl(Id).AbsoluteUri)
            .IsEqualTo("https://www.youtube.com/watch?v=aB3_dE-6gH9");
    }
}
