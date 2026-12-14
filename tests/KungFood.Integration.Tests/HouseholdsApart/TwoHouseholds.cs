namespace KungFood.Integration.Tests.HouseholdsApart;

public sealed record TwoHouseholds(
    Guid HouseholdA,
    Guid HouseholdB,
    Guid EaterA,
    Guid EaterB,
    Guid AccountA,
    Guid AccountB
);
