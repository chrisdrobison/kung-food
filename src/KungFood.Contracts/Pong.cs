namespace KungFood.Contracts;

/// <summary>The answer to a ping.</summary>
/// <param name="Message">Always "pong".</param>
public sealed record Pong(string Message);
