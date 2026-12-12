using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ConnectingClaudeSteps(AppScreens screens)
{
    [When("I make an access token named {string}")]
    public Task WhenIMakeAToken(string name) => screens.ConnectClaude.MakeAsync(name);

    [When("I revoke the access token {string}")]
    public Task WhenIRevokeTheToken(string name) => screens.ConnectClaude.RevokeAsync(name);

    [Then("the token is shown once with the server address and the Claude Code command")]
    public Task ThenTheTokenIsShownOnce() => screens.ConnectClaude.ShouldShowTheTokenOnceAsync();

    [Then("asking the MCP server for its tools with the token lists {int} tools")]
    public Task ThenTheToolsAreListed(int count) =>
        screens.ConnectClaude.ShouldListToolsWithTheTokenAsync(count);

    [Then("asking the MCP server for its tools without a token is refused")]
    public Task ThenNoTokenIsRefused() => screens.ConnectClaude.ShouldRefuseWithoutATokenAsync();

    [Then("asking the MCP server for its tools with the token is refused")]
    public Task ThenTheTokenIsRefused() => screens.ConnectClaude.ShouldRefuseTheTokenAsync();
}
