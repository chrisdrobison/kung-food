namespace KungFood.SampleData.Model;

public sealed record HouseholdsData(
    IReadOnlyList<HouseholdData> Households,
    IReadOnlyList<ShareData>? Shares
);
