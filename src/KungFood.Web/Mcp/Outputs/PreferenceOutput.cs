namespace KungFood.Web.Mcp.Outputs;

/// <param name="Kind">nights, day, use-food or avoid-food, as asked.</param>
/// <param name="Summary">The preference in words, such as "At least 1 soup meal".</param>
/// <param name="Met">Whether the proposed week meets it. avoid-food is always met; use-food when a pick uses the food.</param>
/// <param name="Found">For nights: how many of the week's meals, planned ones and kept picks included, are of the kind.</param>
internal sealed record PreferenceOutput(string Kind, string Summary, bool Met, int? Found);
