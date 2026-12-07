namespace KungFood.Integration.Tests.RowLevelSecurity;

public sealed record TwoHouseholds(
    Guid HouseholdA,
    Guid HouseholdB,
    Guid EaterA,
    Guid EaterB,
    Guid AccountA,
    Guid AccountB
);
