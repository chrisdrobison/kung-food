namespace KungFood.Domain.CookLog;

/// <summary>
/// An eater's verdict on one cook log entry. <paramref name="EaterName"/> is the name they had when it was given,
/// kept so the verdict of an eater who has since left the household still reads.
/// </summary>
public sealed record EaterVerdict(Guid EaterId, string EaterName, Verdict Verdict, string? Note);
