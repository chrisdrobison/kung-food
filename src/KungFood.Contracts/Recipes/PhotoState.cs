using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where a recipe's photo stands.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PhotoState
{
    /// <summary>The original is kept and the sized copies are being made.</summary>
    Processing,

    /// <summary>The sized copies and the placeholder are made; the photo can be shown.</summary>
    Ready,

    /// <summary>The sized copies could not be made; the photo's failure reason says why.</summary>
    Failed,
}
