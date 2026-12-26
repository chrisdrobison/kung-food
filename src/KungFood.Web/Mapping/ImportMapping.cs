using KungFood.Contracts;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using ImportSourceKind = KungFood.Contracts.ImportSourceKind;

namespace KungFood.Web.Mapping;

internal static class ImportMapping
{
    public static ImportDetail ToDetail(this Import import) =>
        new(
            import.Id,
            import.SourceUrl?.AbsoluteUri,
            Enum.Parse<ImportState>(import.Status.ToString()),
            import.StartedBy,
            import.StartedAt,
            import.Failure is { } failure
                ? new ImportFailureDetail(
                    Enum.Parse<ImportFailureCode>(failure.ToString()),
                    failure.DescribeFailure(import.Kind)
                )
                : null,
            import.Snapshot is { } snapshot
                ? new ImportSnapshotDetail(
                    snapshot.FinalUrl?.AbsoluteUri,
                    snapshot.FetchedAt,
                    snapshot.Sha256,
                    snapshot.ContentType,
                    snapshot.Size
                )
                : null,
            import.Status == ImportStatus.Drafted ? import.Draft?.ToDetail() : null,
            import.Status == ImportStatus.Drafted && import.Draft is { } drafted
                ?
                [
                    .. drafted.Duplicates.Select(d => new ImportDuplicateDetail(
                        d.RecipeId,
                        d.Title,
                        Enum.Parse<ImportDuplicateReason>(d.Reason.ToString())
                    )),
                ]
                : [],
            import.Status == ImportStatus.Saved ? import.RecipeId : null,
            import.Status == ImportStatus.RecipeDeleted ? import.RecipeDeletedAt : null,
            Enum.Parse<ImportSourceKind>(import.Kind.ToString()),
            import.Status == ImportStatus.Drafted ? import.Text : null,
            import.FileName,
            import.ParentId,
            import.PartIndex,
            import.Found is { } found
                ?
                [
                    .. found.Select(recipe => new FoundRecipeDetail(
                        recipe.Index,
                        recipe.Title,
                        recipe.IngredientLines,
                        recipe.Steps,
                        [.. recipe.Preview]
                    )),
                ]
                : null,
            import.Children is { } children ? [.. children.Select(ToListItem)] : null,
            import.Image?.ToDetail(import.Snapshot is { } held && IsPaprika(held)),
            import.Skipped is { } skipped
                ? [.. skipped.Select(entry => new SkippedEntryDetail(entry.Name, entry.Reason))]
                : null,
            import.DriveFileId,
            import.SourcePictures
        );

    private static bool IsPaprika(ImportSnapshot snapshot) =>
        snapshot.ContentType
            is ImportFileTypes.PaprikaContentType
                or ImportFileTypes.PaprikaEntryContentType;

    private static ImportImageDetail ToDetail(this ImportImage image, bool ofFile) =>
        new(
            Enum.Parse<Contracts.ImportImageState>(image.State.ToString()),
            image.Width,
            image.Height,
            (image.Preview ?? image.Original)?.Value.ToString("N") ?? "",
            image.Failure is { } failure
                ? (ofFile ? DescribeFileImageFailure(failure) : DescribePageImageFailure(failure))
                : null
        );

    private static string DescribeFileImageFailure(ImportImageFailure failure) =>
        failure switch
        {
            ImportImageFailure.TooLarge => "The photo in the file is too large to use.",
            ImportImageFailure.StorageFull =>
                "There was no storage left for the photo in the file.",
            ImportImageFailure.NotAnImage or ImportImageFailure.Unsupported =>
                "The photo in the file is not a picture that can be used.",
            _ => "The photo in the file could not be copied.",
        };

    internal static string DescribePageImageFailure(ImportImageFailure failure) =>
        failure switch
        {
            ImportImageFailure.TooSmall =>
                "The page's picture is too small to be a photo, so it was not copied.",
            ImportImageFailure.TooLarge => "The page's photo is too large to copy.",
            ImportImageFailure.NotAnImage or ImportImageFailure.Unsupported =>
                "The page's photo is not a picture that can be used.",
            ImportImageFailure.StorageFull => "There was no storage left for the page's photo.",
            ImportImageFailure.TimedOut => "The page's photo took too long to fetch.",
            ImportImageFailure.BlockedAddress or ImportImageFailure.NotAllowedByRobots =>
                "The page's photo may not be fetched.",
            _ => "The page's photo could not be copied.",
        };

    public static ImportListItem ToListItem(this Import import) =>
        new(
            import.Id,
            Enum.Parse<ImportSourceKind>(import.Kind.ToString()),
            Enum.Parse<ImportState>(import.Status.ToString()),
            import.DisplayName,
            import.StartedAt,
            import.Failure is { } failure
                ? new ImportFailureDetail(
                    Enum.Parse<ImportFailureCode>(failure.ToString()),
                    failure.DescribeFailure(import.Kind)
                )
                : null,
            import.ParentId,
            import.PartIndex,
            import.Status == ImportStatus.Saved ? import.RecipeId : null,
            import.FileName,
            import.Status == ImportStatus.Drafted ? import.Draft?.LinesToCheck : null,
            import.Status == ImportStatus.NeedsChoice ? import.FoundCount : null,
            import.Status == ImportStatus.NeedsChoice ? import.RecipesLeft : null
        );

    internal static ImportDraftDetail ToDetail(this ImportDraft draft) =>
        new(
            draft.Title,
            [
                .. draft.IngredientGroups.Select(group => new ImportDraftIngredientGroupDetail(
                    group.Name,
                    [.. group.Lines.Select(ToDetail)]
                )),
            ],
            [
                .. draft.StepGroups.Select(group => new ImportDraftStepGroupDetail(
                    group.Name,
                    [.. group.Steps]
                )),
            ],
            [.. draft.Notes],
            draft.Yield,
            ToSeconds(draft.PrepTime),
            ToSeconds(draft.CookTime),
            ToSeconds(draft.TotalTime),
            draft.ImageUrl,
            draft.Author,
            draft.SourceUrl,
            Enum.Parse<ImportDraftMethod>(draft.Method.ToString()),
            new ImportDraftCompletenessDetail(
                draft.Completeness.HasName,
                draft.Completeness.HasIngredients,
                draft.Completeness.HasSteps,
                draft.Completeness.HasImage
            ),
            new ImportDraftAiPartsDetail(
                draft.AiFilled.Title,
                draft.AiFilled.Ingredients,
                draft.AiFilled.Steps
            ),
            draft.HasAiMarks,
            draft.Unsplit,
            YieldReader.Read(draft.Yield)?.ToDetail(),
            RecipeRules.MinutesFromSeconds(ToSeconds(draft.PrepTime)),
            RecipeRules.MinutesFromSeconds(ToSeconds(draft.CookTime)),
            RecipeRules.MinutesFromSeconds(ToSeconds(draft.TotalTime)),
            [.. draft.SuggestedTags]
        );

    private static ImportDraftLineDetail ToDetail(ImportDraftLine line) =>
        new(
            line.Text,
            line.Quantity is { } quantity ? ToFraction(quantity.Lo) : null,
            line.Quantity?.Unit?.Code,
            line.Food,
            line.Note,
            line.Quantity is { Kind: QuantityKind.Range, Hi: { } hi } ? ToFraction(hi) : null,
            line.Unsure,
            line.SuggestedByAi,
            line.Doubtful
        );

    private static Fraction ToFraction(Rational amount) =>
        new((long)amount.Numerator, (long)amount.Denominator);

    private static long? ToSeconds(TimeSpan? time) =>
        time is { } span ? (long)Math.Round(span.TotalSeconds) : null;

    internal static string DescribeFailure(
        this ImportFailure failure,
        Domain.Imports.ImportSourceKind kind = Domain.Imports.ImportSourceKind.Url
    ) =>
        failure switch
        {
            ImportFailure.NoTextLayer =>
                "This PDF is a scan or a photo, and the AI model that reads those is not available right now. It may be switched off, or this month's allowance may be used up.",
            ImportFailure.ModelKeyNotUsable =>
                "This household's own AI key could not be used, so the file was not read. An owner can check it or save it again.",
            ImportFailure.NeedsModel =>
                "A photo or a scan is read by an AI model, and that model is not available right now. It may be switched off, or this month's allowance may be used up.",
            ImportFailure.TooManyPages =>
                "This scan has more than 10 pages. An AI model reads at most 10 pages at a time, so choose a file with just the recipe in it.",
            ImportFailure.TooManyImages =>
                "This Word file holds only pictures, and more than 10 of them. An AI model reads at most 10 at a time, so choose a file with just the recipe in it.",
            ImportFailure.Unreadable =>
                "The file could not be read. It may be damaged, or it may not be the kind of file its name says.",
            ImportFailure.PasswordProtected =>
                "The file is protected by a password, so it could not be read. Remove the password and try again.",
            ImportFailure.TooLong =>
                "The file has more pages or more text than can be imported. Choose a file with just the recipe in it.",
            ImportFailure.NothingReadable when kind == Domain.Imports.ImportSourceKind.File =>
                "The file was read, but no recipe could be found in its text.",
            ImportFailure.TooManyRecipes =>
                "This holds more recipes than can be offered at once: 50 in a document and 500 in a Paprika file. Split it into smaller files and import those.",
            ImportFailure.BlockedAddress =>
                "That address is private, or leads somewhere private, so it was not fetched. Only public web pages on the standard ports can be imported.",
            ImportFailure.NotAllowedByRobots =>
                "The site's robots.txt stopped this import. It is ignored now, so try again.",
            ImportFailure.TooLarge => "The page is larger than the size limit.",
            ImportFailure.NotAWebPage => "The address did not give a web page.",
            ImportFailure.TimedOut => "The site took too long to answer.",
            ImportFailure.Unreachable =>
                "The site could not be reached, or sent the fetcher around in circles.",
            ImportFailure.BadStatus => "The site answered with an error instead of the page.",
            ImportFailure.NothingReadable =>
                "The page was fetched, but no recipe could be read from it. It does not publish one in a form this reader understands, and no model could read one from its text.",
            _ => "The page could not be fetched.",
        };
}
