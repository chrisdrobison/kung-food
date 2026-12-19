namespace KungFood.Kitchen;

/// <summary>How a food's amount behaves when a recipe is scaled.</summary>
public enum ScaleMode
{
    /// <summary>The amount scales in proportion and is shown as usual.</summary>
    Linear,

    /// <summary>Things that cannot be split: a count that scales to a fraction shows the whole numbers around it.</summary>
    Discrete,

    /// <summary>Seasoning: the amount scales in proportion and is shown in full, with a note to taste and adjust when scaled up.</summary>
    Sublinear,
}
