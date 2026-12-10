namespace KungFood.FoodWeights;

/// <summary>Why a USDA portion row is not in the weights file.</summary>
public enum DropReason
{
    /// <summary>A portion in ounces or pounds: a weight, not a measure of volume or count.</summary>
    WeightUnit,

    /// <summary>A serving, or a NLEA serving: a label size, not a kitchen measure.</summary>
    Serving,

    /// <summary>A package, jar, packet, container or a branded size.</summary>
    Package,

    /// <summary>A known measure with words that cannot be read with certainty ("cup, loosely packed", "cup elbows", "piece (1/8 of 9 in. pie)").</summary>
    UnreadableDetail,

    /// <summary>A measure that is not on the fixed list (steak, fillet, roast).</summary>
    OtherMeasure,

    /// <summary>An amount or a gram weight that is not a positive decimal.</summary>
    BadNumber,

    /// <summary>Another row for the same measure and preparation was kept.</summary>
    Duplicate,
}
