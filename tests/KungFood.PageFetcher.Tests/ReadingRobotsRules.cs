using KungFood.DataSources.PageFetcher;

namespace KungFood.PageFetcher.Tests;

public class ReadingRobotsRules
{
    private const string Token = "KungFoodImporter";

    [Test]
    public async Task A_disallowed_prefix_blocks_its_paths_and_leaves_the_rest()
    {
        var rules = RobotsRules.Parse("User-agent: *\nDisallow: /private\n", Token);

        await Assert.That(rules.Allows("/private")).IsFalse();
        await Assert.That(rules.Allows("/private/recipe?id=1")).IsFalse();
        await Assert.That(rules.Allows("/recipes/pancakes")).IsTrue();
    }

    [Test]
    public async Task A_group_that_names_the_fetcher_replaces_the_star_group()
    {
        var text =
            "User-agent: *\nDisallow: /\n\nUser-agent: kungfoodimporter\nDisallow: /secret\n";

        var rules = RobotsRules.Parse(text, Token);

        await Assert.That(rules.Allows("/recipes")).IsTrue();
        await Assert.That(rules.Allows("/secret/x")).IsFalse();
    }

    [Test]
    public async Task Several_user_agent_lines_in_a_row_share_one_group()
    {
        var text = "User-agent: Otherbot\nUser-agent: KungFoodImporter\nDisallow: /a\n";

        var rules = RobotsRules.Parse(text, Token);

        await Assert.That(rules.Allows("/a")).IsFalse();
    }

    [Test]
    public async Task The_longest_matching_rule_wins_and_allow_wins_a_tie()
    {
        var rules = RobotsRules.Parse(
            "User-agent: *\nDisallow: /recipes\nAllow: /recipes/public\nDisallow: /same\nAllow: /same\n",
            Token
        );

        await Assert.That(rules.Allows("/recipes/private")).IsFalse();
        await Assert.That(rules.Allows("/recipes/public/pie")).IsTrue();
        await Assert.That(rules.Allows("/same")).IsTrue();
    }

    [Test]
    public async Task A_star_matches_any_run_and_a_final_dollar_ends_the_match()
    {
        var rules = RobotsRules.Parse(
            "User-agent: *\nDisallow: /*.pdf$\nDisallow: /tag/*/feed\n",
            Token
        );

        await Assert.That(rules.Allows("/files/menu.pdf")).IsFalse();
        await Assert.That(rules.Allows("/files/menu.pdf?download=1")).IsTrue();
        await Assert.That(rules.Allows("/tag/pie/feed")).IsFalse();
        await Assert.That(rules.Allows("/tag/pie")).IsTrue();
    }

    [Test]
    public async Task An_empty_disallow_comments_and_other_groups_change_nothing()
    {
        var text =
            "# all welcome\nUser-agent: *\nDisallow:\n\nUser-agent: Badbot\nDisallow: /\nSitemap: https://x.example/s.xml\n";

        var rules = RobotsRules.Parse(text, Token);

        await Assert.That(rules.Allows("/anything")).IsTrue();
    }

    [Test]
    public async Task Text_with_no_group_allows_everything()
    {
        await Assert.That(RobotsRules.Parse("", Token).Allows("/x")).IsTrue();
        await Assert
            .That(RobotsRules.Parse("<html>not robots</html>", Token).Allows("/x"))
            .IsTrue();
        await Assert.That(RobotsRules.Parse("Disallow: /\n", Token).Allows("/x")).IsTrue();
    }
}
