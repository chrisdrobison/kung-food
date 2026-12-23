using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The print page of one recipe and nothing behind it: the answer is stubbed at the bus. What is printed, and from whom, is tested on
/// Postgres, in KungFood.Integration.Tests/Recipes/PrintingARecipe, and what each line shows in KungFood.Specs.
/// </summary>
public class PrintedRecipeOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);
    private static readonly string Address =
        $"/api/households/{Household}/recipes/{RecipeId}/print";

    private static ShownIngredientLine CreateLine(
        string amount,
        string label,
        bool estimate = false,
        IngredientRemark remark = IngredientRemark.None
    ) => new(Guid.NewGuid(), amount, label, estimate, remark);

    private static PrintableRecipe CreatePrintedRecipe(
        Rational? factor = null,
        string title = "Pancakes",
        RecipePhoto? photo = null,
        params ShownIngredientLine[] lines
    ) =>
        new(
            new Recipe(
                RecipeId,
                title,
                [],
                [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Mix.")])],
                Day,
                Day,
                1,
                Photo: photo
            )
            {
                Yield = new RecipeYield(new Rational(4), null, "servings"),
                PrepMinutes = 15,
                CookMinutes = 45,
                Notes = ["Best warm."],
                Provenance = new RecipeProvenance(
                    new Uri("https://cooks.example/pancakes"),
                    ExtractionSource.JsonLd,
                    null,
                    Day,
                    1
                ),
            },
            factor ?? Rational.One,
            [
                new ShownIngredientGroup(
                    "Batter",
                    lines.Length > 0 ? lines : [CreateLine("3 cups", "flour")]
                ),
            ]
        );

    private static RecipePhoto CreateReadyPhoto() =>
        new(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            RecipeId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            1600,
            1200,
            RecipePhotoState.Ready,
            Guid.NewGuid(),
            Day,
            Variants: [new(640, 640, 480, PhotoVariantFormat.WebP, new BlobId(Guid.NewGuid()), 10)]
        );

    private static EdgeOnlySite CreateSite(PrintableRecipe printed)
    {
        var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPrintableRecipe>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok(printed));
        return site;
    }

    private static async Task<string> ReadPageAsync(PrintableRecipe printed, string query = "")
    {
        using var site = CreateSite(printed);
        var response = await site.CreateClient(Sam).GetAsync(Address + query);
        return Regex.Replace(
            WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).Replace(" />", ">"),
            @">\s+<",
            "><"
        );
    }

    [Test]
    public async Task The_page_has_the_title_facts_ingredients_method_notes_and_source()
    {
        var html = await ReadPageAsync(
            CreatePrintedRecipe(
                new Rational(3, 2),
                lines:
                [
                    CreateLine("3 cups", "flour"),
                    CreateLine("2 tsp", "salt", remark: IngredientRemark.TasteAndAdjust),
                    CreateLine(
                        "1 tbsp",
                        "butter, for greasing",
                        remark: IngredientRemark.NotScaled
                    ),
                    CreateLine("", "salt to taste"),
                ]
            )
        );

        await Assert
            .That(html)
            .Contains("<title>Pancakes</title>")
            .And.Contains("<h1>Pancakes</h1>")
            .And.Contains("<dt>Yield</dt><dd>6 servings</dd>")
            .And.Contains("<dt>Total</dt><dd>1 hr</dd>")
            .And.Contains("Scaled 1½×. Amounts in the method are as written.")
            .And.Contains("<h4>Batter</h4>")
            .And.Contains("<li>3 cups flour</li>")
            .And.Contains("<li>2 tsp salt<br><small>taste and adjust</small></li>")
            .And.Contains("<li>1 tbsp butter, for greasing<br><small>not scaled</small></li>")
            .And.Contains("<li>salt to taste</li>")
            .And.Contains("<li>Mix.</li>")
            .And.Contains("<p>Best warm.</p>")
            .And.Contains("From cooks.example")
            .And.Contains(">Print</button>")
            .And.Contains("To save a PDF, choose Save as PDF in the print dialog.");
        await Assert
            .That(html)
            .DoesNotContain("Contents")
            .And.DoesNotContain("~ means about")
            .And.DoesNotContain("<a ");
    }

    [Test]
    public async Task A_recipe_as_written_has_no_scaled_line()
    {
        var html = await ReadPageAsync(CreatePrintedRecipe());

        await Assert.That(html).Contains("<dd>4 servings</dd>").And.DoesNotContain("Scaled");
    }

    [Test]
    public async Task Estimated_weights_are_explained_once_after_the_ingredients()
    {
        var html = await ReadPageAsync(
            CreatePrintedRecipe(
                lines:
                [
                    CreateLine("~250 g", "flour", estimate: true),
                    CreateLine("~100 g", "sugar", estimate: true),
                ]
            )
        );

        const string note = "~ means about: the weight is estimated from averages for that food.";
        await Assert.That(Regex.Matches(html, Regex.Escape(note)).Count).IsEqualTo(1);
        await Assert
            .That(html.IndexOf(note, StringComparison.Ordinal))
            .IsGreaterThan(html.IndexOf("sugar", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_ready_photo_is_one_eager_image_and_the_toggle_keeps_the_scale_and_units()
    {
        var printed = CreatePrintedRecipe(new Rational(3, 2), photo: CreateReadyPhoto());

        var with = await ReadPageAsync(printed, "?scale=3%2F2&units=Metric");
        var without = await ReadPageAsync(printed, "?scale=3%2F2&units=Metric&photos=false");

        await Assert
            .That(with)
            .Contains(
                $"src=\"/api/households/{Household}/recipes/{RecipeId}/photo/640.webp?v=22222222222222222222222222222222\""
            )
            .And.Contains("loading=\"eager\"")
            .And.Contains(
                "<a href=\"print?scale=3%2F2&units=Metric&photos=false\">Leave out photo</a>"
            );
        await Assert.That(Regex.Matches(with, "<img ").Count).IsEqualTo(1);
        await Assert
            .That(without)
            .DoesNotContain("<img ")
            .And.Contains("<a href=\"print?scale=3%2F2&units=Metric\">Show photo</a>");
    }

    [Test]
    public async Task Html_in_a_title_is_shown_as_text()
    {
        using var site = CreateSite(CreatePrintedRecipe(title: "<script>alert(1)</script>"));

        var html = await (
            await site.CreateClient(Sam).GetAsync(Address)
        ).Content.ReadAsStringAsync();

        await Assert.That(html).Contains("&lt;script&gt;alert(1)&lt;/script&gt;");
        await Assert.That(html).DoesNotContain("<script>alert");
    }

    [Test]
    public async Task The_page_is_html_with_the_print_pages_headers()
    {
        using var site = CreateSite(CreatePrintedRecipe());

        var response = await site.CreateClient(Sam).GetAsync(Address);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.ToString())
            .IsEqualTo("text/html; charset=utf-8");
        await Assert
            .That(response.Headers.GetValues("Content-Security-Policy").Single())
            .StartsWith("default-src 'none'; img-src 'self'; style-src 'sha256-");
        await Assert
            .That(response.Headers.GetValues("X-Robots-Tag"))
            .IsEquivalentTo(["noindex, nofollow"]);
        await Assert.That(response.Headers.CacheControl!.Private).IsTrue();
    }

    [Test]
    [Arguments("", null, RecipeAmountView.Us)]
    [Arguments("?scale=3%2F2&units=Ounces", "3/2", RecipeAmountView.Ounces)]
    public async Task The_scale_and_units_reach_the_query(
        string query,
        string? scale,
        RecipeAmountView view
    )
    {
        using var site = CreateSite(CreatePrintedRecipe());

        await site.CreateClient(Sam).GetAsync(Address + query);

        var asked = (GetPrintableRecipe)
            site
                .Bus.Invoked.OfType<Envelope>()
                .Single(e => e.Message is GetPrintableRecipe)
                .Message!;
        await Assert.That((asked.Scale, asked.View)).IsEqualTo((scale, view));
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
    public async Task A_missing_recipe_and_a_scale_that_cannot_be_used_are_problems()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPrintableRecipe>(q => q.Scale == "0")
            .RespondWith(Result.Fail<PrintableRecipe>(new RecipeScaleInvalid("Not that one.")));
        site.Bus.WhenInvokedMessageOf<GetPrintableRecipe>(q => q.Scale is null)
            .RespondWith(Result.Fail<PrintableRecipe>(new NoSuchRecipe()));

        var missing = await site.CreateClient(Sam).GetAsync(Address);
        var bad = await site.CreateClient(Sam).GetAsync(Address + "?scale=0");

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(
                (await missing.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:no-such-recipe");
        await Assert.That(bad.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await bad.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:recipe-scale-invalid");
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo("Not that one.");
    }
}
