namespace KungFood.Kitchen;

/// <summary>One line that wants some of a food: the amount it states (null when it states none) and the text the weighing reads its preparation words from.</summary>
public sealed record ShoppingLine(Quantity? Quantity, string Text);
