namespace KungFood.Contracts;

/// <param name="Id">The step's id.</param>
/// <param name="Text">What to do.</param>
public sealed record StepDetail(Guid Id, string Text);
