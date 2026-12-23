namespace KungFood.SampleData.Model;

public sealed record WeekData(int WeekOffset, IReadOnlyList<MealData> Meals);
