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

    /// <summary>A line that does not grow with the recipe (butter for greasing the pan): shown as written, with a note that it is not scaled.</summary>
    Fixed,

    /// <summary>A line left to the cook (parsley for garnish): shown as to taste whenever the recipe is scaled.</summary>
    ToTaste,
}
