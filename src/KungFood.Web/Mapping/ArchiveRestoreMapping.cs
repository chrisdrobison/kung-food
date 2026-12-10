using KungFood.Contracts;
using KungFood.Domain.Archives;
using KungFood.Web.Archives;

namespace KungFood.Web.Mapping;

internal static class ArchiveRestoreMapping
{
    public static ArchiveRestoreDetail ToDetail(this ArchiveRestore restore) =>
        new(
            restore.Id,
            Enum.Parse<ArchiveRestoreState>(restore.Status.ToString()),
            restore.StartedAt,
            restore.RecipesTotal,
            restore.RecipesDone,
            restore.FileName,
            restore.FinishedAt,
            restore.Failure is { } failure
                ? new ArchiveRestoreFailureDetail(
                    Enum.Parse<ArchiveRestoreFailureCode>(failure.ToString()),
                    ArchiveSentences.Of(failure)
                )
                : null,
            restore.Summary is { } summary
                ? new ArchiveRestoreSummaryDetail(
                    summary.Added,
                    summary.AlreadyHere,
                    summary.PhotosAdded,
                    [
                        .. summary.Unreadable.Select(u => new ArchiveUnreadableDetail(
                            u.File,
                            u.Reason
                        )),
                    ],
                    [.. summary.CookbooksMade],
                    [.. summary.CookbooksFilled]
                )
                : null
        );
}
