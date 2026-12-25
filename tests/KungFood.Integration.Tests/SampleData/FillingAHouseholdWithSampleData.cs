using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.SampleData;

[NotInParallel("sample-data")]
public class FillingAHouseholdWithSampleData
{
    private const string Resource = "sample-data";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_sample_data_resource_fills_a_household_and_adds_nothing_the_second_time()
    {
        await StartSampleDataAsync();
        using var browser = await SignInAsync("households.json", data =>
            data.GetProperty("households")[0]
        );
        var household = $"/api/households/{await BrowserAccounts.GetHouseholdIdAsync(browser)}";
        var today = DateOnly.FromDateTime(DateTime.Now);
        var week =
            $"{household}/week-plans/{today.AddDays(-(((int)today.DayOfWeek + 6) % 7)):yyyy-MM-dd}";

        await Eventually.MustHoldAsync(
            () => HasProcessedPhotoAsync(browser, household),
            "a processed recipe photo"
        );
        var recipes = await CountRecipesAsync(browser, household);
        var meals = await CountMealsAsync(browser, week);
        var items = await CountShoppingItemsAsync(browser, household);
        await Assert.That(recipes).IsGreaterThan(0);
        await Assert.That(meals).IsGreaterThan(0);
        await Assert.That(items).IsGreaterThan(0);

        await StartSampleDataAsync();

        await Assert.That(await CountRecipesAsync(browser, household)).IsEqualTo(recipes);
        await Assert.That(await CountMealsAsync(browser, week)).IsEqualTo(meals);
        await Assert.That(await CountShoppingItemsAsync(browser, household)).IsEqualTo(items);
    }

    [Test]
    public async Task The_generate_command_fills_a_household_up_to_the_numbers_asked_for()
    {
        await GenerateRecipesAsync(recipes: 12, cookbooks: 2, photoPercent: 0);
        using var browser = await SignInAsync("large-household.json", data =>
            data.GetProperty("account")
        );
        var household = $"/api/households/{await BrowserAccounts.GetHouseholdIdAsync(browser)}";
        await Assert.That(await CountRecipesAsync(browser, household)).IsEqualTo(12);

        await GenerateRecipesAsync(recipes: 20, cookbooks: 3, photoPercent: 10);

        var recipes = (await ReadAsync(browser, $"{household}/recipes")).EnumerateArray().ToList();
        await Assert.That(recipes.Count).IsEqualTo(20);
        await Assert
            .That(
                recipes.Count(r =>
                    r.TryGetProperty("photo", out var photo)
                    && photo.ValueKind == JsonValueKind.Object
                )
            )
            .IsEqualTo(2);
        await Assert.That(recipes.All(r => r.GetProperty("tags").GetArrayLength() > 0)).IsTrue();
        var cookbooks = await ReadAsync(browser, $"{household}/cookbooks");
        await Assert.That(cookbooks.GetArrayLength()).IsEqualTo(3);
    }

    private Task StartSampleDataAsync() =>
        RunSampleDataAsync(KnownResourceCommands.StartCommand, new InteractionInputCollection([]));

    /// <summary>Runs the pop-up's command with the answers a person would type.</summary>
    private Task GenerateRecipesAsync(int recipes, int cookbooks, int photoPercent) =>
        RunSampleDataAsync(
            GenerateRecipesCommand.Name,
            new InteractionInputCollection([
                CreateAnswer(GenerateRecipesCommand.Recipes, recipes),
                CreateAnswer(GenerateRecipesCommand.Cookbooks, cookbooks),
                CreateAnswer(GenerateRecipesCommand.PhotoPercent, photoPercent),
            ])
        );

    private static InteractionInput CreateAnswer(string name, int value) =>
        new()
        {
            Name = name,
            InputType = InputType.Number,
            Value = value.ToString(),
        };

    /// <summary>Runs a command of the resource as the dashboard does and waits for that run to succeed.</summary>
    private async Task RunSampleDataAsync(string command, InteractionInputCollection answers)
    {
        System.App.ResourceNotifications.TryGetCurrentState(Resource, out var before);
        var previousFinish = before?.Snapshot.StopTimeStamp ?? DateTime.MinValue;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

        var started = await System.App.ResourceCommands.ExecuteCommandAsync(
            Resource,
            command,
            answers,
            timeout.Token
        );
        await Assert.That(started.Success).IsTrue();
        var finished = await System.App.ResourceNotifications.WaitForResourceAsync(
            Resource,
            e =>
                KnownResourceStates.TerminalStates.Contains(e.Snapshot.State?.Text)
                && e.Snapshot.StopTimeStamp > previousFinish,
            timeout.Token
        );

        await Assert.That(finished.Snapshot.ExitCode).IsEqualTo(0);
    }

    /// <summary>Signs in as a sample account, read from the tool's own data.</summary>
    private async Task<Browser> SignInAsync(string file, Func<JsonElement, JsonElement> findAccount)
    {
        using var data = JsonDocument.Parse(
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "SampleData", file))
        );
        var account = findAccount(data.RootElement);
        var browser = System.CreateBrowser();
        var signedIn = await browser.Post(
            "/api/auth/sign-in/password",
            new
            {
                email = account.GetProperty("email").GetString(),
                password = account.GetProperty("password").GetString(),
            }
        );
        await Assert.That(signedIn.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return browser;
    }

    private static async Task<JsonElement> ReadAsync(Browser browser, string path)
    {
        var response = await browser.Get(path);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<bool> HasProcessedPhotoAsync(Browser browser, string household) =>
        (await ReadAsync(browser, $"{household}/recipes"))
            .EnumerateArray()
            .Any(recipe =>
                recipe.TryGetProperty("photo", out var photo)
                && photo.ValueKind == JsonValueKind.Object
                && photo.GetProperty("state").GetString() == "Ready"
            );

    private static async Task<int> CountRecipesAsync(Browser browser, string household) =>
        (await ReadAsync(browser, $"{household}/recipes")).GetArrayLength();

    private static async Task<int> CountMealsAsync(Browser browser, string week) =>
        (await ReadAsync(browser, week)).GetProperty("meals").GetArrayLength();

    private static async Task<int> CountShoppingItemsAsync(Browser browser, string household) =>
        (await ReadAsync(browser, $"{household}/shopping-list"))
            .GetProperty("aisles")
            .EnumerateArray()
            .Sum(aisle => aisle.GetProperty("items").GetArrayLength());
}
