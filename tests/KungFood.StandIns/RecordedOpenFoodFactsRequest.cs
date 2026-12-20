namespace KungFood.StandIns;

/// <param name="Barcode">The barcode in the path.</param>
/// <param name="PathAndQuery">The path and query as the server sent them.</param>
/// <param name="UserAgent">The <c>User-Agent</c> header, or an empty string.</param>
public sealed record RecordedOpenFoodFactsRequest(
    string Barcode,
    string PathAndQuery,
    string UserAgent
);
