using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>How much of a food the household has in a location.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockState
{
    /// <summary>Enough.</summary>
    Have,

    /// <summary>Running low.</summary>
    Low,

    /// <summary>None left.</summary>
    Out,
}
