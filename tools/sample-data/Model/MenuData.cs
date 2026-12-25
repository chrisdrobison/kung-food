namespace KungFood.SampleData.Model;

public sealed record MenuData(
    string Name,
    int DaysAhead,
    TimeOnly ServeTime,
    IReadOnlyList<string> Dishes,
    int? People = null
);
