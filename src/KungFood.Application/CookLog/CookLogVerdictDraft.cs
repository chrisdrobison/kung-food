using KungFood.Domain.CookLog;

namespace KungFood.Application.CookLog;

/// <summary>An eater's verdict as the member gave it. The eater must be in the household, or already hold a verdict on the entry being changed.</summary>
public sealed record CookLogVerdictDraft(Guid EaterId, Verdict Verdict, string? Note);
