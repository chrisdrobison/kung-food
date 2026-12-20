using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a timeline entry says to do.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MenuTimelineKind
{
    /// <summary>Begin the dish: its total time, or prep and cook together, before serving.</summary>
    Start,

    /// <summary>Begin its cooking: its cook time before serving.</summary>
    StartCooking,

    /// <summary>Serve the menu.</summary>
    Serve,
}
