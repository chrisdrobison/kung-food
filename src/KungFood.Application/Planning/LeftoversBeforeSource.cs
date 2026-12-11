using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>
/// The change would put leftovers before the meal they are of: <paramref name="SourceMoved"/> says it was the source that
/// was moved after its leftovers, not the leftovers that came before it.
/// </summary>
public sealed class LeftoversBeforeSource(bool sourceMoved)
    : Error("leftovers must come after the meal they are of")
{
    public bool SourceMoved { get; } = sourceMoved;
}
