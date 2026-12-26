using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Eaters;
using KungFood.Interactors.Storage;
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
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        var search = query.Search?.Trim();
        if (search is { Length: > RecipeRules.SearchMaxLength })
            return Result.Fail<IReadOnlyList<RecipeListing>>(new SearchTooLong());
        var tagKeys = RecipeTags.ToKeys(RecipeTags.CleanAll(query.Tags)).Distinct().ToList();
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
        var cookbookIds = (
            await cookbooks.ListMembershipsAsync(householdId, cancellationToken)
        ).ToLookup(m => m.RecipeId, m => m.CookbookId);
        var cooked = await RecipeListingCooking.AddCookingAsync(
            householdId,
            listed,
            cookLog,
            households,
            eaters,
            cancellationToken
        );
        return Result.Ok<IReadOnlyList<RecipeListing>>([
            .. cooked.Select(r =>
                r with
                {
                    Photo = byRecipe.GetValueOrDefault(r.Id),
                    CookbookIds = cookbookIds.Contains(r.Id) ? [.. cookbookIds[r.Id]] : null,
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
        if (RecipeTags.FindNameFault(command.To) is { } fault)
            return Result.Fail<RecipeTagCount>(new TagNameInvalid(fault));
        var to = RecipeTags.Clean(command.To)!;
        var fromKey = TagKey.BuildTagKey(command.From);
        var toKey = TagKey.BuildTagKey(to);

        var inUse = await recipes.ListTagsAsync(householdId, cancellationToken);
        if (inUse.All(t => TagKey.BuildTagKey(t.Label) != fromKey))
            return Result.Fail<RecipeTagCount>(new NoSuchTag());
        if (
            toKey != fromKey
            && inUse.FirstOrDefault(t => TagKey.BuildTagKey(t.Label) == toKey) is { } kept
        )
            to = kept.Label;

        foreach (
            var listed in await recipes.ListAsync(householdId, [fromKey], null, cancellationToken)
        )
        {
            var renamed = await SaveTagsAsync(
                recipes,
                clock,
                command.Caller,
                listed.Id,
                tags => Result.Ok(RecipeTags.Rename(tags, fromKey, to)),
                cancellationToken
            );
            if (renamed.IsFailed)
                return renamed.ToResult<RecipeTagCount>();
        }

        return Result.Ok(
            (await recipes.ListTagsAsync(householdId, cancellationToken)).FirstOrDefault(t =>
                TagKey.BuildTagKey(t.Label) == toKey
            ) ?? new RecipeTagCount(to, 0)
        );
    }

    public static async Task<Result<int>> Handle(
        AddSuggestedCookbookTags command,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<int>(new NoSuchCookbook());
        if (!CookbookRules.IsTagSuggestionFor(command.Tags, cookbook))
            return Result.Fail<int>(new SuggestedTagsMismatch());
        foreach (var tag in command.Tags)
            if (RecipeTags.FindNameFault(tag.Label) is { } fault)
                return Result.Fail<int>(new TagNameInvalid(fault));

        var labelsFor = new Dictionary<Guid, List<string>>();
        var sent = new Dictionary<string, string>();
        foreach (var tag in command.Tags)
        {
            var label = RecipeTags.Clean(tag.Label)!;
            label = sent.TryAdd(TagKey.BuildTagKey(label), label)
                ? label
                : sent[TagKey.BuildTagKey(label)];
            foreach (var id in tag.RecipeIds)
            {
                var labels = labelsFor.TryGetValue(id, out var held) ? held : labelsFor[id] = [];
                if (!labels.Contains(label))
                    labels.Add(label);
            }
        }

        var listings = (
            await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
        ).ToDictionary(r => r.Id);
        if (
            labelsFor.Any(
                (recipe) =>
                    listings.TryGetValue(recipe.Key, out var listing)
                    && RecipeTags.Add(listing.Tags ?? [], recipe.Value) is null
            )
        )
            return Result.Fail<int>(new SuggestedTagsMismatch());

        var changed = 0;
        foreach (var recipeId in cookbook.RecipeIds.Where(labelsFor.ContainsKey))
        {
            var labels = labelsFor[recipeId];
            var saved = await SaveTagsAsync(
                recipes,
                clock,
                command.Caller,
                recipeId,
                tags =>
                    RecipeTags.Add(tags, labels) is { } added
                        ? Result.Ok(added)
                        : Result.Fail<IReadOnlyList<string>>(new SuggestedTagsMismatch()),
                cancellationToken
            );
            if (saved.IsFailed)
                return saved.ToResult<int>();
            if (saved.Value)
                changed++;
        }
        return Result.Ok(changed);
    }

    public static async Task<Result<RecipeTagsSet>> Handle(
        SetRecipeTags command,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var tags = RecipeFactsBuilder.BuildTags(command.Tags);
        if (tags.IsFailed)
            return tags.ToResult<RecipeTagsSet>();

        IReadOnlyList<string> before = [];
        var saved = await SaveTagsAsync(
            recipes,
            clock,
            command.Caller,
            command.RecipeId,
            current =>
            {
                before = current;
                return tags;
            },
            cancellationToken
        );
        if (saved.IsFailed)
            return saved.ToResult<RecipeTagsSet>();

        return
            await recipes.FindAsync(command.Caller.HouseholdId, command.RecipeId, cancellationToken)
                is { } recipe
            ? Result.Ok(
                new RecipeTagsSet(recipe.Id, recipe.Title, recipe.Version, recipe.Tags, before)
            )
            : Result.Fail<RecipeTagsSet>(new NoSuchRecipe());
    }

    /// <summary>Saves the recipe with the tags <paramref name="change"/> makes of its own, as its next version by the caller, read again up to three times. False when nothing changed.</summary>
    private static async Task<Result<bool>> SaveTagsAsync(
        IRecipeRepository recipes,
        TimeProvider clock,
        Caller caller,
        Guid recipeId,
        Func<IReadOnlyList<string>, Result<IReadOnlyList<string>>> change,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 0; attempt < TagSaveAttempts; attempt++)
        {
            if (
                await recipes.FindAsync(caller.HouseholdId, recipeId, cancellationToken)
                is not { } current
            )
                return Result.Ok(false);
            var tags = change(current.Tags);
            if (tags.IsFailed)
                return tags.ToResult<bool>();
            if (tags.Value.SequenceEqual(current.Tags))
                return Result.Ok(false);
            if (
                await recipes.ReplaceAsync(
                    caller.HouseholdId,
                    current with
                    {
                        Tags = tags.Value,
                        UpdatedAt = clock.GetUtcNow(),
                        Version = current.Version + 1,
                    },
                    current.Version,
                    new RecipeSavedBy(caller.AccountId, TagsOnly: true),
                    cancellationToken
                )
            )
                return Result.Ok(true);
        }
        return Result.Fail<bool>(new RecipeVersionConflict());
    }

    private const int TagSaveAttempts = 3;

    public static async Task<Result<Recipe>> Handle(
        GetRecipe query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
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

        var roster = await EaterRoster.ReadAsync(
            householdId,
            households,
            eaters,
            cancellationToken
        );
        var foodsToCheck = await RecipeFoodsToCheck.ReadAsync(
            householdId,
            roster,
            [found.Id],
            recipes,
            foods,
            cancellationToken
        );
        return Result.Ok(
            RecipeReading.AnnotateFoods(
                found,
                await foods.GetAsync(cancellationToken),
                roster,
                await weights.ListAsync(householdId, cancellationToken),
                foodsToCheck.GetValueOrDefault(found.Id, [])
            ) with
            {
                Photo = await photos.FindAsync(householdId, query.RecipeId, cancellationToken),
                CookLog = CookLogRules.Summarise(
                    await cookLog.ListAsync(householdId, query.RecipeId, cancellationToken)
                ),
            }
        );
    }

    public static async Task<Result<ScaledRecipe>> Handle(
        GetScaledRecipe query,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } found
        )
            return Result.Fail<ScaledRecipe>(new NoSuchRecipe());

        var factor = ResolveScaleFactor(found, query);
        if (factor.IsFailed)
            return factor.ToResult<ScaledRecipe>();

        var recipe = await RecipeReading.WithFoodsAsync(
            found,
            query.Caller.HouseholdId,
            foods,
            weights,
            cancellationToken
        );
        return Result.Ok(RecipeScaling.Scale(recipe, factor.Value, query.Units));
    }

    public static async Task<Result<PrintableRecipe>> Handle(
        GetPrintableRecipe query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await recipes.FindAsync(householdId, query.RecipeId, cancellationToken) is not { } found
        )
            return Result.Fail<PrintableRecipe>(new NoSuchRecipe());

        var factor = query.Scale is null
            ? Rational.One
            : IngredientLineParser.ParseAmount(query.Scale) ?? Rational.Zero;
        if (!RecipeAmounts.IsScale(factor))
            return Result.Fail<PrintableRecipe>(
                new RecipeScaleInvalid(
                    "The scale must be an exact amount above 0, such as 3/2, 2 or 1.5."
                )
            );

        var recipe = await RecipeReading.WithFoodsAsync(
            found,
            householdId,
            foods,
            weights,
            cancellationToken
        ) with
        {
            Photo = await photos.FindAsync(householdId, found.Id, cancellationToken),
        };
        return Result.Ok(
            new PrintableRecipe(
                recipe,
                factor,
                RecipeAmounts.ShowIngredients(recipe, factor, query.View)
            )
        );
    }

    private static Result<Rational> ResolveScaleFactor(Recipe recipe, GetScaledRecipe query)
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
            var byServings = ServingsScale.CalculateFactor(baseAmount, wanted);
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
        IHouseholdFoodWeightRepository weights,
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
        }

        var now = clock.GetUtcNow();
        var built = RecipeBuilder.Build(
            Guid.CreateVersion7(),
            command.Title,
            command.IngredientGroups,
            command.StepGroups,
            RecipeIdentities.CreateForNewRecipe(),
            now,
            now,
            1,
            command.Facts
        );
        if (built.IsFailed)
            return (built, []);
        var linked = await SubRecipeLinkChecker.CheckAsync(
            householdId,
            built.Value,
            isNew: true,
            recipes,
            cancellationToken
        );
        if (linked.IsFailed)
            return (linked, []);

        var recipe = linked.Value with { Provenance = command.Provenance };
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
                    import.FileName,
                    DriveFileId: import.DriveFileId
                ),
            };
            if (!await imports.MarkSavedAsync(householdId, import.Id, recipe.Id, cancellationToken))
                return (Result.Fail<Recipe>(new ImportAlreadySaved()), []);
            held = await imports.TakeImageAsync(householdId, import.Id, cancellationToken);
        }

        await recipes.AddAsync(householdId, recipe, command.Caller.AccountId, cancellationToken);
        recipe = await RecipeReading.WithFoodsAsync(
            recipe,
            householdId,
            foods,
            weights,
            cancellationToken
        );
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
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var saved = await RecipeSaving.UpdateAsync(
            householdId,
            new RecipeSavedBy(command.Caller.AccountId),
            command.RecipeId,
            command.Version,
            new RecipeContent(
                command.Title,
                command.IngredientGroups,
                command.StepGroups,
                command.Facts
            ),
            keepTags: false,
            recipes,
            clock,
            cancellationToken
        );
        if (saved.IsFailed)
            return saved;

        var updated = saved.Value;
        return Result.Ok(
            await RecipeReading.WithFoodsAsync(
                updated,
                householdId,
                foods,
                weights,
                cancellationToken
            ) with
            {
                Photo = await photos.FindAsync(householdId, updated.Id, cancellationToken),
                CookLog = CookLogRules.Summarise(
                    await cookLog.ListAsync(householdId, updated.Id, cancellationToken)
                ),
            }
        );
    }

    public static async Task<Result<AssistantRecipeSaved>> Handle(
        SaveRecipeFromAssistant command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IImportRepository imports,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var making = command.RecipeId is null;
        if (making && command.Version is not null)
            return Fail("version", "is only given when changing a recipe, with its id");
        if (!making && command.Version is null)
            return Fail("version", "is missing; give the version get_recipe returned");

        var facts = ReadAssistantFacts(command);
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
            .Select(group => new StepGroupInput(
                group.Name,
                [.. (group.Steps ?? []).Select(text => new StepInput((text ?? "").Trim()))]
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
                        Method = ExtractionSource.AssistantSaved,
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
                            ExtractionSource.AssistantSaved,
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
                    weights,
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
                weights,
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

    private static Result<RecipeFactsInput> ReadAssistantFacts(SaveRecipeFromAssistant command)
    {
        YieldInput? yield = null;
        if (!string.IsNullOrWhiteSpace(command.Yield))
        {
            var read = YieldReader.Read(command.Yield);
            if (read is null || !FitsLong(read.Amount) || !FitsLong(read.AmountTo))
                return Result.Fail<RecipeFactsInput>(
                    new RecipeInvalid(
                        "yield",
                        $"could not be read; write it as words of at most {RecipeRules.YieldUnitMaxLength} characters, such as \"4 servings\" or \"Makes 24 cookies\""
                    )
                );
            yield = new YieldInput(
                (long?)read.Amount?.Numerator,
                (long?)read.Amount?.Denominator,
                (long?)read.AmountTo?.Numerator,
                (long?)read.AmountTo?.Denominator,
                read.Unit
            );
        }

        return Result.Ok(
            new RecipeFactsInput(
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
        HouseholdFiles blobs,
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

        var saves = await recipes.ListSavesAsync(householdId, query.RecipeId, cancellationToken);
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
            : Result.Ok(RecipeDiff.Compare(from, to));
    }

    public static async Task<Result<Recipe>> Handle(
        RestoreRecipeVersion command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        IHouseholdFoodWeightRepository weights,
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
            return Result.Fail<Recipe>(new RecipeVersionConflict());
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

        var restored = (
            await SubRecipeLinkChecker.DropBrokenLinksAsync(
                householdId,
                saved,
                recipes,
                cancellationToken
            )
        ) with
        {
            CreatedAt = current.CreatedAt,
            UpdatedAt = clock.GetUtcNow(),
            Version = current.Version + 1,
            Provenance = current.Provenance,
            CopiedFrom = current.CopiedFrom,
        };
        return await recipes.ReplaceAsync(
            householdId,
            restored,
            current.Version,
            command.Caller.AccountId,
            cancellationToken
        )
            ? Result.Ok(
                await RecipeReading.WithFoodsAsync(
                    restored,
                    householdId,
                    foods,
                    weights,
                    cancellationToken
                ) with
                {
                    Photo = await photos.FindAsync(householdId, restored.Id, cancellationToken),
                    CookLog = CookLogRules.Summarise(
                        await cookLog.ListAsync(householdId, restored.Id, cancellationToken)
                    ),
                }
            )
            : Result.Fail<Recipe>(new RecipeVersionConflict());
    }
}
