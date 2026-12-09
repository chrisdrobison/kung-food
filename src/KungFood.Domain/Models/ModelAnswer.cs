namespace KungFood.Domain.Models;

/// <summary>A typed answer that conformed to its schema, with what it used.</summary>
public sealed record ModelAnswer<T>(T Value, ModelUsage Usage);
