using System.Text;

namespace KungFood.FoodWeights;

/// <summary>What a run did: how many foods and USDA portion rows it read and what became of each row.</summary>
public sealed record WeightsReport(
    int MappedFoods,
    int FoodsWithPortions,
    int RowsRead,
    int PortionsWritten,
    IReadOnlyDictionary<DropReason, int> Dropped
)
{
    public int RowsKept => RowsRead - Dropped.Values.Sum();

    public string FormatText()
    {
        var text = new StringBuilder();
        text.Append("foods mapped: ").Append(MappedFoods).Append('\n');
        text.Append("foods with portions: ").Append(FoodsWithPortions).Append('\n');
        text.Append("USDA portion rows read: ").Append(RowsRead).Append('\n');
        text.Append("rows kept: ").Append(RowsKept).Append('\n');
        text.Append("portions written: ").Append(PortionsWritten).Append('\n');
        foreach (var reason in Enum.GetValues<DropReason>())
            text.Append("rows dropped, ")
                .Append(reason)
                .Append(": ")
                .Append(Dropped.GetValueOrDefault(reason))
                .Append('\n');
        return text.ToString();
    }
}
