namespace KungFood.Architecture.Tests;

/// <summary>Exempts a port method from household scope; a null Member exempts the whole port.</summary>
public sealed record PortExemption(Type Port, string? Member, string Reason);
