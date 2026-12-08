using System.Net;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;

namespace KungFood.Web.Tests;

public class ImportEndpoints
{
    [Test]
    [Arguments("POST", "")]
    [Arguments("GET", "/9d8f0a58-0b4e-4a37-9c5b-2a3f6a1c7e10")]
    public async Task The_import_endpoints_refuse_a_signed_out_request(string method, string path)
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/imports{path}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Every_state_and_failure_has_a_contract_value_and_a_sentence_and_no_two_share_one()
    {
        var sentences = Enum.GetValues<ImportFailure>().Select(f => f.Sentence()).ToList();
        var snapshot = new PageSnapshot(
            new BlobId(Guid.NewGuid()),
            new Uri("https://recipes.example/pie"),
            DateTimeOffset.UnixEpoch,
            "ab",
            "text/html",
            3
        );

        var details = Enum.GetValues<ImportStatus>()
            .Select(status =>
                new Import(
                    Guid.NewGuid(),
                    new Uri("https://recipes.example/pie"),
                    status,
                    Guid.NewGuid(),
                    DateTimeOffset.UnixEpoch,
                    status == ImportStatus.Failed ? ImportFailure.TooLarge : null,
                    status == ImportStatus.Fetched ? snapshot : null
                ).ToDetail()
            )
            .ToList();

        await Assert.That(sentences.Distinct().Count()).IsEqualTo(sentences.Count);
        await Assert.That(sentences.All(s => s.Length > 0)).IsTrue();
        await Assert
            .That(
                Enum.GetValues<ImportFailure>()
                    .Select(f => Enum.Parse<ImportFailureCode>(f.ToString()))
            )
            .IsNotEmpty();
        await Assert
            .That(details.Select(d => d.State))
            .IsEquivalentTo([ImportState.Queued, ImportState.Fetched, ImportState.Failed]);
        await Assert.That(details.Single(d => d.State == ImportState.Fetched).Snapshot).IsNotNull();
        await Assert
            .That(details.Single(d => d.State == ImportState.Failed).Failure!.Code)
            .IsEqualTo(ImportFailureCode.TooLarge);
    }
}
