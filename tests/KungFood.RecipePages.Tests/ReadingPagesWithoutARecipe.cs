namespace KungFood.RecipePages.Tests;

public class ReadingPagesWithoutARecipe
{
    [Test]
    [Arguments("no-recipe")]
    [Arguments("malformed-json-ld")]
    public async Task A_page_with_no_recipe_or_only_malformed_JSON_LD_gives_nothing(string page)
    {
        await Assert.That(RecipePageReading.Read(page)).IsNull();
    }

    [Test]
    [Arguments("")]
    [Arguments("   \n\t ")]
    [Arguments("plain text, not a page")]
    [Arguments("<html><head><script type=\"application/ld+json\"></script></head></html>")]
    [Arguments("<script type=\"application/ld+json\">null</script>")]
    [Arguments("<script type=\"application/ld+json\">42</script>")]
    [Arguments("<script type=\"application/ld+json\">\"Recipe\"</script>")]
    [Arguments("<script type=\"application/ld+json\">[[[[]]]]</script>")]
    [Arguments(
        "<script type=\"application/ld+json\">{\"@type\":\"Recipe\",\"name\":42,\"recipeIngredient\":[1,null,{},[]],\"recipeInstructions\":[null,3,true]}</script>"
    )]
    [Arguments("<script type=\"application/ld+json\">{\"@type\":[],\"@graph\":3}</script>")]
    [Arguments("<div itemscope itemtype=\"http://schema.org/Recipe\"></div>")]
    [Arguments(
        "<div itemscope itemtype=\"http://schema.org/Recipe\"><span itemprop=\"image\"></span></div>"
    )]
    [Arguments("<<<>>> &&&;;; <div itemscope itemtype=")]
    public async Task Text_that_is_not_a_recipe_gives_nothing(string html)
    {
        await Assert.That(RecipePageReading.ReadHtml(html)).IsNull();
    }

    [Test]
    public async Task Hostile_input_gives_nothing_and_never_throws()
    {
        var deepArrays = new string('[', 100_000) + new string(']', 100_000);
        var deepObjects =
            string.Concat(Enumerable.Repeat("{\"@graph\":", 5_000)) + "1" + new string('}', 5_000);
        var deepHtml = string.Concat(Enumerable.Repeat("<div>", 3_000)) + "text";
        var huge =
            "<script type=\"application/ld+json\">{\"@type\":\"Recipe\",\"name\":\""
            + new string('x', 6_000_000)
            + "\"}</script>";
        var binary = new string(
            Enumerable.Range(0, 5000).Select(i => (char)(i * 7 % 65536)).ToArray()
        );

        foreach (
            var html in new[]
            {
                $"<script type=\"application/ld+json\">{deepArrays}</script>",
                $"<script type=\"application/ld+json\">{deepObjects}</script>",
                deepHtml,
                huge,
                binary,
                "\0\0\0",
                "<script type=\"application/ld+json\">﻿{\"@type\":\"Recipe\"</script>",
            }
        )
        {
            await Assert.That(RecipePageReading.ReadHtml(html)).IsNull();
        }
    }

    [Test]
    public async Task A_byte_order_mark_before_the_JSON_is_ignored()
    {
        var recipe = RecipePageReading.ReadHtml(
            "<script type=\"application/ld+json\">﻿{\"@type\":\"Recipe\",\"name\":\"Toast\"}</script>"
        );

        await Assert.That(recipe!.Title).IsEqualTo("Toast");
    }
}
