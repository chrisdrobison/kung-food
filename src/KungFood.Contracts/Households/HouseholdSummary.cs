namespace KungFood.Contracts;

/// <summary>A household the signed-in account belongs to.</summary>
/// <param name="Id">The household's id.</param>
/// <param name="Name">The household's name.</param>
/// <param name="Role">The signed-in account's role in it.</param>
/// <param name="Members">Everyone in it, owners first.</param>
/// <param name="Suspended">Whether an instance admin has suspended it: its members cannot open it until it is resumed.</param>
public sealed record HouseholdSummary(
    Guid Id,
    string Name,
    HouseholdRole Role,
    IReadOnlyList<HouseholdMember> Members,
    bool Suspended
);
