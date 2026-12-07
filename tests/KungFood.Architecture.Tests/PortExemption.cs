namespace KungFood.Architecture.Tests;

// A null Member exempts every method of the port.
public sealed record PortExemption(Type Port, string? Member, string Reason);
