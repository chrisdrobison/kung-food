namespace KungFood.Application.Admin;

/// <summary>Resumes a suspended household, so its members open it again and everything it shared works again. Answers <c>Result</c>; an unknown household is <c>NoSuchHousehold</c>. A household that is not suspended changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin resuming it.</param>
/// <param name="HouseholdId">The household to resume.</param>
public sealed record ResumeHousehold(Guid AdminId, Guid HouseholdId);
