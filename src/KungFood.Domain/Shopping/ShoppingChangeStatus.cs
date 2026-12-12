namespace KungFood.Domain.Shopping;

/// <summary>What became of one entry of a batch.</summary>
public enum ShoppingChangeStatus
{
    Added,
    AddedToExisting,
    Checked,
    Unchecked,
    Removed,
    TextMissing,
    TextTooLong,
    ItemIdInvalid,
    NoSuchItem,
}
