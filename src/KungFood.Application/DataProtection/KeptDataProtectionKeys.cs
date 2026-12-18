namespace KungFood.Application.DataProtection;

/// <summary>The key elements that are kept, oldest first, each as the host handed it over (sealed, never opened below the host).</summary>
public sealed record KeptDataProtectionKeys(IReadOnlyList<string> Elements);
