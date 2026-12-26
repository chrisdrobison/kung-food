namespace KungFood.Domain.Models;

/// <summary>A model provider's API key. It never prints its value, so a log of anything holding it does not show it.</summary>
public sealed record ModelKeySecret(string Value)
{
    /// <summary>Answers a mask in place of the key.</summary>
    public override string ToString() => "***";
}
