using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class InvitationsScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public async Task<string> MakeALinkAsync()
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Invite someone" }).ClickAsync();
        var link = Main.GetByRole(AriaRole.Textbox, new() { Name = "Link" });
        await Expect(link).ToHaveValueAsync(new Regex("/households/join#"));
        return await link.InputValueAsync();
    }

    public async Task ShouldListALinkFromAsync(string name) =>
        await Expect(Main.GetByText(new Regex($"^Link from {Regex.Escape(name)}, works until")))
            .ToHaveCountAsync(1);

    public async Task OpenAsync(string link)
    {
        var address = new Uri(link);
        await device.Page.GotoAsync(address.PathAndQuery + address.Fragment);
        await Expect(
                device.Page.GetByRole(
                    AriaRole.Heading,
                    new() { Name = "You are invited to join a household." }
                )
            )
            .ToBeVisibleAsync();
    }

    public async Task ChooseToCreateAnAccountAsync() =>
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Create an account" })
            .ClickAsync();

    public async Task JoinAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Join", Exact = true })
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/recipes$"));
    }
}
