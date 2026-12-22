namespace KungFood.Domain.Pantry;

/// <summary>Why a change to the pantry is refused.</summary>
public enum PantryProblem
{
    NameMissing,
    NameTooLong,
    NameTaken,
    NoSuchLocation,
    NoSuchStock,
    FoodAlreadyStocked,
    OrderInvalid,
    EntriesInvalid,
    UseByInvalid,
    ItemNameInvalid,
    FoodUnknown,
}
