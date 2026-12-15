namespace KungFood.PlannerModelEvaluation;

/// <summary>The answer is the typed one the gateway returned, written again: the gateway does not keep the raw text.</summary>
public sealed record WishResult(
    WishCase Case,
    CallRecord Call,
    WishScore Score,
    WeekWishes? Answer
);
