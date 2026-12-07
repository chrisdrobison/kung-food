namespace KungFood.Integration.Tests.Households;

internal sealed record HouseholdBody(Guid Id, string Name, string Role, List<MemberBody> Members);
