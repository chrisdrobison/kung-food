using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Eaters;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Recipes;

[WolverineHandler]
public static class RecipesHandlers
{
    public static async Task<Result<IReadOnlyList<RecipeListing>>> Handle(
        ListRecipes query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        ICookbookRepository cookbooks,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        var search = query.Search?.Trim();
        if (search is { Length: > RecipeRules.SearchMaxLength })
            return Result.Fail<IReadOnlyList<RecipeListing>>(new SearchTooLong());
        var tagKeys = RecipeTags.Keys(RecipeTags.CleanAll(query.Tags)).Distinct().ToList();
        if (tagKeys.Count > RecipeTags.FilterMax)
            return Result.Fail<IReadOnlyList<RecipeListing>>(new TooManyTagFilters());

        if (
            query.CookbookId is { } cookbookId
            && await cookbooks.FindAsync(householdId, cookbookId, cancellationToken) is null
        )
            return Result.Fail<IReadOnlyList<RecipeListing>>(new NoSuchCookbook());

        var listed = string.IsNullOrEmpty(search)
            ? await recipes.ListAsync(householdId, tagKeys, query.CookbookId, cancellationToken)
            : await recipes.SearchAsync(
                householdId,
                search,
                RecipeRules.SearchResultLimit,
                tagKeys,
                query.CookbookId,
                cancellationToken
            );
        var byRecipe = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );
        var lastCooked = (
            await cookLog.ListLastCookedAsync(householdId, cancellationToken)
        ).ToDictionary(c => c.RecipeId, c => c.LastCookedOn);
        return Result.Ok<IReadOnlyList<RecipeListing>>([
            .. listed.Select(r =>
                r with
                {
                    Photo = byRecipe.GetValueOrDefault(r.Id),
                    LastCookedOn = lastCooked.TryGetValue(r.Id, out var on) ? on : null,
                }
            ),
        ]);
    }

    public static async Task<IReadOnlyList<RecipeTagCount>> Handle(
        ListRecipeTags query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    ) => await recipes.ListTagsAsync(query.Caller.HouseholdId, cancellationToken);

    public static async Task<Result<RecipeTagCount>> Handle(
        RenameTag command,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (RecipeTags.NameFault(command.To) is { } fault)
            return Result.Fail<RecipeTagCount>(new TagNameInvalid(fault));
        var to = RecipeTags.Clean(command.To)!;
        var fromKey = TagKey.Of(command.From);
        var toKey = TagKey.Of(to);

        var inUse = await recipes.ListTagsAsync(householdId, cancellationToken);
        if (inUse.All(t => TagKey.Of(t.Label) != fromKey))
            return Result.Fail<RecipeTagCount>(new NoSuchTag());
        if (toKey != fromKey && inUse.FirstOrDefault(t => TagKey.Of(t.Label) == toKey) is { } kept)
            to = kept.Label;

        foreach (
            var listed in await recipes.ListAsync(householdId, [fromKey], null, cancellationToken)
        )
        {
            var renamed = false;
            for (var attempt = 0; attempt < RenameAttempts && !renamed; attempt++)
            {
                if (
                    await recipes.FindAsync(householdId, listed.Id, cancellationToken)
                    is not { } current
                )
                    break;
                var tags = RecipeTags.Rename(current.Tags, fromKey, to);
                if (tags.SequenceEqual(current.Tags))
                    break;
                renamed = await recipes.ReplaceAsync(
                    householdId,
                    current with
                    {
                        Tags = tags,
                        UpdatedAt = clock.GetUtcNow(),
                        Version = current.Version + 1,
                    },
                    current.Version,
                    command.Caller.AccountId,
                    cancellationToken
                );
                if (!renamed && attempt == RenameAttempts - 1)
                    return Result.Fail<RecipeTagCount>(new RecipeChanged());
            }
        }

        return Result.Ok(
            (await recipes.ListTagsAsync(householdId, cancellationToken)).FirstOrDefault(t =>
                TagKey.Of(t.Label) == toKey
            ) ?? new RecipeTagCount(to, 0)
        );
    }

    private const int RenameAttempts = 3;

    public static async Task<Result<Recipe>> Handle(
        GetRecipe query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is not { } found
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());

        var catalogue = await foods.GetAsync(cancellationToken);
        var recipe = found.WithKnownFoods(catalogue);
        var roster = await EaterRoster.ReadAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        return Result.Ok(
            recipe with
            {
                Photo = await photos.FindAsync(householdId, query.RecipeId, cancellationToken),
                CookLog = CookLogRules.Summarise(
                    await cookLog.ListAsync(householdId, query.RecipeId, cancellationToken)
                ),
                FoodConflicts = FoodConflicts.For(found.MatchedLines(catalogue), roster),
                HouseholdAvoidsFoods = roster.Any(e => e.FoodExclusions.Count > 0),
            }
        );
    }

    public static async Task<Result<ScaledRecipe>> Handle(
        GetScaledRecipe query,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } found
        )
            return Result.Fail<ScaledRecipe>(new NoSuchRecipe());

        var factor = ScaleFactor(found, query);
        if (factor.IsFailed)
            return factor.ToResult<ScaledRecipe>();

        var recipe = found.WithKnownFoods(await foods.GetAsync(cancellationToken));
        return Result.Ok(RecipeScaling.Scale(recipe, factor.Value, query.Units));
    }

    private static Result<Rational> ScaleFactor(Recipe recipe, GetScaledRecipe query)
    {
        if (query.Scale is not null && query.Servings is not null)
            return Result.Fail<Rational>(
                new RecipeScaleInvalid("Give a scale or a number of servings, not both.")
            );
        if (query.Servings is not null)
        {
            if (recipe.Yield is not { Amount: { } baseAmount })
                return Result.Fail<Rational>(
                    new RecipeScaleInvalid(
                        "This recipe's yield has no amount, so it cannot be scaled by servings. Give a scale such as 3/2 instead."
                    )
                );
            if (
                IngredientLineParser.ParseAmount(query.Servings) is not { } wanted
                || wanted.Sign <= 0
            )
                return Result.Fail<Rational>(
                    new RecipeScaleInvalid("Servings must be a number above 0, such as 6 or 4.5.")
                );
            var byServings = ServingsScale.Factor(baseAmount, wanted);
            return RecipeScaling.IsAllowed(byServings)
                ? Result.Ok(byServings)
                : Result.Fail<Rational>(
                    new RecipeScaleInvalid(
                        "That number of servings is too far from the recipe's yield."
                    )
                );
        }

        if (query.Scale is null)
            return Result.Ok(Rational.One);
        return
            IngredientLineParser.ParseAmount(query.Scale) is { } scale
            && RecipeScaling.IsAllowed(scale)
            ? Result.Ok(scale)
            : Result.Fail<Rational>(
                new RecipeScaleInvalid(
                    "The scale must be an exact amount above 0 and at most a million, such as 3/2, 2 or 1.5."
                )
            );
    }

    public static async Task<(Result<Recipe>, OutgoingMessages)> Handle(
        CreateRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImportRepository imports,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        Import? import = null;
        if (command.ImportId is { } importId)
        {
            import = await imports.FindAsync(householdId, importId, cancellationToken);
            if (import is null)
                return (Result.Fail<Recipe>(new NoSuchImport()), []);
            if (import.Status == ImportStatus.Saved)
                return (Result.Fail<Recipe>(new ImportAlreadySaved()), []);
            if (import is not { Status: ImportStatus.Drafted, Draft: not null, Snapshot: not null })
                return (Result.Fail<Recipe>(new ImportHasNoDraft()), []);
            if (import.Draft!.HasAiMarks && !command.AiReviewed)
                return (Result.Fail<Recipe>(new ImportNeedsAiReview()), []);
        }

        var now = clock.GetUtcNow();
        var built = RecipeBuilder.Build(
            Guid.CreateVersion7(),
            command.Title,
            command.IngredientGroups,
            command.StepGroups,
            RecipeIdentities.ForNew(),
            now,
            now,
            1,
            command.Facts
        );
        if (built.IsFailed)
            return (built, []);

        var recipe = built.Value with { Provenance = command.Provenance };
        ImportImage? held = null;
        if (import is not null)
        {
            recipe = recipe with
            {
                Provenance = new RecipeProvenance(
                    import.Snapshot!.FinalUrl,
                    import.Draft!.Method,
                    import.Id,
                    import.Snapshot.FetchedAt,
                    IngredientLineParser.Version,
                    import.Draft.AiModels.Count > 0
                        ? string.Join(", ", import.Draft.AiModels)
                        : null,
                    import.FileName
                ),
            };
            if (!await imports.MarkSavedAsync(householdId, import.Id, recipe.Id, cancellationToken))
                return (Result.Fail<Recipe>(new ImportAlreadySaved()), []);
            held = await imports.TakeImageAsync(householdId, import.Id, cancellationToken);
        }

        await recipes.AddAsync(householdId, recipe, command.Caller.AccountId, cancellationToken);
        recipe = recipe.WithKnownFoods(await foods.GetAsync(cancellationToken));
        if (held is not { State: ImportImageState.Kept } image)
            return (Result.Ok(recipe), []);

        // The import's original becomes the recipe's photo, so it is removed once, with the photo; the preview is only for review.
        if (!command.KeepPhoto)
            return (Result.Ok(recipe), [new RemovePhotoBlobs(command.Caller, image.Blobs)]);

        var photo = new RecipePhoto(
            Guid.CreateVersion7(),
            recipe.Id,
            image.Original!.Value,
            image.Format!.Value,
            image.Width,
            image.Height,
            RecipePhotoState.Processing,
            command.Caller.AccountId,
            now
        );
        await photos.ReplaceAsync(householdId, photo, cancellationToken);
        return (
            Result.Ok(recipe with { Photo = photo }),
            [
                new MakePhotoVariants(command.Caller, recipe.Id, photo.Id),
                new RemovePhotoBlobs(command.Caller, [image.Preview!.Value]),
            ]
        );
    }

    public static async Task<Result<Recipe>> Handle(
        UpdateRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } current
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());
        if (command.Version is null)
            return Result.Fail<Recipe>(new RecipeInvalid("version", "is missing"));
        if (command.Version != current.Version)
            return Result.Fail<Recipe>(new RecipeChanged());

        var built = RecipeBuilder.Build(
            current.Id,
            command.Title,
            command.IngredientGroups,
            command.StepGroups,
            RecipeIdentities.Of(current),
            current.CreatedAt,
            clock.GetUtcNow(),
            current.Version + 1,
            command.Facts
        );
        if (built.IsFailed)
            return built;

        var updated = built.Value with { Provenance = current.Provenance };
        return await recipes.ReplaceAsync(
            householdId,
            updated,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? Result.Ok(
                updated.WithKnownFoods(await foods.GetAsync(cancellationToken)) with
                {
                    Photo = await photos.FindAsync(householdId, updated.Id, cancellationToken),
                    CookLog = CookLogRules.Summarise(
                        await cookLog.ListAsync(householdId, updated.Id, cancellationToken)
                    ),
                }
            )
            : Result.Fail<Recipe>(new RecipeChanged());
    }

    public static async Task<Result<AssistantRecipeSaved>> Handle(
        SaveRecipeFromAssistant command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IImportRepository imports,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var making = command.RecipeId is null;
        if (making && command.Version is not null)
            return Fail("version", "is only given when changing a recipe, with its id");
        if (!making && command.Version is null)
            return Fail("version", "is missing; give the version get_recipe returned");

        var facts = AssistantFacts(command);
        if (facts.IsFailed)
            return facts.ToResult<AssistantRecipeSaved>();

        Uri? source = null;
        if (making && !string.IsNullOrWhiteSpace(command.SourceUrl))
        {
            source = ImportRules.ParseSource(command.SourceUrl);
            if (source is null)
                return Fail(
                    "sourceUrl",
                    "must be a web address starting with http:// or https://, without a user name or password"
                );
        }

        var (ingredients, read, unsure) = AssistantRecipeLines.Read(command.IngredientGroups ?? []);
        var steps = (command.StepGroups ?? [])
            .Select(group => new StepGroupDraft(
                group.Name,
                [.. (group.Steps ?? []).Select(text => new StepDraft((text ?? "").Trim()))]
            ))
            .ToList();

        Result<Recipe> saved;
        ImportDuplicate? resembles = null;
        if (making)
        {
            var known = await recipes.ListFingerprintsAsync(
                command.Caller.HouseholdId,
                DuplicateCheck.RecipesCompared,
                cancellationToken
            );
            resembles = DuplicateCheck
                .Find(
                    new ImportDraft
                    {
                        Title = command.Title,
                        IngredientGroups = read,
                        Method = ExtractedMethod.AssistantSaved,
                        Completeness = new CompletenessScore(true, true, true, false),
                    },
                    source is null ? [] : [source],
                    known
                )
                .FirstOrDefault();
            saved = (
                await Handle(
                    new CreateRecipe(
                        command.Caller,
                        command.Title,
                        ingredients,
                        steps,
                        Facts: facts.Value,
                        Provenance: new RecipeProvenance(
                            source,
                            ExtractedMethod.AssistantSaved,
                            null,
                            clock.GetUtcNow(),
                            IngredientLineParser.Version,
                            AssistantTokenName: command.Assistant.TokenName,
                            AssistantTokenId: command.Assistant.TokenId
                        )
                    ),
                    recipes,
                    photos,
                    imports,
                    foods,
                    clock,
                    cancellationToken
                )
            ).Item1;
        }
        else
            saved = await Handle(
                new UpdateRecipe(
                    command.Caller,
                    command.RecipeId!.Value,
                    command.Version,
                    command.Title,
                    ingredients,
                    steps,
                    facts.Value
                ),
                recipes,
                photos,
                cookLog,
                foods,
                clock,
                cancellationToken
            );

        return saved.IsFailed
            ? saved.ToResult<AssistantRecipeSaved>()
            : Result.Ok(
                new AssistantRecipeSaved(
                    RecipeScaling.Scale(saved.Value, Rational.One, RecipeUnits.Us),
                    making,
                    unsure,
                    resembles
                )
            );

        static Result<AssistantRecipeSaved> Fail(string field, string reason) =>
            Result.Fail<AssistantRecipeSaved>(new RecipeInvalid(field, reason));
    }

    private static Result<RecipeFactsDraft> AssistantFacts(SaveRecipeFromAssistant command)
    {
        YieldDraft? yield = null;
        if (!string.IsNullOrWhiteSpace(command.Yield))
        {
            var read = YieldReader.Read(command.Yield);
            if (read is null || !FitsLong(read.Amount) || !FitsLong(read.AmountTo))
                return Result.Fail<RecipeFactsDraft>(
                    new RecipeInvalid(
                        "yield",
                        $"could not be read; write it as words of at most {RecipeRules.YieldUnitMaxLength} characters, such as \"4 servings\" or \"Makes 24 cookies\""
                    )
                );
            yield = new YieldDraft(
                (long?)read.Amount?.Numerator,
                (long?)read.Amount?.Denominator,
                (long?)read.AmountTo?.Numerator,
                (long?)read.AmountTo?.Denominator,
                read.Unit
            );
        }

        return Result.Ok(
            new RecipeFactsDraft(
                yield,
                command.PrepMinutes,
                command.CookMinutes,
                command.TotalMinutes,
                command.Notes,
                command.Tags
            )
        );

        static bool FitsLong(Rational? amount) =>
            amount is not { } value
            || (value.Numerator <= long.MaxValue && value.Denominator <= long.MaxValue);
    }

    public static async Task<(Result, OutgoingMessages)> Handle(
        DeleteRecipe command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImportRepository imports,
        IBlobStore blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var import = await imports.FindByRecipeAsync(
            householdId,
            command.RecipeId,
            cancellationToken
        );
        var photo = await photos.FindAsync(householdId, command.RecipeId, cancellationToken);
        var removed = await recipes.RemoveAsync(householdId, command.RecipeId, cancellationToken);
        var marked =
            import is not null
            && await imports.MarkRecipeDeletedAsync(
                householdId,
                import.Id,
                command.Caller.AccountId,
                clock.GetUtcNow(),
                cancellationToken
            );
        if (!removed && !marked)
            return (Result.Fail(new NoSuchRecipe()), []);

        if (marked && import!.Snapshot is { } snapshot)
        {
            try
            {
                await blobs.RemoveAsync(householdId, snapshot.Blob, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                logs.CreateLogger("KungFood.Recipes")
                    .LogError(
                        failure,
                        "The snapshot {Blob} of import {ImportId} was not removed after its recipe was deleted.",
                        snapshot.Blob.Value,
                        import.Id
                    );
            }
        }

        var leftover = marked
            ? await imports.TakeImageAsync(householdId, import!.Id, cancellationToken)
            : null;
        IReadOnlyList<BlobId> blobsToRemove = [.. photo?.Blobs ?? [], .. leftover?.Blobs ?? []];
        return (
            Result.Ok(),
            blobsToRemove.Count > 0 ? [new RemovePhotoBlobs(command.Caller, blobsToRemove)] : []
        );
    }

    public static async Task<Result<IReadOnlyList<RecipeVersionListing>>> Handle(
        ListRecipeVersions query,
        IRecipeRepository recipes,
        IAccountRepository accounts,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<RecipeVersionListing>>(new NoSuchRecipe());

        var saves = await recipes.ListVersionsAsync(householdId, query.RecipeId, cancellationToken);
        var names = new Dictionary<Guid, string?>();
        foreach (var account in saves.Select(s => s.SavedBy).Distinct())
            names[account] = (await accounts.FindAsync(account, cancellationToken))?.DisplayName;

        return Result.Ok<IReadOnlyList<RecipeVersionListing>>([
            .. saves.Select(s => new RecipeVersionListing(
                s.Version,
                s.SavedBy,
                names[s.SavedBy],
                s.SavedAt
            )),
        ]);
    }

    public static async Task<Result<IReadOnlyList<RecipeChange>>> Handle(
        CompareRecipeVersions query,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is null)
            return Result.Fail<IReadOnlyList<RecipeChange>>(new NoSuchRecipe());

        var from = await recipes.FindVersionAsync(
            householdId,
            query.RecipeId,
            query.From,
            cancellationToken
        );
        var to = await recipes.FindVersionAsync(
            householdId,
            query.RecipeId,
            query.To,
            cancellationToken
        );
        return from is null || to is null
            ? Result.Fail<IReadOnlyList<RecipeChange>>(new NoSuchRecipeVersion())
            : Result.Ok(RecipeDiff.Between(from, to));
    }

    public static async Task<Result<Recipe>> Handle(
        RestoreRecipeVersion command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, command.RecipeId, cancellationToken)
            is not { } current
        )
            return Result.Fail<Recipe>(new NoSuchRecipe());
        if (command.ExpectedVersion is null)
            return Result.Fail<Recipe>(new RecipeInvalid("version", "is missing"));
        if (command.ExpectedVersion != current.Version)
            return Result.Fail<Recipe>(new RecipeChanged());
        if (
            await recipes.FindVersionAsync(
                householdId,
                command.RecipeId,
                command.Version,
                cancellationToken
            )
            is not { } saved
        )
            return Result.Fail<Recipe>(new NoSuchRecipeVersion());

        var restored = saved with
        {
            CreatedAt = current.CreatedAt,
            UpdatedAt = clock.GetUtcNow(),
            Version = current.Version + 1,
            Provenance = current.Provenance,
        };
        return await recipes.ReplaceAsync(
            householdId,
            restored,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? Result.Ok(
                restored.WithKnownFoods(await foods.GetAsync(cancellationToken)) with
                {
                    Photo = await photos.FindAsync(householdId, restored.Id, cancellationToken),
                    CookLog = CookLogRules.Summarise(
                        await cookLog.ListAsync(householdId, restored.Id, cancellationToken)
                    ),
                }
            )
            : Result.Fail<Recipe>(new RecipeChanged());
    }
}
