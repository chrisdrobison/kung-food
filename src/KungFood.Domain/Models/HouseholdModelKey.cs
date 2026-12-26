using System.Text.RegularExpressions;

namespace KungFood.Domain.Models;

/// <summary>A household's own model key that may be kept: the provider, and the parts that provider takes.</summary>
public sealed partial record HouseholdModelKey
{
    public const int KeyMaxLength = 4096;

    public const int AddressMaxLength = 500;

    public const int RegionMaxLength = 32;

    public const int ModelMaxLength = 200;

    private HouseholdModelKey(
        HouseholdModelProvider provider,
        ModelKeySecret? secret,
        string? region,
        string? address,
        string? model
    )
    {
        Provider = provider;
        Secret = secret;
        Region = region;
        Address = address;
        Model = model;
    }

    public HouseholdModelProvider Provider { get; }

    public ModelKeySecret? Secret { get; }

    public string? Region { get; }

    public string? Address { get; }

    /// <summary>The model to ask for, for the providers with no built-in one.</summary>
    public string? Model { get; }

    /// <summary>Trims each part, taking a blank one as missing, and makes the key or answers the first problem: the key, then the region, then the address, then the model.</summary>
    public static ModelKeyProblem? TryMake(
        HouseholdModelProvider provider,
        ModelKeySecret? secret,
        string? region,
        string? address,
        string? model,
        out HouseholdModelKey? made
    )
    {
        made = null;
        var key = CleanPart(secret?.Value);
        region = CleanPart(region);
        address = CleanPart(address);
        model = CleanPart(model);
        var compatible = provider == HouseholdModelProvider.OpenAICompatible;
        var bedrock = provider == HouseholdModelProvider.Bedrock;
        var namesModel = compatible || provider == HouseholdModelProvider.OpenAI;

        var problem = FindProblem(
            ModelKeyField.Key,
            key,
            true,
            !compatible,
            KeyMaxLength,
            IsVisibleAscii
        )
            ?? FindProblem(
                ModelKeyField.Region,
                region,
                bedrock,
                bedrock,
                RegionMaxLength,
                IsRegionName
            )
            ?? FindProblem(
                ModelKeyField.Address,
                address,
                compatible,
                compatible,
                AddressMaxLength,
                IsHttpsAddress
            )
            ?? FindProblem(
                ModelKeyField.Model,
                model,
                namesModel,
                namesModel,
                ModelMaxLength,
                IsVisibleAscii
            );
        if (problem is null)
            made = new HouseholdModelKey(
                provider,
                key is null ? null : new ModelKeySecret(key),
                region,
                address,
                model
            );
        return problem;
    }

    private static string? CleanPart(string? part) =>
        string.IsNullOrWhiteSpace(part) ? null : part.Trim();

    private static ModelKeyProblem? FindProblem(
        ModelKeyField field,
        string? value,
        bool taken,
        bool required,
        int maxLength,
        Func<string, bool> isWellFormed
    )
    {
        ModelKeyProblemReason? reason = value switch
        {
            null => required ? ModelKeyProblemReason.Missing : null,
            _ when !taken => ModelKeyProblemReason.NotUsed,
            _ when value.Length > maxLength => ModelKeyProblemReason.TooLong,
            _ when !isWellFormed(value) => ModelKeyProblemReason.Malformed,
            _ => null,
        };
        return reason is { } found ? new ModelKeyProblem(field, found) : null;
    }

    private static bool IsVisibleAscii(string value) =>
        !value.AsSpan().ContainsAnyExceptInRange('!', '~');

    private static bool IsRegionName(string region) => MatchRegionName().IsMatch(region);

    private static bool IsHttpsAddress(string address) =>
        address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        // Uri would quietly rewrite these, or refuse the host only when it is called.
        && IsVisibleAscii(address)
        && !address.AsSpan().ContainsAny('?', '#', '\\')
        // An empty user name leaves Uri.UserInfo empty.
        && !address["https://".Length..].Split('/')[0].Contains('@')
        && Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Host.Length > 0;

    [GeneratedRegex(@"^[a-z]{2,4}(-[a-z]+)+-[0-9]{1,2}\z")]
    private static partial Regex MatchRegionName();
}
