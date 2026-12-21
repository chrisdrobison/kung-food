using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>What deleting the caller's household would delete. Answers <c>Result&lt;HouseholdDeletionPreview&gt;</c>, or <c>NoSuchHousehold</c>, or <c>NotAnOwner</c> to a member who is not an owner.</summary>
public sealed record GetHouseholdDeletionPreview(Caller Caller) : IHouseholdScoped;
