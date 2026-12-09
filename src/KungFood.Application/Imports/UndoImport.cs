using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>
/// Undoes a saved import of the caller's household: removes the recipe it made and the page it kept.
/// A recipe edited since it was saved is removed only when <paramref name="ConfirmLosingEdits"/> is true.
/// </summary>
public sealed record UndoImport(Caller Caller, Guid ImportId, bool ConfirmLosingEdits)
    : IHouseholdScoped;
