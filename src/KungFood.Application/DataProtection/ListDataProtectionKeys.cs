namespace KungFood.Application.DataProtection;

/// <summary>Asks for the keys of the host's data protection, as they are kept: each sealed by the host, which is the only one that can open it.</summary>
public sealed record ListDataProtectionKeys;
