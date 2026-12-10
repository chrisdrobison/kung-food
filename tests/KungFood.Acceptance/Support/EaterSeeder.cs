using System.Text.Json;
using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

// Adds an eater with no login to the signed-in person's household through the API, as the person's own session.
public sealed class EaterSeeder(Device device)
{
    private static readonly Dictionary<string, string> Headers = new() { ["X-KF-Request"] = "1" };

    public async Task AddAsync(string name)
    {
        var households = await device.Api.GetAsync(
            "/api/households",
            new APIRequestContextOptions { Headers = Headers }
        );
        using var body = JsonDocument.Parse(await households.TextAsync());
        var household = body.RootElement[0].GetProperty("id").GetGuid();

        var created = await device.Api.PostAsync(
            $"/api/households/{household}/eaters",
            new APIRequestContextOptions
            {
                Headers = Headers,
                DataObject = new Dictionary<string, object?>
                {
                    ["name"] = name,
                    ["dietaryFlags"] = Array.Empty<string>(),
                },
            }
        );
        if (!created.Ok)
            throw new InvalidOperationException(
                $"Seeding the eater failed: {await created.TextAsync()}"
            );
    }
}
