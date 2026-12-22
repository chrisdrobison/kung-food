using KungFood.Domain.OAuth;

namespace KungFood.Specs.Rules.OAuth;

public class RedirectUriMatching
{
    private static readonly string[] Listed =
    [
        "https://claude.ai/api/mcp/auth_callback",
        "http://localhost/callback",
        "http://127.0.0.1/callback",
    ];

    [Test]
    [Arguments("https://claude.ai/api/mcp/auth_callback")]
    [Arguments("http://localhost/callback")]
    [Arguments("http://localhost:59999/callback")]
    [Arguments("http://127.0.0.1:8765/callback")]
    public async Task A_listed_address_matches_and_a_listed_loopback_address_matches_on_any_port(
        string requested
    )
    {
        await Assert.That(RedirectUriRules.Matches(Listed, requested)).IsTrue();
    }

    [Test]
    [Arguments("https://claude.ai/api/mcp/auth_callback/")]
    [Arguments("https://claude.ai:8443/api/mcp/auth_callback")]
    [Arguments("https://claude.ai/api/mcp/other")]
    [Arguments("http://localhost:4000/other")]
    [Arguments("https://localhost:4000/callback")]
    [Arguments("http://[::1]:4000/callback")]
    [Arguments("http://localhost.evil.example:4000/callback")]
    [Arguments("http://localhost:4000/callback?x=1")]
    [Arguments("https://claude.ai/api/mcp/auth_callback#x")]
    [Arguments("")]
    [Arguments(null)]
    public async Task Any_other_address_does_not_match(string? requested)
    {
        await Assert.That(RedirectUriRules.Matches(Listed, requested)).IsFalse();
    }

    [Test]
    public async Task A_loopback_address_listed_with_a_port_matches_only_that_port()
    {
        await Assert
            .That(
                RedirectUriRules.Matches(
                    ["http://localhost:3118/callback"],
                    "http://localhost:3118/callback"
                )
            )
            .IsTrue();
        await Assert
            .That(
                RedirectUriRules.Matches(
                    ["http://localhost:3118/callback"],
                    "http://localhost:3119/callback"
                )
            )
            .IsFalse();
    }
}
