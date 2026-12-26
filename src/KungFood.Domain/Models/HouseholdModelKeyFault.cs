namespace KungFood.Domain.Models;

/// <summary>Why a household's own model key could not be used.</summary>
public enum HouseholdModelKeyFault
{
    NeedsSavingAgain,
    Refused,
    OutOfCredit,
    NotFound,
    AddressNotPublic,
}
