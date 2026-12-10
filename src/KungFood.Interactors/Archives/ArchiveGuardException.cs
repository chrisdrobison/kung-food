using KungFood.Domain.Archives;

namespace KungFood.Interactors.Archives;

/// <summary>An archive broke a guard while it was being read.</summary>
internal sealed class ArchiveGuardException(ArchiveProblem problem)
    : Exception($"the archive broke a guard: {problem}")
{
    public ArchiveProblem Problem { get; } = problem;
}
