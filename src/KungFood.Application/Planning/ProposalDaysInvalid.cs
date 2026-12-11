using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>No days were named, a day is named twice, is not in the week, or is before the caller's today.</summary>
public sealed class ProposalDaysInvalid() : Error("the days to propose for are not valid");
