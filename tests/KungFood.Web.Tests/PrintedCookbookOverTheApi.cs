using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The print page and nothing behind it: the answer is stubbed at the bus (EdgeOnlySite). What is printed, and from whom, is tested on
/// Postgres, in KungFood.Integration.Tests/Cookbooks/PrintingACookbook. Here is the HTML, its headers and its refusals.
/// </summary>
public partial class PrintedCookbookOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid CookbookId = Guid.NewGuid();
    private static readonly Guid AntsId = Guid.NewGuid();
    private static readonly Guid BeansId = Guid.NewGuid();
    private static readonly Guid ChiliId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);
    private static readonly string Address =
        $"/api/households/{Household}/cookbooks/{CookbookId}/print";

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex MatchStyleBlock();

    [GeneratedRegex("<script>(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex MatchScriptBlock();

    [GeneratedRegex(@">\s+<")]
    private static partial Regex MatchWhitespaceBetweenTags();

    private static Recipe CreateRecipe(Guid id, string title, RecipePhoto? photo = null) =>
        new(
            id,
            title,
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    "Sauce",
                    [new IngredientLine(Guid.NewGuid(), $"2 cups of {title}", null, null, null)]
                ),
            ],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [new Step(Guid.NewGuid(), $"Cook {title}."), new Step(Guid.NewGuid(), "Serve.")]
                ),
            ],
            Day,
            Day,
            1,
            Photo: photo
        )
        {
            Yield = new RecipeYield(new Rational(4), null, "servings"),
            PrepMinutes = 15,
            CookMinutes = 45,
            Notes = ["Serve warm."],
        };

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
                CreatePhotoVariant(320, 240, PhotoVariantFormat.WebP),
                CreatePhotoVariant(640, 480, PhotoVariantFormat.Avif),
                CreatePhotoVariant(640, 480, PhotoVariantFormat.WebP),
                CreatePhotoVariant(1280, 960, PhotoVariantFormat.WebP),
            ]
        );

    private static PhotoVariant CreatePhotoVariant(
        int edge,
        int height,
        PhotoVariantFormat format
    ) => new(edge, edge, height, format, new BlobId(Guid.NewGuid()), 10);

    private static PrintableCookbook CreatePrintedCookbook(
        string name = "Weeknights",
        params Recipe[] recipes
    )
    {
        var all =
            recipes.Length > 0
                ? recipes
                :
                [
                    CreateRecipe(AntsId, "Ants"),
                    CreateRecipe(BeansId, "Beans"),
                    CreateRecipe(ChiliId, "Chili"),
                ];
        return new PrintableCookbook(
            new Cookbook(
                CookbookId,
                name,
                recipes.Length > 0 ? null : "Quick and kind.",
                Day,
                Day,
                [all[0].Id],
                recipes.Length > 0
                    ? []
                    : [new CookbookSection(Guid.NewGuid(), "Desserts", [BeansId, ChiliId])]
            ),
            all
        );
    }

    private static void StubPrintedCookbook(EdgeOnlySite site, PrintableCookbook printed) =>
        site
            .Bus.WhenInvokedMessageOf<GetPrintableCookbook>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(Result.Ok(printed));

    /// <summary>Reads the HTML with void elements and inter-tag whitespace normalised.</summary>
    private static async Task<string> ReadHtmlAsync(HttpResponseMessage response) =>
        MatchWhitespaceBetweenTags()
            .Replace((await response.Content.ReadAsStringAsync()).Replace(" />", ">"), "><");

    [Test]
    public async Task The_page_has_a_title_page_a_numbered_contents_that_links_each_recipe_and_a_page_per_recipe()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        StubPrintedCookbook(site, CreatePrintedCookbook());

        var response = await site.CreateClient(Sam).GetAsync(Address);
        var html = await ReadHtmlAsync(response);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.ToString())
            .IsEqualTo("text/html; charset=utf-8");
        await Assert.That(html).Contains("<title>Weeknights</title>");
        await Assert
            .That(html)
            .Contains("<h1>Weeknights</h1>")
            .And.Contains("Quick and kind.")
            .And.Contains("3 recipes");
        await Assert.That(html).Contains("<h2>Contents</h2>");
        var contents = html[html.IndexOf("<h2>Contents</h2>", StringComparison.Ordinal)..];
        var one = contents.IndexOf(
            "<a href=\"#recipe-1\"><span>1</span> Ants</a>",
            StringComparison.Ordinal
        );
        var desserts = contents.IndexOf("<h3>Desserts</h3>", StringComparison.Ordinal);
        var two = contents.IndexOf(
            "<a href=\"#recipe-2\"><span>2</span> Beans</a>",
            StringComparison.Ordinal
        );
        var three = contents.IndexOf(
            "<a href=\"#recipe-3\"><span>3</span> Chili</a>",
            StringComparison.Ordinal
        );
        await Assert.That(one).IsGreaterThan(-1);
        await Assert.That(one).IsLessThan(desserts);
        await Assert.That(desserts).IsLessThan(two);
        await Assert.That(two).IsLessThan(three);
        foreach (var (n, title) in new[] { (1, "Ants"), (2, "Beans"), (3, "Chili") })
            await Assert
                .That(html)
                .Contains($"<article class=\"recipe\" id=\"recipe-{n}\">")
                .And.Contains($"<h2><span>{n}</span> {title}</h2>")
                .And.Contains($"<li>2 cups of {title}</li>")
                .And.Contains($"<li>Cook {title}.</li>");
        await Assert.That(Regex.Matches(html, "<article ").Count).IsEqualTo(3);
        await Assert
            .That(html)
            .Contains("<h4>Sauce</h4>")
            .And.Contains("<dt>Yield</dt><dd>4 servings</dd>")
            .And.Contains("<dt>Total</dt><dd>1 hr</dd>")
            .And.Contains("<p>Serve warm.</p>");
        var part = html.IndexOf("<h2 class=\"part\">Desserts</h2>", StringComparison.Ordinal);
        await Assert
            .That(part)
            .IsGreaterThan(html.IndexOf("id=\"recipe-2\"", StringComparison.Ordinal));
        await Assert
            .That(part)
            .IsLessThan(html.IndexOf("<h2><span>2</span>", StringComparison.Ordinal));
        await Assert.That(Regex.Matches(html, "class=\"part\"").Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_single_recipe_is_counted_in_the_singular()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        StubPrintedCookbook(site, CreatePrintedCookbook("Solo", CreateRecipe(AntsId, "Ants")));

        var html = await ReadHtmlAsync(await site.CreateClient(Sam).GetAsync(Address));

        await Assert.That(html).Contains("1 recipe<").And.DoesNotContain("<h3>Desserts</h3>");
    }

    [Test]
    public async Task A_ready_photo_is_one_eager_image_from_the_household_photo_endpoint_and_photos_false_leaves_it_out()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        StubPrintedCookbook(
            site,
            CreatePrintedCookbook("Photos", CreateRecipe(AntsId, "Ants", CreatePhoto(AntsId)))
        );

        var with = await ReadHtmlAsync(await site.CreateClient(Sam).GetAsync(Address));
        var without = await ReadHtmlAsync(
            await site.CreateClient(Sam).GetAsync(Address + "?photos=false")
        );

        await Assert
            .That(with)
            .Contains(
                $"src=\"/api/households/{Household}/recipes/{AntsId}/photo/640.webp?v=11111111111111111111111111111111\""
            )
            .And.Contains("loading=\"eager\"")
            .And.Contains("Leave out photos");
        await Assert.That(Regex.Matches(with, "<img ").Count).IsEqualTo(1);
        await Assert.That(without).DoesNotContain("<img ").And.Contains("Show photos");
    }

    [Test]
    public async Task The_bar_has_a_print_button_a_toggle_and_the_line_about_saving_a_pdf()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        StubPrintedCookbook(site, CreatePrintedCookbook());

        var html = await ReadHtmlAsync(await site.CreateClient(Sam).GetAsync(Address));

        await Assert.That(html).Contains("<button type=\"button\" id=\"print\">Print</button>");
        await Assert.That(html).Contains("To save a PDF, choose Save as PDF in the print dialog.");
    }

    [Test]
    public async Task Html_in_a_title_or_name_is_shown_as_text()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        StubPrintedCookbook(
            site,
            CreatePrintedCookbook("<i>Book</i>", CreateRecipe(AntsId, "<script>alert(1)</script>"))
        );

        var html = await ReadHtmlAsync(await site.CreateClient(Sam).GetAsync(Address));

        await Assert
            .That(html)
            .Contains("&lt;i&gt;Book&lt;/i&gt;")
            .And.Contains("&lt;script&gt;alert(1)&lt;/script&gt;");
        await Assert.That(html).DoesNotContain("<i>Book").And.DoesNotContain("<script>alert");
        await Assert.That(Regex.Matches(html, "<script").Count).IsEqualTo(1);
    }

    [Test]
    public async Task The_page_sends_the_privacy_headers_and_a_content_security_policy_that_allows_its_one_style_and_one_script_by_hash()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        StubPrintedCookbook(site, CreatePrintedCookbook());

        var response = await site.CreateClient(Sam).GetAsync(Address);
        var html = await ReadHtmlAsync(response);
        var style = MatchStyleBlock().Match(html).Groups[1].Value;
        var script = MatchScriptBlock().Match(html).Groups[1].Value;
        string Hash(string text) =>
            Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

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
            .That(response.Headers.CacheControl!.ToString().Split(", ").Order())
            .IsEquivalentTo(["no-cache", "private"]);
        await Assert
            .That(response.Headers.GetValues("Content-Security-Policy"))
            .IsEquivalentTo([
                $"default-src 'none'; img-src 'self'; style-src 'sha256-{Hash(style)}'; script-src 'sha256-{Hash(script)}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'",
            ]);
        await Assert.That(script).Contains("window.print()");
    }

    [Test]
    public async Task A_signed_out_request_is_refused()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().GetAsync(Address);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task No_such_cookbook_is_a_404_problem()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPrintableCookbook>()
            .RespondWith(Result.Fail<PrintableCookbook>(new NoSuchCookbook()));

        var response = await site.CreateClient(Sam).GetAsync(Address);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-cookbook");
    }
}
