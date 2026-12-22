using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Imports;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool that starts an import and waits for it, with nothing behind it: StartImport and AwaitImport are stubbed at the bus
/// (EdgeOnlySite). What an import does is tested on Postgres, in KungFood.Integration.Tests/Imports.
/// </summary>
public class McpImportingARecipeOverTheApi
{
    private static readonly Guid ImportId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private static string ReviewUrl => $"{StubbedWebRootSite.Origin}/recipes/import/{ImportId}";

    private static Import CreateImport(
        ImportStatus status,
        ImportDraft? draft = null,
        ImportFailure? failure = null,
        IReadOnlyList<FoundRecipe>? found = null,
        ImportSourceKind kind = ImportSourceKind.Text
    ) =>
        new(
            ImportId,
            kind == ImportSourceKind.Url ? new Uri("https://recipes.example/stew") : null,
            status,
            Guid.NewGuid(),
            Day,
            failure,
            null,
            draft,
            Kind: kind,
            Found: found
        );

    private static ImportDraft CreateStewDraft(
        string[]? lines = null,
        IReadOnlyList<ImportDuplicate>? duplicates = null,
        AiFilledParts? filled = null
    ) =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Smoky lentil stew",
                Yield = "4 servings",
                IngredientGroups =
                [
                    new(null, lines ?? ["2 cups brown lentils, rinsed", "2 tbsp olive oil"]),
                    new("To finish", ["Salt, to taste"]),
                ],
                StepSections = [new(null, ["Heat the oil.", "Simmer for 25 minutes."])],
                Method = ExtractionSource.PastedText,
            }
        )! with
        {
            Duplicates = duplicates ?? [],
            AiFilled = filled ?? AiFilledParts.None,
        };

    private static (McpSite Site, string Token) CreateSiteWithImport(Import answer)
    {
        var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        site.Answer<StartImport>(Result.Ok(answer with { Status = ImportStatus.Fetched }));
        site.Answer<AwaitImport>(Result.Ok(answer));
        return (site, token);
    }

    [Test]
    public async Task The_tool_is_listed_with_the_permission_to_change_recipes_and_has_the_hints_and_words_of_an_import()
    {
        using var site = new McpSite();

        var listed = await site.ListToolsAsync(
            site.IssueToken(AccessTokenPermissions.ChangeRecipes)
        );

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "import_recipe");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsTrue();
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var description = tool.GetProperty("description").GetString()!;
        await Assert.That(description).Contains("Nothing is saved as a recipe");
        await Assert.That(description).Contains("save_recipe");
        var input = tool.GetProperty("inputSchema").ToString();
        await Assert.That(input).Contains("\"url\"").And.Contains("\"text\"");
    }

    [Test]
    public async Task A_token_that_cannot_change_recipes_is_not_offered_the_tool()
    {
        using var site = new McpSite();

        var listed = await site.ListToolsAsync(
            site.IssueToken(AccessTokenPermissions.ChangeWeekPlan)
        );

        var names = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Select(t => t.GetProperty("name").GetString());
        await Assert.That(names).DoesNotContain("import_recipe");
    }

    [Test]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    [Arguments(AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan)]
    public async Task A_token_without_the_permission_is_refused_and_nothing_is_sent(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var answer = await site.CallAsync(token, "import_recipe", new { text = "Toast" });

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<StartImport>()).IsEmpty();
        await Assert.That(site.FindSent<AwaitImport>()).IsEmpty();
    }

    [Test]
    public async Task Text_is_started_for_the_callers_household_and_awaited_for_at_most_twenty_seconds_and_a_draft_is_answered_with_what_to_review()
    {
        var (site, token) = CreateSiteWithImport(
            CreateImport(ImportStatus.Drafted, CreateStewDraft())
        );
        using var _ = site;

        var answer = await site.CallAsync(
            token,
            "import_recipe",
            new { text = "Smoky lentil stew\n\nIngredients\n2 cups lentils" }
        );

        var started = site.FindSent<StartImport>().Single();
        await Assert.That(started.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(started.Caller.AccountId).IsEqualTo(site.Account);
        await Assert.That(started.Url).IsNull();
        await Assert
            .That(started.Text)
            .IsEqualTo("Smoky lentil stew\n\nIngredients\n2 cups lentils");
        var awaited = site.FindSent<AwaitImport>().Single();
        await Assert.That(awaited.ImportId).IsEqualTo(ImportId);
        await Assert.That(awaited.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(awaited.MaxWait).IsEqualTo(TimeSpan.FromSeconds(20));

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var said = answer.Structured;
        await Assert.That(said.GetProperty("importId").GetGuid()).IsEqualTo(ImportId);
        await Assert.That(said.GetProperty("state").GetString()).IsEqualTo("drafted");
        await Assert.That(said.GetProperty("reviewUrl").GetString()).IsEqualTo(ReviewUrl);
        await Assert
            .That(said.GetProperty("next").GetString())
            .Contains(ReviewUrl)
            .And.Contains("nothing is saved until they do");
        await Assert.That(said.GetProperty("title").GetString()).IsEqualTo("Smoky lentil stew");
        await Assert.That(said.GetProperty("yield").GetString()).IsEqualTo("4 servings");
        var groups = said.GetProperty("ingredientGroups");
        await Assert.That(groups.GetArrayLength()).IsEqualTo(2);
        await Assert.That(groups[0].GetProperty("name").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(groups[0].GetProperty("lines").EnumerateArray().Select(l => l.GetString()!))
            .IsEquivalentTo(["2 cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert.That(groups[1].GetProperty("name").GetString()).IsEqualTo("To finish");
        var steps = said.GetProperty("stepGroups").EnumerateArray().Single();
        await Assert
            .That(steps.GetProperty("steps").EnumerateArray().Select(s => s.GetString()!))
            .IsEquivalentTo(["Heat the oil.", "Simmer for 25 minutes."]);
        await Assert.That(said.GetProperty("unsureLines").GetArrayLength()).IsEqualTo(0);
        await Assert.That(said.GetProperty("modelFilled").GetBoolean()).IsFalse();
        await Assert.That(said.GetProperty("resembles").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(answer.Text).Contains(ReviewUrl).And.Contains("Smoky lentil stew");
    }

    [Test]
    public async Task A_web_address_is_started_as_the_url_and_a_page_the_model_filled_is_marked()
    {
        var (site, token) = CreateSiteWithImport(
            CreateImport(
                ImportStatus.Drafted,
                CreateStewDraft(filled: new AiFilledParts(false, true, false)),
                kind: ImportSourceKind.Url
            )
        );
        using var _ = site;

        var answer = await site.CallAsync(
            token,
            "import_recipe",
            new { url = "https://recipes.example/stew" }
        );

        var started = site.FindSent<StartImport>().Single();
        await Assert.That(started.Url).IsEqualTo("https://recipes.example/stew");
        await Assert.That(started.Text).IsNull();
        await Assert.That(answer.Structured.GetProperty("modelFilled").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task A_line_the_parser_could_not_read_is_named_with_its_group_number_and_name()
    {
        var (site, token) = CreateSiteWithImport(
            CreateImport(ImportStatus.Drafted, CreateStewDraft(lines: ["2 eggs", "???"]))
        );
        using var _ = site;

        var answer = await site.CallAsync(token, "import_recipe", new { text = "Stew" });

        var unsure = answer.Structured.GetProperty("unsureLines").EnumerateArray().Single();
        await Assert.That(unsure.GetProperty("text").GetString()).IsEqualTo("???");
        await Assert.That(unsure.GetProperty("groupNumber").GetInt32()).IsEqualTo(1);
        await Assert.That(unsure.GetProperty("group").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(answer.Text).Contains("???");
    }

    [Test]
    public async Task A_draft_like_a_recipe_the_household_has_names_the_strongest_match()
    {
        var other = Guid.NewGuid();
        var (site, token) = CreateSiteWithImport(
            CreateImport(
                ImportStatus.Drafted,
                CreateStewDraft(
                    duplicates:
                    [
                        new ImportDuplicate(other, "Lentil stew", DuplicateReason.SameSource),
                        new ImportDuplicate(Guid.NewGuid(), "Soup", DuplicateReason.SimilarContent),
                    ]
                )
            )
        );
        using var _ = site;

        var answer = await site.CallAsync(token, "import_recipe", new { text = "Stew" });

        var resembles = answer.Structured.GetProperty("resembles");
        await Assert.That(resembles.GetProperty("id").GetGuid()).IsEqualTo(other);
        await Assert.That(resembles.GetProperty("title").GetString()).IsEqualTo("Lentil stew");
        await Assert.That(resembles.GetProperty("reason").GetString()).IsEqualTo("SameSource");
    }

    [Test]
    public async Task Text_holding_several_recipes_is_answered_with_their_titles_and_the_choice_left_to_the_member()
    {
        var (site, token) = CreateSiteWithImport(
            CreateImport(
                ImportStatus.NeedsChoice,
                found:
                [
                    new FoundRecipe(0, "Soup", 3, 2, ["1 onion"], "text"),
                    new FoundRecipe(1, "Stew", 4, 5, [], "text"),
                ]
            )
        );
        using var _ = site;

        var answer = await site.CallAsync(token, "import_recipe", new { text = "Soup and stew" });

        await Assert.That(answer.IsToolError).IsFalse();
        await Assert
            .That(answer.Structured.GetProperty("state").GetString())
            .IsEqualTo("needsChoice");
        await Assert
            .That(
                answer.Structured.GetProperty("found").EnumerateArray().Select(t => t.GetString()!)
            )
            .IsEquivalentTo(["Soup", "Stew"]);
        await Assert
            .That(answer.Structured.GetProperty("next").GetString())
            .Contains("several recipes")
            .And.Contains(ReviewUrl);
    }

    [Test]
    public async Task A_failed_import_is_a_normal_answer_with_the_reason_in_words()
    {
        var (site, token) = CreateSiteWithImport(
            CreateImport(
                ImportStatus.Failed,
                failure: ImportFailure.NotAWebPage,
                kind: ImportSourceKind.Url
            )
        );
        using var _ = site;

        var answer = await site.CallAsync(
            token,
            "import_recipe",
            new { url = "https://recipes.example/stew" }
        );

        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Structured.GetProperty("state").GetString()).IsEqualTo("failed");
        await Assert
            .That(answer.Structured.GetProperty("failure").GetString())
            .IsEqualTo("The address did not give a web page.");
        await Assert
            .That(answer.Structured.GetProperty("next").GetString())
            .Contains("failed")
            .And.Contains(ReviewUrl);
    }

    [Test]
    [Arguments(ImportStatus.Queued)]
    [Arguments(ImportStatus.Fetched)]
    public async Task An_import_still_being_read_when_the_wait_ends_is_answered_as_reading_with_where_it_will_appear(
        ImportStatus status
    )
    {
        var (site, token) = CreateSiteWithImport(CreateImport(status, kind: ImportSourceKind.Url));
        using var _ = site;

        var answer = await site.CallAsync(
            token,
            "import_recipe",
            new { url = "https://recipes.example/stew" }
        );

        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Structured.GetProperty("state").GetString()).IsEqualTo("reading");
        await Assert
            .That(answer.Structured.GetProperty("reviewUrl").GetString())
            .IsEqualTo(ReviewUrl);
        await Assert
            .That(answer.Structured.GetProperty("next").GetString())
            .Contains("still reading");
    }

    [Test]
    [Arguments("both")]
    [Arguments("neither")]
    [Arguments("blank")]
    public async Task Both_or_neither_of_url_and_text_is_a_tool_error_and_nothing_is_sent(
        string case_
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        object arguments = case_ switch
        {
            "both" => new { url = "https://recipes.example/stew", text = "Stew" },
            "blank" => new { url = " ", text = "" },
            _ => new { },
        };

        var answer = await site.CallAsync(token, "import_recipe", arguments);

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert
            .That(answer.Text)
            .Contains("url or text")
            .And.Contains("Nothing was imported.");
        await Assert.That(site.FindSent<StartImport>()).IsEmpty();
        await Assert.That(site.FindSent<AwaitImport>()).IsEmpty();
    }

    [Test]
    public async Task Each_refusal_to_start_is_a_tool_error_that_says_nothing_was_imported_and_nothing_is_awaited()
    {
        (IError Refusal, string[] Expected)[] refusals =
        [
            (
                new ImportUrlInvalid(),
                [
                    "url must be a full http or https address such as https://example.com/recipe",
                    "Nothing was imported.",
                ]
            ),
            (new ImportTextInvalid(), ["100,000", "Nothing was imported."]),
            (new ImportSourceAmbiguous(), ["Send url or text, not both. Nothing was imported."]),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
            site.Answer<StartImport>(Result.Fail<Import>(refusal));

            var answer = await site.CallAsync(
                token,
                "import_recipe",
                new { url = "ftp://example.com/x" }
            );

            await Assert.That(answer.IsToolError).IsTrue();
            foreach (var part in expected)
                await Assert.That(answer.Text).Contains(part);
            await Assert.That(site.FindSent<AwaitImport>()).IsEmpty();
        }
    }
}
