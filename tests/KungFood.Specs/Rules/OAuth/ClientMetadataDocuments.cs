using System.Text;
using KungFood.Domain.OAuth;

namespace KungFood.Specs.Rules.OAuth;

public class ClientMetadataDocuments
{
    private const string Id = "https://claude.ai/oauth/client.json";

    private static ClientMetadataVerdict Read(string json) =>
        ClientMetadataRules.Read(Id, Encoding.UTF8.GetBytes(json));

    private static string BuildDocumentJson(
        string? extra = null,
        string redirects = """["https://claude.ai/api/mcp/auth_callback"]"""
    ) =>
        $$"""{"client_id":"{{Id}}","client_name":"Claude","redirect_uris":{{redirects}}{{(extra is null ? "" : "," + extra)}}}""";

    [Test]
    public async Task A_document_with_its_own_id_a_name_and_redirects_is_accepted_and_the_rest_is_ignored()
    {
        var reading = Read(
            BuildDocumentJson(
                "\"client_uri\":\"https://claude.ai\",\"grant_types\":[\"authorization_code\"],\"token_endpoint_auth_method\":\"none\""
            )
        );

        await Assert.That(reading.Document!.ClientId).IsEqualTo(Id);
        await Assert.That(reading.Document.ClientName).IsEqualTo("Claude");
        await Assert
            .That(reading.Document.RedirectUris)
            .IsEquivalentTo(["https://claude.ai/api/mcp/auth_callback"]);
    }

    [Test]
    public async Task A_document_that_names_another_client_id_is_refused()
    {
        var reading = ClientMetadataRules.Read(
            "https://claude.ai/oauth/other.json",
            Encoding.UTF8.GetBytes(BuildDocumentJson())
        );

        await Assert.That(reading.Problem).IsEqualTo(ClientMetadataProblem.ClientIdDiffers);
    }

    [Test]
    [Arguments("not json", ClientMetadataProblem.NotAJsonObject)]
    [Arguments("[1]", ClientMetadataProblem.NotAJsonObject)]
    [Arguments("\"text\"", ClientMetadataProblem.NotAJsonObject)]
    [Arguments(
        """{"client_name":"Claude","redirect_uris":["https://claude.ai/cb"]}""",
        ClientMetadataProblem.ClientIdDiffers
    )]
    public async Task A_body_that_is_not_a_document_is_refused(
        string body,
        ClientMetadataProblem problem
    )
    {
        await Assert.That(Read(body).Problem).IsEqualTo(problem);
    }

    [Test]
    [Arguments(
        """{"client_id":"https://claude.ai/oauth/client.json","redirect_uris":["https://claude.ai/cb"]}"""
    )]
    [Arguments(
        """{"client_id":"https://claude.ai/oauth/client.json","client_name":"  ","redirect_uris":["https://claude.ai/cb"]}"""
    )]
    [Arguments(
        """{"client_id":"https://claude.ai/oauth/client.json","client_name":1,"redirect_uris":["https://claude.ai/cb"]}"""
    )]
    public async Task A_document_with_no_usable_name_is_refused(string body)
    {
        await Assert.That(Read(body).Problem).IsEqualTo(ClientMetadataProblem.ClientNameMissing);
    }

    [Test]
    [Arguments("[]")]
    [Arguments("\"https://claude.ai/cb\"")]
    public async Task A_document_with_no_list_of_redirects_is_refused(string redirects)
    {
        var body =
            $$"""{"client_id":"{{Id}}","client_name":"Claude","redirect_uris":{{redirects}}}""";

        await Assert.That(Read(body).Problem).IsEqualTo(ClientMetadataProblem.RedirectUrisMissing);
        await Assert
            .That(Read($$"""{"client_id":"{{Id}}","client_name":"Claude"}""").Problem)
            .IsEqualTo(ClientMetadataProblem.RedirectUrisMissing);
    }

    [Test]
    [Arguments("http://claude.ai/cb")]
    [Arguments("http://example.com/cb")]
    [Arguments("com.example.app:/cb")]
    [Arguments("https://claude.ai/cb#x")]
    [Arguments("https://user@claude.ai/cb")]
    [Arguments("/cb")]
    public async Task A_redirect_that_is_neither_https_nor_a_loopback_http_address_is_refused(
        string redirect
    )
    {
        await Assert
            .That(Read(BuildDocumentJson(redirects: $"[\"{redirect}\"]")).Problem)
            .IsEqualTo(ClientMetadataProblem.RedirectUriNotAllowed);
    }

    [Test]
    [Arguments("http://localhost/callback")]
    [Arguments("http://127.0.0.1/callback")]
    [Arguments("http://127.0.0.1:8765/callback")]
    [Arguments("http://[::1]/callback")]
    public async Task A_loopback_redirect_over_http_is_accepted(string redirect)
    {
        await Assert
            .That(Read(BuildDocumentJson(redirects: $"[\"{redirect}\"]")).Document)
            .IsNotNull();
    }

    [Test]
    public async Task More_than_ten_redirects_are_refused()
    {
        var many = string.Join(
            ",",
            Enumerable.Range(0, 11).Select(i => $"\"https://claude.ai/cb{i}\"")
        );

        await Assert
            .That(Read(BuildDocumentJson(redirects: $"[{many}]")).Problem)
            .IsEqualTo(ClientMetadataProblem.TooManyRedirectUris);
    }

    [Test]
    [Arguments("\"token_endpoint_auth_method\":\"private_key_jwt\"")]
    [Arguments("\"token_endpoint_auth_method\":\"client_secret_basic\"")]
    [Arguments("\"token_endpoint_auth_method\":null")]
    public async Task A_client_that_wants_to_prove_itself_any_way_but_none_is_refused(string extra)
    {
        await Assert
            .That(Read(BuildDocumentJson(extra)).Problem)
            .IsEqualTo(ClientMetadataProblem.AuthenticationMethodNotSupported);
    }

    [Test]
    [Arguments("\"client_secret\":\"s3cret\"")]
    [Arguments("\"client_secret_expires_at\":0")]
    public async Task A_document_that_carries_a_secret_is_refused(string extra)
    {
        await Assert
            .That(Read(BuildDocumentJson(extra)).Problem)
            .IsEqualTo(ClientMetadataProblem.SecretPresent);
    }

    [Test]
    public async Task A_client_is_a_native_app_only_when_every_redirect_is_on_loopback()
    {
        var native = Read(
            BuildDocumentJson(
                redirects: """["http://localhost/callback","http://127.0.0.1/callback"]"""
            )
        ).Document!;
        var mixed = Read(
            BuildDocumentJson(redirects: """["http://localhost/callback","https://claude.ai/cb"]""")
        ).Document!;
        var hosted = Read(BuildDocumentJson()).Document!;

        await Assert.That(native.AllRedirectsAreLoopback).IsTrue();
        await Assert.That(mixed.AllRedirectsAreLoopback).IsFalse();
        await Assert.That(hosted.AllRedirectsAreLoopback).IsFalse();
    }
}
