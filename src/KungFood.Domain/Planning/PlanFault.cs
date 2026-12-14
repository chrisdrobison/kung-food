namespace KungFood.Domain.Planning;

/// <summary>A <see cref="NightFault"/> found in a plan, and whether it makes the plan refused (<paramref name="Blocking"/>) or only warned of.</summary>
public sealed record PlanFault(NightFault Fault, bool Blocking);
