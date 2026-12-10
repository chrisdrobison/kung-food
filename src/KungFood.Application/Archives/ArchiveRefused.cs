using FluentResults;
using KungFood.Domain.Archives;

namespace KungFood.Application.Archives;

public sealed class ArchiveRefused(ArchiveProblem problem)
    : Error("the upload is not an archive that can be brought in")
{
    public ArchiveProblem Problem { get; } = problem;
}
