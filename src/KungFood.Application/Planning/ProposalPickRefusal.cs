using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>Why the pick at <paramref name="Index"/> (from 0, in the order given) could not be added.</summary>
public sealed record ProposalPickRefusal(int Index, IError Error);
