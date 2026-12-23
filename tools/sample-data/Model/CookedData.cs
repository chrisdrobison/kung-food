using KungFood.Contracts;

namespace KungFood.SampleData.Model;

public sealed record CookedData(Dictionary<string, CookLogVerdictKind>? Verdicts, string? Note);
