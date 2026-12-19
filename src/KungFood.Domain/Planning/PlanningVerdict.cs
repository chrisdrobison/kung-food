using KungFood.Domain.CookLog;

namespace KungFood.Domain.Planning;

public sealed record PlanningVerdict(Guid EaterId, Verdict Verdict, DateOnly CookedOn);
