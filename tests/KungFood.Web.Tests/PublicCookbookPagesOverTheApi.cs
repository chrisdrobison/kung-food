using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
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
    private const string Origin = StubbedWebRootSite.Origin;

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex MatchStyleBlock();

    private static EdgeOnlySite CreateSite() => new();

    private static RecipePhoto CreatePhoto(Guid recipeId) =>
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
                CreatePhotoVariant(320, 240, PhotoVariantFormat.Avif),
                CreatePhotoVariant(320, 240, PhotoVariantFormat.WebP),
                CreatePhotoVariant(640, 480, PhotoVariantFormat.Avif),
                CreatePhotoVariant(640, 480, PhotoVariantFormat.WebP),
                CreatePhotoVariant(1280, 960, PhotoVariantFormat.WebP),
                CreatePhotoVariant(1920, 1440, PhotoVariantFormat.WebP),
            ]
        );

    private static PhotoVariant CreatePhotoVariant(
        int edge,
        int height,
        PhotoVariantFormat format
    ) => new(edge, edge, height, format, new BlobId(Guid.NewGuid()), 10);

    private static RecipeListing CreateRecipeListing(
        Guid id,
        string title,
        RecipePhoto? photo = null
    ) => new(id, title, Day, photo);

    private static PublicCookbookPage CreateCookbookPage(
        string name,
        IReadOnlyList<RecipeListing> recipes,
        string? description = null,
        IReadOnlyList<PublicCookbookSection>? sections = null,
        CookbookColour colour = CookbookColour.Green,
        Guid? cover = null
    ) =>
        new(
            name,
            description,
            recipes,
            sections ?? [],
            colour,
            cover ?? (recipes.Count > 0 ? recipes[0].Id : null)
        );

    private static void StubPublicCookbook(EdgeOnlySite site, PublicCookbookPage page) =>
        site
            .Bus.WhenInvokedMessageOf<ReadPublicCookbook>(q => q.Token == Token)
            .RespondWith(Result.Ok(page));

    private static Recipe CreatePieRecipe() =>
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

    private static void StubPublicRecipe(EdgeOnlySite site, Recipe recipe, string jsonLd = "{}") =>
        site
            .Bus.WhenInvokedMessageOf<ReadPublicRecipe>(q =>
                q.Token == Token && q.RecipeId == recipe.Id
            )
            .RespondWith(Result.Ok(new PublicRecipePage("Weeknights", recipe, jsonLd)));

    /// <summary>Reads the HTML with void elements and inter-tag whitespace normalised.</summary>
    private static async Task<string> ReadHtmlAsync(HttpResponseMessage response) =>
        MatchWhitespaceBetweenTags()
            .Replace((await response.Content.ReadAsStringAsync()).Replace(" />", ">"), "><");

    [GeneratedRegex(@">\s+<")]
    private static partial Regex MatchWhitespaceBetweenTags();

    private static IEnumerable<string> GetCacheDirectives(HttpResponseMessage response) =>
        response.Headers.CacheControl!.ToString().Split(", ").Order();

    [Test]
    public async Task The_cookbook_page_names_the_cookbook_counts_its_recipes_and_links_each_in_order_with_the_photo_as_a_picture()
    {
        using var site = CreateSite();
        StubPublicCookbook(
            site,
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(PieId, "Apple pie", CreatePhoto(PieId)),
                    CreateRecipeListing(SoupId, "Soup"),
                ],
                description: "Quick and kind."
            )
        );

        var response = await site.CreateClient().GetAsync($"/c/{Token}");
        var html = await ReadHtmlAsync(response);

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
        using var site = CreateSite();
        var bread = Guid.NewGuid();
        StubPublicCookbook(
            site,
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(PieId, "Apple pie"),
                    CreateRecipeListing(SoupId, "Soup"),
                    CreateRecipeListing(bread, "Rye"),
                ],
                sections:
                [
                    new PublicCookbookSection("Soups & stews", [SoupId]),
                    new("Bakes", [bread]),
                ]
            )
        );

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}"));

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
        using var site = CreateSite();
        StubPublicCookbook(
            site,
            CreateCookbookPage("Weeknights", [CreateRecipeListing(PieId, "Apple pie")])
        );

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}"));

        await Assert.That(html).Contains("<h2>Apple pie</h2>").And.DoesNotContain("class=\"part\"");
    }

    [Test]
    public async Task An_empty_cookbook_says_no_recipes_yet_and_a_single_recipe_is_counted_in_the_singular()
    {
        using var site = CreateSite();
        StubPublicCookbook(site, CreateCookbookPage("Weeknights", []));
        using var other = CreateSite();
        StubPublicCookbook(
            other,
            CreateCookbookPage("Weeknights", [CreateRecipeListing(PieId, "Pie")])
        );

        var empty = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}"));
        var one = await ReadHtmlAsync(await other.CreateClient().GetAsync($"/c/{Token}"));

        await Assert.That(empty).Contains("No recipes yet.").And.Contains("0 recipes");
        await Assert.That(one).Contains("1 recipe<").And.DoesNotContain("No recipes yet.");
    }

    [Test]
    public async Task The_preview_tags_of_the_cookbook_use_the_configured_origin_the_first_photo_and_its_own_description()
    {
        using var site = CreateSite();
        StubPublicCookbook(
            site,
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(SoupId, "Soup"),
                    CreateRecipeListing(PieId, "Apple pie", CreatePhoto(PieId)),
                ],
                description: "Quick and kind."
            )
        );
        var request = new HttpRequestMessage(HttpMethod.Get, $"/c/{Token}");
        request.Headers.Host = "evil.example";

        var html = await ReadHtmlAsync(await site.CreateClient().SendAsync(request));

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
        using var site = CreateSite();
        StubPublicCookbook(
            site,
            CreateCookbookPage(
                "Weeknights",
                [CreateRecipeListing(PieId, "Pie"), CreateRecipeListing(SoupId, "Soup")]
            )
        );

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}"));

        await Assert
            .That(html)
            .Contains("<meta property=\"og:description\" content=\"2 recipes\">");
        await Assert.That(html).Contains("<meta name=\"twitter:card\" content=\"summary\">");
        await Assert.That(html).DoesNotContain("og:image");
    }

    [Test]
    public async Task A_yield_with_no_unit_is_called_servings()
    {
        using var site = CreateSite();
        StubPublicRecipe(
            site,
            CreatePieRecipe() with
            {
                Yield = new RecipeYield(new Rational(6), null, null),
            }
        );

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains("<dt>Servings</dt><dd>6</dd>");
    }

    [Test]
    public async Task The_recipe_page_has_the_facts_the_ingredients_in_sections_the_numbered_steps_the_notes_and_a_link_back()
    {
        using var site = CreateSite();
        StubPublicRecipe(site, CreatePieRecipe());

        var response = await site.CreateClient().GetAsync($"/c/{Token}/{PieId}");
        var html = await ReadHtmlAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(html).Contains("<h1>Apple pie</h1>");
        await Assert
            .That(html)
            .Contains($"href=\"/c/{Token}\"")
            .And.Contains("<span>Weeknights</span></a>");
        await Assert
            .That(html)
            .Contains("<dt>Yield</dt><dd>4 servings</dd>")
            .And.Contains("<dt>Prep</dt><dd>15 min</dd>")
            .And.Contains("<dt>Cook</dt><dd>45 min</dd>")
            .And.DoesNotContain("<dt>Total</dt>");
        await Assert
            .That(html)
            .Contains("<h3>Crust</h3>")
            .And.Contains("<strong>2 cups</strong>")
            .And.Contains("<strong>6</strong>");
        await Assert.That(html).Contains("Instructions</h2>");
        await Assert
            .That(html)
            .Contains(
                "<ol class=\"steps\" role=\"list\" start=\"1\"><li>Roll.</li><li>Bake.</li></ol>"
            );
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
        using var site = CreateSite();
        const string jsonLd = "{\"@type\":\"Recipe\",\"name\":\"Pie \\u003C/script\\u003E\"}";
        StubPublicRecipe(site, CreatePieRecipe(), jsonLd);

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains($"<script type=\"application/ld+json\">{jsonLd}</script>");
        await Assert.That(Regex.Matches(html, "<script").Count).IsEqualTo(1);
        await Assert.That(Regex.Matches(html, "</script>").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Html_in_a_title_step_note_section_or_cookbook_name_is_shown_as_text()
    {
        using var site = CreateSite();
        var recipe = CreatePieRecipe() with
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
            IngredientGroups =
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [new IngredientLine(Guid.NewGuid(), "2 <u>cups</u>", null, null, null)]
                ),
            ],
        } with
        {
            Notes = ["<a href=\"javascript:alert(3)\">note</a>"],
        };
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipe>()
            .RespondWith(Result.Ok(new PublicRecipePage("<i>Book</i>", recipe, "{}")));

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}/{PieId}"));

        await Assert.That(html).Contains("&lt;img src=x onerror=alert(1)&gt;");
        await Assert.That(html).Contains("&lt;b&gt;Part&lt;/b&gt;");
        await Assert.That(html).Contains("&lt;/script&gt;&lt;script&gt;alert(2)");
        await Assert.That(html).Contains("&lt;a href=&quot;javascript:alert(3)&quot;&gt;note");
        await Assert.That(html).Contains("&lt;i&gt;Book&lt;/i&gt;");
        await Assert.That(html).Contains("&lt;u&gt;cups&lt;/u&gt;").And.DoesNotContain("<u>");
        await Assert.That(html).DoesNotContain("<img src=x").And.DoesNotContain("<b>Part");
        await Assert.That(Regex.Matches(html, "<script").Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_source_address_is_linked_only_for_http_and_https_and_the_link_gives_no_referrer()
    {
        async Task<string> ReadPageWithSourceAsync(string address)
        {
            using var site = CreateSite();
            StubPublicRecipe(
                site,
                CreatePieRecipe() with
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
            return await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}/{PieId}"));
        }

        var https = await ReadPageWithSourceAsync("https://www.example.com/pie?x=1");
        var script = await ReadPageWithSourceAsync("javascript:alert(1)");
        var ftp = await ReadPageWithSourceAsync("ftp://example.com/pie");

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
        using var site = CreateSite();
        StubPublicRecipe(site, CreatePieRecipe() with { Photo = CreatePhoto(PieId) });

        var html = await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}/{PieId}"));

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
        using var site = CreateSite();
        StubPublicCookbook(
            site,
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(PieId, "Apple pie", CreatePhoto(PieId)),
                    CreateRecipeListing(SoupId, "Soup"),
                ]
            )
        );
        StubPublicRecipe(site, CreatePieRecipe());

        foreach (var path in new[] { $"/c/{Token}", $"/c/{Token}/{PieId}", "/c/no/page" })
        {
            var response = await site.CreateClient().GetAsync(path);
            var style = MatchStyleBlock().Match(await ReadHtmlAsync(response)).Groups[1].Value;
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
            await Assert
                .That(GetCacheDirectives(response))
                .IsEquivalentTo(
                    response.IsSuccessStatusCode ? new[] { "no-cache", "private" } : ["no-store"]
                );
            await Assert
                .That(response.Headers.GetValues("Content-Security-Policy"))
                .IsEquivalentTo([
                    $"default-src 'none'; img-src 'self'; font-src 'self'; style-src 'sha256-{hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
                ]);
            await Assert
                .That(await ReadHtmlAsync(response))
                .Contains("<meta name=\"robots\" content=\"noindex, nofollow\">");
            await Assert
                .That(Regex.IsMatch(await ReadHtmlAsync(response), @"<[^>]*\sstyle="))
                .IsFalse();
        }
    }

    [Test]
    public async Task The_pages_are_read_with_no_account_and_the_token_is_what_the_message_carries()
    {
        using var site = CreateSite();
        StubPublicCookbook(site, CreateCookbookPage("Weeknights", []));
        StubPublicRecipe(site, CreatePieRecipe());

        await site.CreateClient().GetAsync($"/c/{Token}");
        await site.CreateClient().GetAsync($"/c/{Token}/{PieId}");

        var sent = site.Bus.Invoked.Select(e => ((Wolverine.Envelope)e).Message).ToList();
        await Assert.That(sent.OfType<ReadPublicCookbook>().Single().Token).IsEqualTo(Token);
        await Assert
            .That(sent.OfType<ReadPublicRecipe>().Single())
            .IsEqualTo(new ReadPublicRecipe(Token, PieId, Origin));
    }

    [Test]
    public async Task A_head_request_answers_like_a_get()
    {
        using var site = CreateSite();
        StubPublicCookbook(site, CreateCookbookPage("Weeknights", []));

        var response = await site.CreateClient()
            .SendAsync(new HttpRequestMessage(HttpMethod.Head, $"/c/{Token}"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("text/html");
        await Assert.That(response.Headers.Contains("X-Robots-Tag")).IsTrue();
    }

    [Test]
    public async Task A_photo_is_the_image_with_the_long_cache_of_a_shared_photo_and_no_page_headers_beyond_the_privacy_ones()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipePhotoImage>(q =>
                q.Token == Token && q.RecipeId == PieId && q.Variant == "640.avif"
            )
            .RespondWith(Result.Ok(new Blob([1, 2, 3], "image/avif")));

        var response = await site.CreateClient()
            .GetAsync($"/c/{Token}/{PieId}/photo/640.avif?v=abc");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/avif");
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert
            .That(GetCacheDirectives(response))
            .IsEquivalentTo(["immutable", "max-age=31536000", "private"]);
        await Assert
            .That(response.Headers.GetValues("X-Content-Type-Options"))
            .IsEquivalentTo(["nosniff"]);
        await Assert
            .That(response.Headers.GetValues("Referrer-Policy"))
            .IsEquivalentTo(["no-referrer"]);
    }

    private static string ReadBook(string html)
    {
        var from = html.IndexOf("<div class=\"book ", StringComparison.Ordinal);
        return from < 0 ? "" : html[from..html.IndexOf("<h1", from, StringComparison.Ordinal)];
    }

    private static string ReadCard(string html, Guid recipeId) =>
        Regex
            .Match(html, $"<a href=\"/c/{Token}/{recipeId}\">.*?</a>", RegexOptions.Singleline)
            .Value;

    private static async Task<string> ReadCookbookAsync(PublicCookbookPage page)
    {
        using var site = CreateSite();
        StubPublicCookbook(site, page);
        return await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}"));
    }

    private static async Task<string> ReadRecipeAsync(Recipe recipe)
    {
        using var site = CreateSite();
        StubPublicRecipe(site, recipe);
        return await ReadHtmlAsync(await site.CreateClient().GetAsync($"/c/{Token}/{recipe.Id}"));
    }

    private static string BuildPreviewTag(Guid recipeId) =>
        $"<meta property=\"og:image\" content=\"{Origin}/c/{Token}/{recipeId}/";

    [Test]
    public async Task The_book_has_the_cookbooks_colour_and_the_picture_of_its_cover_recipe_which_the_link_preview_shows()
    {
        var html = await ReadCookbookAsync(
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(SoupId, "Soup", CreatePhoto(SoupId)),
                    CreateRecipeListing(PieId, "Apple pie", CreatePhoto(PieId)),
                ],
                colour: CookbookColour.Rust,
                cover: PieId
            )
        );

        await Assert
            .That(ReadBook(html))
            .Contains("<div class=\"book book-rust\" aria-hidden=\"true\">")
            .And.Contains("Weeknights")
            .And.Contains($"/c/{Token}/{PieId}/photo/")
            .And.DoesNotContain(SoupId.ToString());
        await Assert.That(html).Contains(BuildPreviewTag(PieId));
    }

    [Test]
    public async Task A_book_whose_recipe_has_no_photo_is_drawn_from_that_title_and_the_preview_takes_the_first_photo()
    {
        var html = await ReadCookbookAsync(
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(SoupId, "Soup"),
                    CreateRecipeListing(PieId, "Apple pie", CreatePhoto(PieId)),
                ],
                cover: SoupId
            )
        );

        await Assert
            .That(ReadBook(html))
            .Contains("data-recipe-cover=\"bowl\"")
            .And.DoesNotContain("<img");
        await Assert.That(html).Contains(BuildPreviewTag(PieId));
    }

    [Test]
    public async Task The_book_of_an_empty_cookbook_is_drawn_from_its_name()
    {
        var html = await ReadCookbookAsync(CreateCookbookPage("Fish on Friday", []));

        await Assert.That(ReadBook(html)).Contains("data-recipe-cover=\"fish\"");
        await Assert.That(html).Contains("0 recipes").And.Contains("No recipes yet.");
    }

    [Test]
    public async Task A_card_says_the_time_of_a_recipe_that_has_one()
    {
        var html = await ReadCookbookAsync(
            CreateCookbookPage(
                "Weeknights",
                [
                    CreateRecipeListing(SoupId, "Soup") with
                    {
                        PrepMinutes = 10,
                        CookMinutes = 15,
                    },
                    CreateRecipeListing(PieId, "Apple pie"),
                ]
            )
        );

        await Assert.That(ReadCard(html, SoupId)).Contains(">25 min<");
        await Assert.That(ReadCard(html, PieId)).Contains("Apple pie").And.DoesNotContain(" min<");
    }

    private sealed record CoverRow(string Title, string Drawing, string Colour);

    private sealed record CoverRows(IReadOnlyList<CoverRow> Rows);

    [Test]
    public async Task A_recipe_with_no_photo_has_the_drawing_and_colour_the_web_app_gives_its_title()
    {
        var file = Path.Combine(FindRoot(), "src", "fixtures", "recipe-covers.json");
        var rows = JsonSerializer
            .Deserialize<CoverRows>(await File.ReadAllTextAsync(file), JsonSerializerOptions.Web)!
            .Rows;
        var recipes = rows.Select(r => CreateRecipeListing(Guid.NewGuid(), r.Title)).ToList();

        var html = await ReadCookbookAsync(CreateCookbookPage("Weeknights", recipes));

        using var all = Assert.Multiple();
        foreach (var (row, recipe) in rows.Zip(recipes))
            await Assert
                .That(ReadCard(html, recipe.Id))
                .Contains(
                    $"<span class=\"cover cover-{row.Colour}\" data-recipe-cover=\"{row.Drawing}\""
                )
                .Because($"of \"{row.Title}\"");
    }

    private static Recipe CreateRecipeWithLines(params string[] lines) =>
        CreatePieRecipe() with
        {
            IngredientGroups =
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [.. lines.Select(l => new IngredientLine(Guid.NewGuid(), l, null, null, null))]
                ),
            ],
        };

    [Test]
    public async Task The_amount_of_an_ingredient_line_is_set_apart_and_the_line_reads_as_it_was_written()
    {
        using var site = CreateSite();
        StubPublicRecipe(
            site,
            CreateRecipeWithLines("2 cups flour", "Salt and pepper", "1 cup(packed) sugar")
        );

        var html = await (
            await site.CreateClient().GetAsync($"/c/{Token}/{PieId}")
        ).Content.ReadAsStringAsync();

        await Assert.That(html).Contains("<ul class=\"ingredients amounts\" role=\"list\">");
        await Assert.That(html).Contains("<li><strong>2 cups</strong> <span>flour</span></li>");
        await Assert.That(html).Contains("<li><span>Salt and pepper</span></li>");
        await Assert
            .That(html)
            .Contains("<li><strong>1 cup</strong><span>(packed) sugar</span></li>");
    }

    [Test]
    public async Task A_recipe_with_a_long_amount_has_a_wider_column_for_all_its_amounts()
    {
        var html = await ReadRecipeAsync(
            CreateRecipeWithLines("2 tablespoons lemon juice", "1 tsp salt")
        );

        await Assert.That(html).Contains("<ul class=\"ingredients amounts wide-amounts\"");
    }

    [Test]
    public async Task A_recipe_whose_lines_have_no_amounts_has_no_column_for_them()
    {
        var html = await ReadRecipeAsync(CreateRecipeWithLines("Salt", "Pepper"));

        await Assert.That(html).Contains("<ul class=\"ingredients\" role=\"list\">");
        await Assert.That(html).DoesNotContain("<strong>");
    }

    [Test]
    public async Task The_step_numbers_count_on_through_the_groups()
    {
        static StepGroup CreateGroup(string name, params string[] steps) =>
            new(Guid.NewGuid(), name, [.. steps.Select(t => new Step(Guid.NewGuid(), t))]);

        var html = await ReadRecipeAsync(
            CreatePieRecipe() with
            {
                StepGroups = [CreateGroup("Crust", "a", "b"), CreateGroup("Fill", "c", "d", "e")],
            }
        );

        await Assert
            .That(html)
            .Contains("start=\"1\"><li>a</li>")
            .And.Contains("start=\"3\"><li>c</li>");
    }

    [Test]
    [Arguments(null, null)]
    [Arguments(45, null)]
    [Arguments(120, "2 hr")]
    public async Task The_total_is_shown_only_when_the_recipe_states_one_that_is_not_prep_and_cook_added_up(
        int? stated,
        string? shown
    )
    {
        var html = await ReadRecipeAsync(
            CreatePieRecipe() with
            {
                PrepMinutes = 10,
                CookMinutes = 35,
                TotalMinutes = stated,
            }
        );

        if (shown is null)
            await Assert.That(html).DoesNotContain("<dt>Total</dt>");
        else
            await Assert.That(html).Contains($"<dt>Total</dt><dd>{shown}</dd>");
    }

    [Test]
    [Arguments("inter-latin-wght-normal.woff2")]
    [Arguments("bricolage-grotesque-latin-opsz-normal.woff2")]
    public async Task A_font_of_the_pages_is_served_for_a_year_to_anyone_at_an_address_that_carries_its_hash(
        string name
    )
    {
        using var site = CreateSite();
        StubPublicCookbook(site, CreateCookbookPage("Weeknights", []));
        var client = site.CreateClient();

        var response = await client.GetAsync($"/c/fonts/{name}");
        var head = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Head, $"/c/fonts/{name}")
        );
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var html = await ReadHtmlAsync(await client.GetAsync($"/c/{Token}"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(head.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("font/woff2");
        await Assert.That(Encoding.ASCII.GetString(bytes, 0, 4)).IsEqualTo("wOF2");
        await Assert
            .That(GetCacheDirectives(response))
            .IsEquivalentTo(["immutable", "max-age=31536000", "public"]);
        await Assert
            .That(response.Headers.GetValues("X-Content-Type-Options"))
            .IsEquivalentTo(["nosniff"]);
        await Assert
            .That(html)
            .Contains(
                $"url(/c/fonts/{name}?v={Convert.ToHexStringLower(SHA256.HashData(bytes))[..16]})"
            );
    }

    [Test]
    public async Task The_pages_colours_are_those_of_the_web_apps_theme_in_both_themes()
    {
        var theme = await File.ReadAllTextAsync(
            Path.Combine(FindRoot(), "src", "web", "src", "theme.css")
        );
        var html = await ReadCookbookAsync(CreateCookbookPage("Weeknights", []));
        var sheet = MatchStyleBlock().Match(html).Groups[1].Value;

        var appLight = ReadVariables(theme, @"^:root,\s*\.light\s*\{(.*?)^\}");
        var appDark = OverlayVariables(appLight, ReadVariables(theme, @"^\.dark\s*\{(.*?)^\}"));
        var pageLight = ReadVariables(sheet, @"^:root\{(.*?)\}");
        var pageDark = OverlayVariables(
            pageLight,
            ReadVariables(sheet, @"@media\(prefers-color-scheme:dark\)\{:root\{(.*?)\}")
        );

        await Assert.That(pageLight.Keys).Contains("--kf-ground");
        using var all = Assert.Multiple();
        foreach (var name in pageLight.Keys)
        {
            await Assert
                .That(ResolveValue(pageLight, name))
                .IsEqualTo(ResolveValue(appLight, name))
                .Because($"of {name} in the light theme");
            await Assert
                .That(ResolveValue(pageDark, name))
                .IsEqualTo(ResolveValue(appDark, name))
                .Because($"of {name} in the dark theme");
        }
    }

    private static Dictionary<string, string> ReadVariables(string css, string block) =>
        Regex
            .Matches(
                Regex
                    .Match(css, block, RegexOptions.Multiline | RegexOptions.Singleline)
                    .Groups[1]
                    .Value,
                @"(--kf-[\w-]+)\s*:\s*([^;}]+)"
            )
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

    private static Dictionary<string, string> OverlayVariables(
        Dictionary<string, string> under,
        Dictionary<string, string> over
    ) => under.Concat(over).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Last().Value);

    private static string? ResolveValue(Dictionary<string, string> variables, string name) =>
        variables.TryGetValue(name, out var value)
            ? Regex.Replace(value, @"var\((--[\w-]+)\)", m =>
                ResolveValue(variables, m.Groups[1].Value)!
            )
            : null;

    [Test]
    [Arguments("")]
    [Arguments("/{p}")]
    [Arguments("/{r}/photo/320.avif")]
    public async Task Every_way_of_not_being_there_is_one_404_page_that_is_not_stored(string rest)
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<ReadPublicCookbook>()
            .RespondWith(Result.Fail<PublicCookbookPage>(new NoSuchPublicPage()));
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipe>()
            .RespondWith(Result.Fail<PublicRecipePage>(new NoSuchPublicPage()));
        site.Bus.WhenInvokedMessageOf<ReadPublicRecipePhotoImage>()
            .RespondWith(Result.Fail<Blob>(new NoSuchPublicPage()));

        var response = await site.CreateClient()
            .GetAsync(
                $"/c/{Token}{rest.Replace("{p}", PieId.ToString()).Replace("{r}", PieId.ToString())}"
            );
        var html = await ReadHtmlAsync(response);

        await ExpectNotHere(response, html);
    }

    [Test]
    [Arguments("/c/not-a-token/not-a-guid")]
    [Arguments("/c/x/y/z/w")]
    [Arguments("/c/")]
    [Arguments("/c/fonts/other.woff2")]
    [Arguments("/c/fonts/OFL-inter.txt")]
    public async Task An_address_under_c_that_is_no_page_is_the_same_404_page_and_asks_nothing(
        string path
    )
    {
        using var site = CreateSite();

        var response = await site.CreateClient().GetAsync(path);

        await ExpectNotHere(response, await ReadHtmlAsync(response));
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
        await Assert.That(GetCacheDirectives(response)).IsEquivalentTo(["no-store"]);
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
