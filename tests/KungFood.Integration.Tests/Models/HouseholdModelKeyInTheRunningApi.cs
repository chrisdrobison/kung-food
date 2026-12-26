using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Aspire.Hosting.ApplicationModel;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Repositories;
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
        var householdId = await RegisterAsync(sam);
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

    private async Task<string?> OpenKeyAsync(Guid householdId, byte[] sealingKey)
    {
        await using var services = await ApplicationHost.Build(System, sealingKey);
        await using var scope = services.CreateAsyncScope();
        var stored = await scope
            .ServiceProvider.GetRequiredService<IHouseholdModelKeyRepository>()
            .FindAsync(householdId);
        return stored?.Secret?.Value;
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

    private static async Task<Guid> RegisterAsync(Browser browser)
    {
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new { email = $"sam.{Guid.NewGuid():N}@example.com", displayName = "Sam" }
        );
        var finish = await browser.Post(
            "/api/auth/register/finish",
            new SoftwareAuthenticator().Register(
                await begin.Content.ReadAsStringAsync(),
                browser.Origin
            )
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var households = await browser.Get("/api/households");
        return (await households.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }
}
