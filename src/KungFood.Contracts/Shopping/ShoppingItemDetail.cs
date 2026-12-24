using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One thing to buy.</summary>
/// <param name="Id">The item's id.</param>
/// <param name="Text">The item's name: the catalogue food's name, or the text of the line for an item the catalogue does not know.</param>
/// <param name="Checked">Whether it is checked off.</param>
/// <param name="Amount">What to buy: what the contributions come to, worked out when the list is read, or the amount the household set.</param>
/// <param name="Contributions">What each ingredient line added, in the order added. At least one.</param>
/// <param name="FoodId">The catalogue food the item was matched to when it was added. Absent when the catalogue did not know it.</param>
/// <param name="Needed">What the contributions come to. Present only when the household changed the amount.</param>
public sealed record ShoppingItemDetail(
    Guid Id,
    string Text,
    bool Checked,
    ShoppingAmountDetail Amount,
    IReadOnlyList<ShoppingContributionDetail> Contributions,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FoodId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ShoppingAmountDetail? Needed = null
);
