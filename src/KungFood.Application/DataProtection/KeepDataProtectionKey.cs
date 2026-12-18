namespace KungFood.Application.DataProtection;

/// <summary>Keeps a key element, sealed by the host, under data protection's name for it; a name that is kept already changes nothing.</summary>
public sealed record KeepDataProtectionKey(string Name, string Element);
