using System.Net;
using System.Reflection;
using System.Text.Json;
using KungFood.Domain.Pantry;
using KungFood.Repositories;

namespace KungFood.DataSources.OpenFoodFacts;

internal sealed class OpenFoodFactsProductLookup : IProductLookup
{
    private const string Fields =
        "product_name,product_name_en,generic_name,generic_name_en,categories_hierarchy";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly string UserAgent =
        $"KungFood/{GetAssemblyVersion()} (https://github.com/chrisdrobison/kung-food)";

    private readonly string _baseUrl;
    private readonly HttpClient _http = new(
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        }
    )
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    };

    public OpenFoodFactsProductLookup(string baseUrl) => _baseUrl = baseUrl;

    public async Task<ProductLookupOutcome> FindAsync(
        Barcode barcode,
        CancellationToken cancellationToken = default
    )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Timeout);
        try
        {
            return await ReadAsync(barcode, deadline.Token);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or IOException)
        {
            return ProductLookupOutcome.Unavailable;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ProductLookupOutcome.Unavailable;
        }
    }

    private async Task<ProductLookupOutcome> ReadAsync(
        Barcode barcode,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_baseUrl}/api/v2/product/{barcode.Digits}?fields={Fields}"
        );
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        using var response = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.NotFound)
            return ProductLookupOutcome.NotFound;
        if (response.StatusCode != HttpStatusCode.OK)
            return ProductLookupOutcome.Unavailable;

        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken
        );
        var root = body.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return ProductLookupOutcome.Unavailable;
        if (
            !root.TryGetProperty("status", out var status)
            || status.ValueKind != JsonValueKind.Number
        )
            return ProductLookupOutcome.Unavailable;
        if (status.GetInt32() == 0)
            return ProductLookupOutcome.NotFound;
        if (
            !root.TryGetProperty("product", out var product)
            || product.ValueKind != JsonValueKind.Object
        )
            return ProductLookupOutcome.Unavailable;

        return ProductLookupOutcome.Found(
            new ScannedProduct(
                ReadText(product, "product_name_en") ?? ReadText(product, "product_name"),
                ReadText(product, "generic_name_en") ?? ReadText(product, "generic_name"),
                ReadCategories(product)
            )
        );
    }

    private static string? ReadText(JsonElement product, string name) =>
        product.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { } text
        && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;

    private static string[] ReadCategories(JsonElement product) =>
        product.TryGetProperty("categories_hierarchy", out var tags)
        && tags.ValueKind == JsonValueKind.Array
            ?
            [
                .. tags.EnumerateArray()
                    .Where(t => t.ValueKind == JsonValueKind.String)
                    .Select(t => t.GetString()!),
            ]
            : [];

    private static string GetAssemblyVersion() =>
        typeof(OpenFoodFactsProductLookup)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0]
        ?? "1.0.0";
}
