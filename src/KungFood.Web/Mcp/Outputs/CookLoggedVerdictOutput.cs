namespace KungFood.Web.Mcp.Outputs;

/// <param name="Verdict">Loved, Liked, Tolerated or Refused.</param>
internal sealed record CookLoggedVerdictOutput(
    Guid EaterId,
    string Eater,
    string Verdict,
    string? Note
);
