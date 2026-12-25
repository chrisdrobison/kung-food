namespace KungFood.Application.Admin;

/// <summary>Reads one household as the admin Households list shows it. Answers <c>Result&lt;AdminHousehold&gt;</c>. The caller has already passed the instance admin policy.</summary>
/// <param name="Id">The household's id.</param>
public sealed record GetAdminHousehold(Guid Id);
