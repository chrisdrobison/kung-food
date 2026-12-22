using KungFood.Domain.Archives;

namespace KungFood.Web.Archives;

/// <summary>The sentence a person reads for each reason an archive was not brought in.</summary>
internal static class ArchiveSentences
{
    private const string Advice = "Choose the zip that Download everything made.";

    public static string DescribeProblem(ArchiveProblem problem) =>
        problem switch
        {
            ArchiveProblem.Empty => $"The file is empty. {Advice}",
            ArchiveProblem.TooLarge => $"The file is larger than 100 MB. {Advice}",
            ArchiveProblem.NotAZip => $"That is not a zip file, or it is damaged. {Advice}",
            ArchiveProblem.NotAKungFoodArchive =>
                $"That zip is not a Kung Food archive. {Advice} Do not unzip it or change what is in it.",
            ArchiveProblem.TooManyEntries =>
                "That zip holds more than 10,000 files, more than a Kung Food archive does.",
            ArchiveProblem.EntryTooLarge =>
                "A file in that zip is larger than 20 MB once unpacked.",
            ArchiveProblem.TooMuchData => "That zip is larger than 256 MB once unpacked.",
            ArchiveProblem.TooCompressed =>
                "A file in that zip unpacks to far more than its size in the zip, so the archive was refused.",
            ArchiveProblem.UnsafeEntryName =>
                "That zip holds a file whose path leads outside the archive, so it was refused.",
            ArchiveProblem.DuplicateEntry => "That zip holds two files with the same name.",
            _ =>
                "The archive could not be read all the way through. Try again: recipes that were already added are not added twice.",
        };
}
