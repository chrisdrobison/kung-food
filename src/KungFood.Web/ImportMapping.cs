using KungFood.Contracts;
using KungFood.Domain.Imports;

namespace KungFood.Web;

internal static class ImportMapping
{
    public static ImportDetail ToDetail(this Import import) =>
        new(
            import.Id,
            import.SourceUrl.AbsoluteUri,
            Enum.Parse<ImportState>(import.Status.ToString()),
            import.StartedBy,
            import.StartedAt,
            import.Failure is { } failure
                ? new ImportFailureDetail(
                    Enum.Parse<ImportFailureCode>(failure.ToString()),
                    failure.Sentence()
                )
                : null,
            import.Snapshot is { } snapshot
                ? new ImportSnapshotDetail(
                    snapshot.FinalUrl.AbsoluteUri,
                    snapshot.FetchedAt,
                    snapshot.Sha256,
                    snapshot.ContentType,
                    snapshot.Size
                )
                : null
        );

    internal static string Sentence(this ImportFailure failure) =>
        failure switch
        {
            ImportFailure.BlockedAddress =>
                "That address is private, or leads somewhere private, so it was not fetched. Only public web pages on the standard ports can be imported.",
            ImportFailure.NotAllowedByRobots =>
                "The site's robots.txt asks automated visitors not to fetch that page.",
            ImportFailure.TooLarge => "The page is larger than the size limit.",
            ImportFailure.NotAWebPage => "The address did not give a web page.",
            ImportFailure.TimedOut => "The site took too long to answer.",
            ImportFailure.Unreachable =>
                "The site could not be reached, or sent the fetcher around in circles.",
            ImportFailure.BadStatus => "The site answered with an error instead of the page.",
            _ => "The page could not be fetched.",
        };
}
