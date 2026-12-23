using KungFood.Contracts;

namespace KungFood.SampleData.Model;

public sealed record ShareData(
    string From,
    string Cookbook,
    string To,
    CookbookShareRole Role,
    IReadOnlyList<string>? AddedLater
);
