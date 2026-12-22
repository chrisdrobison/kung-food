using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The public pages and nothing behind them: each answer is stubbed at the bus (EdgeOnlySite). Who may read what, and what is left out of
/// it, is tested on Postgres, in KungFood.Integration.Tests/PublicCookbooks. Here is the HTML, its headers and its refusals.
/// </summary>
public partial class PublicCookbookPagesOverTheApi
{
    private static readonly string Token = new('t', 43);
    private static readonly Guid PieId = Guid.NewGuid();
    private static readonly Guid SoupId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 16, 9, 30, 0, TimeSpan.Zero);
    private const string Origin = BuiltSite.Origin;

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex StyleBlock();

    private static EdgeOnlySite Site() => new();

    private static RecipePhoto Photo(Guid recipeId) =>
        new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            recipeId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            1600,
            1200,
            RecipePhotoState.Ready,
            Guid.NewGuid(),
            Day,
            Variants:
            [
                Variant(320, 240, PhotoVariantFormat.Avif),
                Variant(320, 240, PhotoVariantFormat.WebP),
                Variant(640, 480, PhotoVariantFormat.Avif),
                Variant(640, 480, PhotoVariantFormat.WebP),
                Variant(1280, 960, PhotoVariantFormat.WebP),
                Variant(1920, 1440, PhotoVariantFormat.WebP),
            ]
        );

    private static PhotoVariant Variant(int edge, int height, PhotoVariantFormat format) =>
        new(edge, edge, height, format, new BlobId(Guid.NewGuid()), 10);

    private static RecipeListing Listed(Guid id, string title, RecipePhoto? photo = null) =>
        new(id, title, Day, photo);

    private static void CookbookIs(EdgeOnlySite site, PublicCookbookPage page) =>
        site
            .Bus.WhenInvokedMessageOf<ReadPublicCookbook>(q => q.Token == Token)
            .RespondWith(Result.Ok(page));

    private static Recipe PieRecipe() =>
        new(
            PieId,
            "Apple pie",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    "Crust",
                    [new IngredientLine(Guid.NewGuid(), "2 cups flour", null, null, null)]
                ),
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [new IngredientLine(Guid.NewGuid(), "6 apples", null, null, null)]
                ),
            ],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [new Step(Guid.NewGuid(), "Roll."), new Step(Guid.NewGuid(), "Bake.")]
                ),
            ],
            Day,
            Day,
            1
        )
        {
            Yield = new RecipeYield(new Rational(4), null, "servings"),
            PrepMinutes = 15,
            CookMinutes = 45,
            Notes = ["Serve warm."],
        };

    private static void RecipeIs(EdgeOnlySite site, Recipe recipe, string jsonLd = "{}") =>
        site
            .Bus.WhenInvokedMessageOf<ReadPublicRecipe>(q =>
                q.Token == Token && q.RecipeId == recipe.Id
            )
            .RespondWith(Result.Ok(new PublicRecipePage("Weeknights", recipe, jsonLd)));

    /// <summary>Reads the HTML with void elements and inter-tag whitespace normalised.</summary>
    private static async Task<string> Html(HttpResponseMessage response) =>
        WhitespaceBetweenTags()
            .Replace((await response.Content.ReadAsStringAsync()).Replace(" />", ">"), "><");

    [GeneratedRegex(@">\s+<")]
    private static partial Regex WhitespaceBetweenTags();

    private static IEnumerable<string> CacheControl(HttpResponseMessage response) =>
        response.Headers.CacheControl!.ToString().Split(", ").Order();

    [Test]
    public async Task The_cookbook_page_names_the_cookbook_counts_its_recipes_and_links_each_in_order_with_the_photo_as_a_picture()
    {
        using var site = Site();
        CookbookIs(
            site,
            new PublicCookbookPage(
                "Weeknights",
                "Quick and kind.",
                [Listed(PieId, "Apple pie", Photo(PieId)), Listed(SoupId, "Soup")],
                []
            )
        );

        var response = await site.Client().GetAsync($"/c/{Token}");
        var html = await Html(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.ToString())
            .IsEqualTo("text/html; charset=utf-8");
        await Assert.That(html).StartsWith("<!DOCTYPE html><html lang=\"en\">");
        await Assert.That(html).Contains("<h1>Weeknights</h1>").And.Contains("Quick and kind.");
        await Assert.That(html).Contains("2 recipes");
        await Assert
            .That(html.IndexOf($"href=\"/c/{Token}/{PieId}\"", StringComparison.Ordinal))
            .IsLessThan(html.IndexOf($"href=\"/c/{Token}/{SoupId}\"", StringComparison.Ordinal));
        await Assert
            .That(html)
            .Contains(
                "<source type=\"image/avif\" srcset=\"/c/"
                    + Token
                    + "/"
                    + PieId
                    + "/photo/320.avif?v=11111111111111111111111111111111 320w, "
            )
            .And.Contains("<source type=\"image/webp\"")
            .And.Contains("alt=\"\" width=\"1600\" height=\"1200\"");
        await Assert.That(html.IndexOf("image/avif")).IsLessThan(html.IndexOf("image/webp"));
        await Assert.That(html).DoesNotContain("<script");
    }

    [Test]
    public async Task A_cookbook_with_sections_shows_the_recipes_in_no_section_first_then_each_section_under_its_heading_and_never_an_empty_one()
    {
        using var site = Site();
        var bread = Guid.NewGuid();
        CookbookIs(
            site,
            new PublicCookbookPage(
                "Weeknights",
                null,
                [Listed(PieId, "Apple pie"), Listed(SoupId, "Soup"), Listed(bread, "Rye")],
                [new PublicCookbookSection("Soups & stews", [SoupId]), new("Bakes", [bread])]
            )
        );

        var html = await Html(await site.Client().GetAsync($"/c/{Token}"));

        var first = html.IndexOf("<h3>Apple pie</h3>", StringComparison.Ordinal);
        var soups = html.IndexOf(
            "<h2 class=\"part\">Soups &amp; stews</h2>",
            StringComparison.Ordinal
        );
        var soup = html.IndexOf("<h3>Soup</h3>", StringComparison.Ordinal);
        var bakes = html.IndexOf("<h2 class=\"part\">Bakes</h2>", StringComparison.Ordinal);
        var rye = html.IndexOf("<h3>Rye</h3>", StringComparison.Ordinal);
        await Assert.That(first).IsGreaterThan(-1);
        await Assert.That(first).IsLessThan(soups);
        await Assert.That(soups).IsLessThan(soup);
        await Assert.That(soup).IsLessThan(bakes);
        await Assert.That(bakes).IsLessThan(rye);
        await Assert.That(html).Contains("3 recipes").And.DoesNotContain("<h2>");
        await Assert.That(html.Split("<h1>").Length).IsEqualTo(2);
        await Assert.That(html).DoesNotContain("<script");
    }

    [Test]
    public async Task A_cookbook_with_no_sections_keeps_its_recipe_titles_at_the_second_heading_level_and_has_no_section_headings()
    {
        using var site = Site();
        CookbookIs(
            site,
            new PublicCookbookPage("Weeknights", null, [Listed(PieId, "Apple pie")], [])
        );

        var html = await Html(await site.Client().GetAsync($"/c/{Token}"));

        await Assert.That(html).Contains("<h2>Apple pie</h2>").And.DoesNotContain("class=\"part\"");
    }

    [Test]
    public async Task An_empty_cookbook_says_no_recipes_yet_and_a_single_recipe_is_counted_in_the_singular()
    {
        using var site = Site();
        CookbookIs(site, new PublicCookbookPage("Weeknights", null, [], []));
        using var other = Site();
        CookbookIs(other, new PublicCookbookPage("Weeknights", null, [Listed(PieId, "Pie")], []));

        var empty = await Html(await site.Client().GetAsync($"/c/{Token}"));
        var one = await Html(await other.Client().GetAsync($"/c/{Token}"));

        await Assert.That(empty).Contains("No recipes yet.").And.Contains("0 recipes");
        await Assert.That(one).Contains("1 recipe<").And.DoesNotContain("No recipes yet.");
    }

    [Test]
    public async Task The_preview_tags_of_the_cookbook_use_the_configured_origin_the_first_photo_and_its_own_description()
    {
        using var site = Site();
        CookbookIs(
            site,
            new PublicCookbookPage(
                "Weeknights",
                "Quick and kind.",
                [Listed(SoupId, "Soup"), Listed(PieId, "Apple pie", Photo(PieId))],
                []
            )
        );
        var request = new HttpRequestMessage(HttpMethod.Get, $"/c/{Token}");
        request.Headers.Host = "evil.example";

        var html = await Html(await site.Client().SendAsync(request));

        await Assert.That(html).Contains("<meta property=\"og:title\" content=\"Weeknights\">");
        await Assert
            .That(html)
            .Contains("<meta property=\"og:description\" content=\"Quick and kind.\">");
        await Assert
            .That(html)
            .Contains($"<meta property=\"og:url\" content=\"{Origin}/c/{Token}\">");
        await Assert.That(html).Contains("<meta property=\"og:site_name\" content=\"Kung Food\">");
        await Assert.That(html).Contains("<meta property=\"og:type\" content=\"website\">");
        await Assert
            .That(html)
            .Contains(
                $"<meta property=\"og:image\" content=\"{Origin}/c/{Token}/{PieId}/photo/1280.webp?v=11111111111111111111111111111111\">"
            )
            .And.Contains("<meta property=\"og:image:width\" content=\"1280\">")
            .And.Contains("<meta property=\"og:image:height\" content=\"960\">");
        await Assert
            .That(html)
            .Contains("<meta name=\"twitter:card\" content=\"summary_large_image\">");
        await Assert.That(html).DoesNotContain("evil.example");
    }

    [Test]
    public async Task A_cookbook_without_a_description_or_photo_is_described_by_its_count_and_gets_a_small_card()
    {
        using var site = Site();
        CookbookIs(
            site,
            new PublicCookbookPage(
                "Weeknights",
                null,
                [Listed(PieId, "Pie"), Listed(SoupId, "Soup")],
                []
            )
        );

        var html = await Html(await site.Client().GetAsync($"/c/{Token}"));

        await Assert
            .That(html)
            .Contains("<meta property=\"og:description\" content=\"2 recipes\">");
        await Assert.That(html).Contains("<meta name=\"twitter:card\" content=\"summary\">");
        await Assert.That(html).DoesNotContain("og:image");
    }

    [Test]
    public async Task A_yield_with_no_unit_is_called_servings()
    {
        using var site = Site();
        RecipeIs(site, PieRecipe() with { Yield = new RecipeYield(new Rational(6), null, null) });

        var html = await Html(await site.Client().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains("<dt>Servings</dt><dd>6</dd>");
    }

    [Test]
    public async Task The_recipe_page_has_the_facts_the_ingredients_in_sections_the_numbered_steps_the_notes_and_a_link_back()
    {
        using var site = Site();
        RecipeIs(site, PieRecipe());

        var response = await site.Client().GetAsync($"/c/{Token}/{PieId}");
        var html = await Html(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(html).Contains("<h1 class=\"head\">Apple pie</h1>");
        await Assert.That(html).Contains($"href=\"/c/{Token}\"").And.Contains("Weeknights</a>");
        await Assert
            .That(html)
            .Contains("<dt>Yield</dt><dd>4 servings</dd>")
            .And.Contains("<dt>Prep</dt><dd>15 min</dd>")
            .And.Contains("<dt>Cook</dt><dd>45 min</dd>")
            .And.Contains("<dt>Total</dt><dd>1 hr</dd>");
        await Assert
            .That(html)
            .Contains("<h3>Crust</h3>")
            .And.Contains("<li>2 cups flour</li>")
            .And.Contains("<li>6 apples</li>");
        await Assert.That(html).Contains("<ol class=\"steps\"><li>Roll.</li><li>Bake.</li></ol>");
        await Assert.That(html).Contains("<p>Serve warm.</p>");
        await Assert
            .That(html)
            .Contains(
                "<meta property=\"og:description\" content=\"Makes 4 servings &#xB7; 1 hr &#xB7; 2 ingredients\">"
            )
            .And.Contains("<meta property=\"og:type\" content=\"article\">")
            .And.Contains($"<meta property=\"og:url\" content=\"{Origin}/c/{Token}/{PieId}\">");
        await Assert.That(html).Contains("Made with Kung Food");
    }

    [Test]
    public async Task The_recipe_page_carries_the_json_ld_unchanged_in_the_only_script()
    {
        using var site = Site();
        const string jsonLd = "{\"@type\":\"Recipe\",\"name\":\"Pie \\u003C/script\\u003E\"}";
        RecipeIs(site, PieRecipe(), jsonLd);

        var html = await Html(await site.Client().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains($"<script type=\"application/ld+json\">{jsonLd}</script>");
        await Assert.That(Regex.Matches(html, "<script").Count).IsEqualTo(1);
        await Assert.That(Regex.Matches(html, "</script>").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Html_in_a_title_step_note_section_or_cookbook_name_is_shown_as_text()
    {
        using var site = Site();
        var recipe = PieRecipe() with
        {
            Title = "<img src=x onerror=alert(1)>",
            StepGroups =
            [
                new StepGroup(
                    Guid.NewGuid(),
                    "<b>Part</b>",
                    [new Step(Guid.NewGuid(), "</script><script>alert(2)</script>")]
                ),
            ],
        } with
        {
            Notes = ["<a href=\"javascript:alert(3)\">note</a>"],
        };
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipe>()
            .RespondWith(Result.Ok(new PublicRecipePage("<i>Book</i>", recipe, "{}")));

        var html = await Html(await site.Client().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains("&lt;img src=x onerror=alert(1)&gt;");
        await Assert.That(html).Contains("&lt;b&gt;Part&lt;/b&gt;");
        await Assert.That(html).Contains("&lt;/script&gt;&lt;script&gt;alert(2)");
        await Assert.That(html).Contains("&lt;a href=&quot;javascript:alert(3)&quot;&gt;note");
        await Assert.That(html).Contains("&lt;i&gt;Book&lt;/i&gt;");
        await Assert.That(html).DoesNotContain("<img src=x").And.DoesNotContain("<b>Part");
        await Assert.That(Regex.Matches(html, "<script").Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_source_address_is_linked_only_for_http_and_https_and_the_link_gives_no_referrer()
    {
        async Task<string> PageWithSource(string address)
        {
            using var site = Site();
            RecipeIs(
                site,
                PieRecipe() with
                {
                    Provenance = new RecipeProvenance(
                        new Uri(address),
                        Domain.Imports.ExtractionSource.JsonLd,
                        null,
                        Day,
                        1
                    ),
                }
            );
            return await Html(await site.Client().GetAsync($"/c/{Token}/{PieId}"));
        }

        var https = await PageWithSource("https://www.example.com/pie?x=1");
        var script = await PageWithSource("javascript:alert(1)");
        var ftp = await PageWithSource("ftp://example.com/pie");

        await Assert
            .That(https)
            .Contains(
                "<a href=\"https://www.example.com/pie?x=1\" rel=\"noopener noreferrer nofollow\">From www.example.com</a>"
            );
        await Assert.That(script).DoesNotContain("javascript").And.DoesNotContain("From ");
        await Assert.That(ftp).DoesNotContain("ftp:").And.DoesNotContain("From ");
    }

    [Test]
    public async Task A_recipe_with_a_photo_gets_a_picture_and_a_large_preview_and_one_without_gets_a_small_card()
    {
        using var site = Site();
        RecipeIs(site, PieRecipe() with { Photo = Photo(PieId) });

        var html = await Html(await site.Client().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains("alt=\"Apple pie\" width=\"1600\" height=\"1200\"");
        await Assert
            .That(html)
            .Contains("<meta name=\"twitter:card\" content=\"summary_large_image\">");
        await Assert
            .That(html)
            .Contains(
                $"content=\"{Origin}/c/{Token}/{PieId}/photo/1280.webp?v=11111111111111111111111111111111\""
            );
        await Assert.That(html).Contains("320.avif?v=11111111111111111111111111111111 320w, ");
    }

    [Test]
    public async Task Every_page_sends_the_privacy_headers_and_a_content_security_policy_that_allows_its_one_style_by_hash()
    {
        using var site = Site();
        CookbookIs(site, new PublicCookbookPage("Weeknights", null, [], []));
        RecipeIs(site, PieRecipe());

        foreach (var path in new[] { $"/c/{Token}", $"/c/{Token}/{PieId}" })
        {
            var response = await site.Client().GetAsync(path);
            var style = StyleBlock().Match(await Html(response)).Groups[1].Value;
            var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(style)));

            await Assert
                .That(response.Headers.GetValues("X-Robots-Tag"))
                .IsEquivalentTo(["noindex, nofollow"]);
            await Assert
                .That(response.Headers.GetValues("Referrer-Policy"))
                .IsEquivalentTo(["no-referrer"]);
            await Assert
                .That(response.Headers.GetValues("X-Content-Type-Options"))
                .IsEquivalentTo(["nosniff"]);
            await Assert.That(CacheControl(response)).IsEquivalentTo(["no-cache", "private"]);
            await Assert
                .That(response.Headers.GetValues("Content-Security-Policy"))
                .IsEquivalentTo([
                    $"default-src 'none'; img-src 'self'; style-src 'sha256-{hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
                ]);
            await Assert
                .That(await Html(response))
                .Contains("<meta name=\"robots\" content=\"noindex, nofollow\">");
        }
    }

    [Test]
    public async Task The_pages_are_read_with_no_account_and_the_token_is_what_the_message_carries()
    {
        using var site = Site();
        CookbookIs(site, new PublicCookbookPage("Weeknights", null, [], []));
        RecipeIs(site, PieRecipe());

        await site.Client().GetAsync($"/c/{Token}");
        await site.Client().GetAsync($"/c/{Token}/{PieId}");

        var sent = site.Bus.Invoked.Select(e => ((Wolverine.Envelope)e).Message).ToList();
        await Assert.That(sent.OfType<ReadPublicCookbook>().Single().Token).IsEqualTo(Token);
        await Assert
            .That(sent.OfType<ReadPublicRecipe>().Single())
            .IsEqualTo(new ReadPublicRecipe(Token, PieId, Origin));
    }

    [Test]
    public async Task A_head_request_answers_like_a_get()
    {
        using var site = Site();
        CookbookIs(site, new PublicCookbookPage("Weeknights", null, [], []));

        var response = await site.Client()
            .SendAsync(new HttpRequestMessage(HttpMethod.Head, $"/c/{Token}"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("text/html");
        await Assert.That(response.Headers.Contains("X-Robots-Tag")).IsTrue();
    }

    [Test]
    public async Task A_photo_is_the_image_with_the_long_cache_of_a_shared_photo_and_no_page_headers_beyond_the_privacy_ones()
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipePhotoImage>(q =>
                q.Token == Token && q.RecipeId == PieId && q.Variant == "640.avif"
            )
            .RespondWith(Result.Ok(new Blob([1, 2, 3], "image/avif")));

        var response = await site.Client().GetAsync($"/c/{Token}/{PieId}/photo/640.avif?v=abc");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/avif");
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert
            .That(CacheControl(response))
            .IsEquivalentTo(["immutable", "max-age=31536000", "private"]);
        await Assert
            .That(response.Headers.GetValues("X-Content-Type-Options"))
            .IsEquivalentTo(["nosniff"]);
        await Assert
            .That(response.Headers.GetValues("Referrer-Policy"))
            .IsEquivalentTo(["no-referrer"]);
    }

    [Test]
    [Arguments("")]
    [Arguments("/{p}")]
    [Arguments("/{r}/photo/320.avif")]
    public async Task Every_way_of_not_being_there_is_one_404_page_that_is_not_stored(string rest)
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<ReadPublicCookbook>()
            .RespondWith(Result.Fail<PublicCookbookPage>(new NoSuchPublicPage()));
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipe>()
            .RespondWith(Result.Fail<PublicRecipePage>(new NoSuchPublicPage()));
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipePhotoImage>()
            .RespondWith(Result.Fail<Blob>(new NoSuchPublicPage()));

        var response = await site.Client()
            .GetAsync(
                $"/c/{Token}{rest.Replace("{p}", PieId.ToString()).Replace("{r}", PieId.ToString())}"
            );
        var html = await Html(response);

        await ExpectNotHere(response, html);
    }

    [Test]
    [Arguments("/c/not-a-token/not-a-guid")]
    [Arguments("/c/x/y/z/w")]
    [Arguments("/c/")]
    public async Task An_address_under_c_that_is_no_page_is_the_same_404_page_and_asks_nothing(
        string path
    )
    {
        using var site = Site();

        var response = await site.Client().GetAsync(path);

        await ExpectNotHere(response, await Html(response));
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    private static async Task ExpectNotHere(HttpResponseMessage response, string html)
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("text/html");
        await Assert
            .That(html)
            .Contains("<h1>This page is not here</h1>")
            .And.Contains("The link may have been turned off.");
        await Assert.That(CacheControl(response)).IsEquivalentTo(["no-store"]);
        await Assert
            .That(response.Headers.GetValues("X-Robots-Tag"))
            .IsEquivalentTo(["noindex, nofollow"]);
        await Assert
            .That(response.Headers.GetValues("Referrer-Policy"))
            .IsEquivalentTo(["no-referrer"]);
        await Assert.That(response.Headers.Contains("Content-Security-Policy")).IsTrue();
        await Assert.That(html).DoesNotContain("og:title");
    }
}
