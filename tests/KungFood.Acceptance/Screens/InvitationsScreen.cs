using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class InvitationsScreen(Device device)
{
    public async Task<string> MakeALinkAsync()
    {
        var panel = await AccountPanels.OpenAsync(device, "household");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Invite someone" }).ClickAsync();
        var link = panel.GetByRole(AriaRole.Textbox, new() { Name = "Link" });
        await Expect(link).ToHaveValueAsync(new Regex("/households/join#"));
        return await link.InputValueAsync();
    }

    public async Task ShouldListALinkFromAsync(string name)
    {
        var panel = await AccountPanels.OpenAsync(device, "household");
        await Expect(panel.GetByText(new Regex($"^Link from {Regex.Escape(name)}, works until")))
            .ToHaveCountAsync(1);
        await AccountPanels.CloseAsync(device);
    }

    public async Task OpenAsync(string link)
    {
        var address = new Uri(link);
        await device.Page.GotoAsync(address.PathAndQuery + address.Fragment);
        await Expect(
                device.Page.GetByRole(
                    AriaRole.Heading,
                    new() { Name = "You’re invited to join a household" }
                )
            )
            .ToBeVisibleAsync();
    }

    public async Task ChooseToCreateAnAccountAsync() =>
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Create an account" })
            .ClickAsync();

    public Task ShouldBeOnTonightAsync() => new HomeScreen(device).ShouldBeShownAsync();
}
