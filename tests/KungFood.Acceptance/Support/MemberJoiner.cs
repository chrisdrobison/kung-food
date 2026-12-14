using System.Text.Json;
using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

// Has the signed-in owner invite and the other device's signed-in account accept, through the API as each person's own session.
public static class MemberJoiner
{
    private static readonly Dictionary<string, string> Headers = new() { ["X-KF-Request"] = "1" };

    public static async Task JoinAsync(Device owner, Device member)
    {
        var households = await owner.Api.GetAsync(
            "/api/households",
            new APIRequestContextOptions { Headers = Headers }
        );
        using var list = JsonDocument.Parse(await households.TextAsync());
        var household = list.RootElement[0].GetProperty("id").GetGuid();

        var invited = await owner.Api.PostAsync(
            $"/api/households/{household}/invitations",
            new APIRequestContextOptions { Headers = Headers }
        );
        using var invitation = JsonDocument.Parse(await invited.TextAsync());
        var token = invitation.RootElement.GetProperty("token").GetString();

        var accepted = await member.Api.PostAsync(
            "/api/invitations/accept",
            new APIRequestContextOptions
            {
                Headers = Headers,
                DataObject = new Dictionary<string, object?> { ["token"] = token },
            }
        );
        if (!accepted.Ok)
            throw new InvalidOperationException(
                $"Joining the household failed: {await accepted.TextAsync()}"
            );
    }

    // The web app shows one household, the first by id, so a member of two is checked through the API.
    public static async Task ShouldBelongToAsync(Device member, string name)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var households = await member.Api.GetAsync(
                "/api/households",
                new APIRequestContextOptions { Headers = Headers }
            );
            using var list = JsonDocument.Parse(await households.TextAsync());
            if (
                list
                    .RootElement.EnumerateArray()
                    .Any(h => h.GetProperty("name").GetString() == name)
            )
                return;
            await Task.Delay(250);
        }
        throw new InvalidOperationException($"The account belongs to no household named {name}.");
    }
}
