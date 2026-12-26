using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aspire.Hosting.ApplicationModel;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Repositories;
using KungFood.StandIns;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.Models;

public class HouseholdModelKeyInTheRunningApi
{
    private const string Key = "test-key-not-real";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_key_saved_over_the_api_opens_only_with_the_one_derived_from_the_data_protection_secret()
    {
        using var sam = System.CreateBrowser();
        await RegisterWithPasskeyAsync(sam, "Sam");
        var householdId = await GetHouseholdIdAsync(sam);
        var url = $"/api/households/{householdId}/model-key";

        var saved = await sam.Put(url, new { provider = "Anthropic", key = Key });
        var read = await sam.Get(url);

        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await read.Content.ReadAsStringAsync())
            .Contains("\"needsSavingAgain\":false");
        await Assert
            .That(await OpenKeyAsync(householdId, await DeriveSealingKeyAsync()))
            .IsEqualTo(Key);
    }

    [Test]
    public async Task A_households_compatible_service_answers_its_import_and_the_servers_model_is_not_asked()
    {
        const string title = "Household Key Flatbreads";
        await using var service = await StandInChatCompletions.StartAsync(
            request =>
                request.SchemaName == "IngredientLinesAnswer"
                    ? """{"lines":[]}"""
                    : $$"""{"title":"{{title}}","ingredients":[{"heading":null,"lines":["2 cups plain flour"]}],"steps":[{"heading":null,"steps":["Mix."]}]}""",
            https: true
        );
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string>
            {
                ["/flatbread"] =
                    $"<html><body><h1>{title}</h1><ul><li>2 cups plain flour</li></ul><ol><li>Mix.</li></ol></body></html>",
            }
        );
        using var sam = System.CreateBrowser();
        await RegisterWithPasskeyAsync(sam, "Sam");
        var householdId = await GetHouseholdIdAsync(sam);

        var saved = await sam.Put(
            $"/api/households/{householdId}/model-key",
            new
            {
                provider = "OpenAICompatible",
                key = Key,
                address = new Uri(service.Address, "/v1").ToString(),
                model = "household-model",
            }
        );
        var started = await sam.Post(
            $"/api/households/{householdId}/imports",
            new { url = site.BuildUrl("/flatbread").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await ImportsOverTheApi.WaitUntilSettledAsync(sam, householdId, importId);

        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert.That(service.Requests).IsNotEmpty();
        await Assert
            .That(service.Requests.Select(r => r.Authorization).Distinct())
            .IsEquivalentTo([$"Bearer {Key}"]);
        await Assert.That(System.Model.Requests.Where(r => r.UserText.Contains(title))).IsEmpty();
    }

    private async Task<string?> OpenKeyAsync(Guid householdId, byte[] sealingKey)
    {
        await using var services = await ApplicationHost.Build(System, sealingKey);
        await using var scope = services.CreateAsyncScope();
        var stored = await scope
            .ServiceProvider.GetRequiredService<IHouseholdModelKeyRepository>()
            .FindAsync(householdId);
        return stored?.Key?.Secret?.Value;
    }

    private async Task<byte[]> DeriveSealingKeyAsync()
    {
        var secret = await System
            .App.Services.GetRequiredService<DistributedApplicationModel>()
            .Resources.OfType<ParameterResource>()
            .Single(parameter => parameter.Name == "data-protection-key-secret")
            .GetValueAsync(CancellationToken.None);
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            Encoding.UTF8.GetBytes(secret!),
            32,
            info: Encoding.ASCII.GetBytes("kungfood-household-model-keys")
        );
    }
}
