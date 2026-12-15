using KungFood.Domain.OAuth;

namespace KungFood.Specs.Rules.OAuth;

public class ClientIdUrls
{
    private static readonly string[] Allowed = ["claude.ai", "chatgpt.com"];

    [Test]
    [Arguments("https://claude.ai/oauth/claude-code-client-metadata")]
    [Arguments("https://CLAUDE.ai/oauth/client.json")]
    [Arguments("https://chatgpt.com/oauth/client.json")]
    [Arguments("https://chatgpt.com/oauth/abc/client.json?v=2")]
    public async Task An_https_address_with_a_path_on_an_allowed_host_is_a_client_id(
        string clientId
    )
    {
        await Assert.That(ClientIdUrl.Parse(clientId, Allowed)).IsNotNull();
    }

    [Test]
    [Arguments("http://claude.ai/oauth/client.json")]
    [Arguments("https://claude.ai")]
    [Arguments("https://claude.ai/")]
    [Arguments("https://claude.ai/oauth/client.json#frag")]
    [Arguments("https://user@claude.ai/oauth/client.json")]
    [Arguments("https://claude.ai:8443/oauth/client.json")]
    [Arguments("https://claude.ai/oauth/../client.json")]
    [Arguments("https://claude.ai/oauth/./client.json")]
    [Arguments("https://evil.example/oauth/client.json")]
    [Arguments("https://claude.ai.evil.example/oauth/client.json")]
    [Arguments("https://sub.claude.ai/oauth/client.json")]
    [Arguments("https://127.0.0.1/client.json")]
    [Arguments("my-client")]
    [Arguments("")]
    [Arguments(null)]
    public async Task Anything_else_is_not_a_client_id(string? clientId)
    {
        await Assert.That(ClientIdUrl.Parse(clientId, Allowed)).IsNull();
    }

    [Test]
    public async Task A_host_a_self_hoster_added_is_allowed_and_one_it_did_not_is_not()
    {
        await Assert
            .That(
                ClientIdUrl.Parse(
                    "https://assistant.home.example/c.json",
                    [.. Allowed, "assistant.home.example"]
                )
            )
            .IsNotNull();
        await Assert
            .That(ClientIdUrl.Parse("https://assistant.home.example/c.json", Allowed))
            .IsNull();
    }
}
