using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Models;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.Models;
using KungFood.Interactors.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Cookbooks;

[WolverineHandler]
public static class CookbooksHandlers
{
    public static async Task<IReadOnlyList<CookbookListing>> Handle(
        ListCookbooks query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await CookbookListingReading.ReadListingsAsync(
            query.Caller.HouseholdId,
            await cookbooks.ListAsync(query.Caller.HouseholdId, cancellationToken),
            recipes,
            photos,
            shares,
            households,
            cancellationToken
        );

    public static async Task<Result<CookbookContents>> Handle(
        GetCookbook query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<CookbookContents>(new NoSuchCookbook());

        return Result.Ok(
            new CookbookContents(
                cookbook,
                await RecipeListingCooking.AddCookingAsync(
                    householdId,
                    await CookbookRecipes.ListAsync(
                        householdId,
                        cookbook,
                        recipes,
                        photos,
                        cancellationToken
                    ),
                    cookLog,
                    households,
                    eaters,
                    cancellationToken
                )
            )
        );
    }

    public static async Task<Result<PrintableCookbook>> Handle(
        GetPrintableCookbook query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<PrintableCookbook>(new NoSuchCookbook());

        var byId = (
            await recipes.ListByIdsAsync(householdId, cookbook.RecipeIds, cancellationToken)
        ).ToDictionary(r => r.Id);
        var ready = (await photos.ListAsync(householdId, cancellationToken))
            .Where(p => p.State == RecipePhotoState.Ready)
            .ToDictionary(p => p.RecipeId);
        return Result.Ok(
            new PrintableCookbook(
                cookbook,
                [
                    .. cookbook
                        .RecipeIds.Where(byId.ContainsKey)
                        .Select(id => byId[id] with { Photo = ready.GetValueOrDefault(id) }),
                ]
            )
        );
    }

    public static async Task<Result<Cookbook>> Handle(
        CreateCookbook command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (FindCookbookRefusal(command.Name, command.Description) is { } refusal)
            return Result.Fail<Cookbook>(refusal);

        var now = clock.GetUtcNow();
        var cookbook = new Cookbook(
            Guid.CreateVersion7(),
            CookbookRules.CleanName(command.Name),
            CookbookRules.CleanDescription(command.Description),
            now,
            now,
            []
        )
        {
            Colour = CookbookColours.PickLeastUsed(
                (await cookbooks.ListAsync(householdId, cancellationToken)).Select(c => c.Colour)
            ),
        };
        return
            await cookbooks.FindIdByNameKeyAsync(householdId, cookbook.NameKey, cancellationToken)
                is not null
            || !await cookbooks.AddAsync(householdId, cookbook, cancellationToken)
            ? Result.Fail<Cookbook>(new CookbookNameTaken())
            : Result.Ok(cookbook);
    }

    public static async Task<Result<CookbookListing>> Handle(
        UpdateCookbook command,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookbookShareRepository shares,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } current
        )
            return Result.Fail<CookbookListing>(new NoSuchCookbook());
        if (FindCookbookRefusal(command.Name, command.Description) is { } refusal)
            return Result.Fail<CookbookListing>(refusal);

        var updated = current with
        {
            Name = CookbookRules.CleanName(command.Name),
            Description = CookbookRules.CleanDescription(command.Description),
            // A number outside the enum binds from JSON; it changes nothing.
            Colour =
                command.Colour is { } colour && Enum.IsDefined(colour) ? colour : current.Colour,
            UpdatedAt = clock.GetUtcNow(),
        };
        var holder = await cookbooks.FindIdByNameKeyAsync(
            householdId,
            updated.NameKey,
            cancellationToken
        );
        if (
            (holder is not null && holder != current.Id)
            || !await cookbooks.UpdateDetailsAsync(householdId, updated, cancellationToken)
        )
            return Result.Fail<CookbookListing>(new CookbookNameTaken());

        var listings = await CookbookListingReading.ReadListingsAsync(
            householdId,
            [updated],
            recipes,
            photos,
            shares,
            households,
            cancellationToken
        );
        return Result.Ok(listings[0]);
    }

    public static async Task<Result> Handle(
        DeleteCookbook command,
        ICookbookRepository cookbooks,
        CancellationToken cancellationToken
    ) =>
        await cookbooks.RemoveAsync(
            command.Caller.HouseholdId,
            command.CookbookId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchCookbook());

    public static async Task<Result> Handle(
        SetCookbookCover command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (command.RecipeId is { } recipeId && !cookbook.RecipeIds.Contains(recipeId))
            return Result.Fail(new NoSuchRecipe());

        return await cookbooks.SetCoverAsync(
            householdId,
            command.CookbookId,
            command.RecipeId,
            clock.GetUtcNow(),
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchCookbook());
    }

    public static async Task<Result> Handle(
        SetRecipesDifferent command,
        ICookbookRepository cookbooks,
        IDifferentRecipesRepository different,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (!CookbookRules.IsDifferentMarkFor(command.RecipeIds, cookbook))
            return Result.Fail(new CookbookDuplicatesMismatch());

        if (command.Different)
            await different.RememberAllAsync(householdId, command.RecipeIds, cancellationToken);
        else
            await different.ForgetAllAsync(householdId, command.RecipeIds, cancellationToken);
        return Result.Ok();
    }

    public static async Task<Result> Handle(
        AddRecipeToCookbook command,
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
            return Result.Fail(new NoSuchCookbook());
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return Result.Fail(new NoSuchRecipe());
        if (cookbook.RecipeIds.Contains(command.RecipeId))
            return Result.Ok();
        if (cookbook.RecipeIds.Count >= CookbookRules.MaxRecipes)
            return Result.Fail(new CookbookFull(CookbookRules.MaxRecipes));

        await cookbooks.AddRecipeAsync(
            householdId,
            command.CookbookId,
            command.RecipeId,
            clock.GetUtcNow(),
            command.Caller.AccountId,
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result> Handle(
        RemoveRecipeFromCookbook command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (!cookbook.RecipeIds.Contains(command.RecipeId))
            return Result.Ok();

        await cookbooks.RemoveRecipeAsync(
            householdId,
            command.CookbookId,
            command.RecipeId,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result> Handle(
        SetCookbookOrder command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());
        if (!CookbookRules.IsOrderOf(command.RecipeIds, command.Sections, cookbook))
            return Result.Fail(new CookbookOrderMismatch());

        await cookbooks.SetOrderAsync(
            householdId,
            command.CookbookId,
            command.RecipeIds,
            command.Sections,
            clock.GetUtcNow(),
            cancellationToken
        );
        return Result.Ok();
    }

    public static async Task<Result<CookbookSection>> Handle(
        AddCookbookSection command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<CookbookSection>(new NoSuchCookbook());

        var name = CookbookRules.CleanName(command.Name);
        if (CookbookRules.FindNameProblem(name) is { } problem)
            return Result.Fail<CookbookSection>(new CookbookSectionNameInvalid(problem));
        var section = new CookbookSection(Guid.CreateVersion7(), name, []);
        if (cookbook.Sections.Count >= CookbookRules.MaxSections)
            return Result.Fail<CookbookSection>(
                new CookbookSectionsFull(CookbookRules.MaxSections)
            );
        if (cookbook.Sections.Any(s => s.NameKey == section.NameKey))
            return Result.Fail<CookbookSection>(new CookbookSectionNameTaken());

        return await cookbooks.AddSectionAsync(
            householdId,
            command.CookbookId,
            section,
            CookbookRules.MaxSections,
            clock.GetUtcNow(),
            cancellationToken
        ) switch
        {
            CookbookSectionChangeResult.Changed => Result.Ok(section),
            CookbookSectionChangeResult.Full => Result.Fail<CookbookSection>(
                new CookbookSectionsFull(CookbookRules.MaxSections)
            ),
            CookbookSectionChangeResult.NameTaken => Result.Fail<CookbookSection>(
                new CookbookSectionNameTaken()
            ),
            _ => Result.Fail<CookbookSection>(new NoSuchCookbook()),
        };
    }

    public static async Task<Result<IReadOnlyList<DuplicateGroup>>> Handle(
        FindCookbookDuplicates query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        IDifferentRecipesRepository different,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<IReadOnlyList<DuplicateGroup>>(new NoSuchCookbook());
        if (cookbook.RecipeIds.Count < 2)
            return Result.Ok<IReadOnlyList<DuplicateGroup>>([]);

        return Result.Ok(
            CookbookDuplicates.Find(
                cookbook.RecipeIds,
                await recipes.ListFingerprintsByRecipeIdsAsync(
                    householdId,
                    cookbook.RecipeIds,
                    cancellationToken
                ),
                await different.ListAmongAsync(householdId, cookbook.RecipeIds, cancellationToken)
            )
        );
    }

    public static async Task<Result<IReadOnlyList<SuggestedSection>>> Handle(
        SuggestCookbookSections query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<IReadOnlyList<SuggestedSection>>(new NoSuchCookbook());
        if (cookbook.UnsectionedRecipeIds.Count < SectionSuggestionReading.MinUnsectionedToAsk)
            return Result.Ok<IReadOnlyList<SuggestedSection>>([]);

        var byId = (
            await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
        ).ToDictionary(r => r.Id);
        var listed = cookbook
            .UnsectionedRecipeIds.Where(byId.ContainsKey)
            .Select(id => byId[id])
            .ToList();
        if (listed.Count < SectionSuggestionReading.MinUnsectionedToAsk)
            return Result.Ok<IReadOnlyList<SuggestedSection>>([]);

        var asked = await models.AskAsync<SectionSuggestionAnswer>(
            query.Caller,
            ModelCapability.SuggestCookbookSections,
            SectionSuggestionPrompt.Instructions,
            SectionSuggestionPrompt.BuildInput(cookbook, listed),
            cancellationToken
        );
        return asked.IsFailed
            ? asked.ToResult<IReadOnlyList<SuggestedSection>>()
            : Result.Ok(
                SectionSuggestionReading.Read(
                    cookbook,
                    [.. listed.Select(r => r.Id)],
                    asked.Value.Value
                )
            );
    }

    public static async Task<Result<IReadOnlyList<SuggestedTag>>> Handle(
        SuggestCookbookTags query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, query.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<IReadOnlyList<SuggestedTag>>(new NoSuchCookbook());

        var byId = (
            await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
        ).ToDictionary(r => r.Id);
        var listed = cookbook.RecipeIds.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
        if (listed.Count == 0)
            return Result.Ok<IReadOnlyList<SuggestedTag>>([]);

        var household = await recipes.ListTagsAsync(householdId, cancellationToken);
        var asked = await models.AskAsync<TagSuggestionAnswer>(
            query.Caller,
            ModelCapability.SuggestCookbookTags,
            TagSuggestionPrompt.Instructions,
            TagSuggestionPrompt.BuildInput(cookbook, listed, household),
            cancellationToken
        );
        return asked.IsFailed
            ? asked.ToResult<IReadOnlyList<SuggestedTag>>()
            : Result.Ok(TagSuggestionReading.Read(listed, household, asked.Value.Value));
    }

    public static async Task<Result<IReadOnlyList<CookbookSection>>> Handle(
        AddSuggestedCookbookSections command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<IReadOnlyList<CookbookSection>>(new NoSuchCookbook());
        if (!CookbookRules.IsSuggestionFor(command.Sections, cookbook))
            return Result.Fail<IReadOnlyList<CookbookSection>>(new SuggestedSectionsMismatch());

        var into = command
            .Sections.Where(s => s.SectionId is not null)
            .Select(s => new CookbookSectionOrder(s.SectionId!.Value, s.RecipeIds))
            .ToList();
        var made = command
            .Sections.Where(s => s.SectionId is null)
            .Select(s => new CookbookSection(
                Guid.CreateVersion7(),
                CookbookRules.CleanName(s.Name),
                s.RecipeIds
            ))
            .ToList();
        if (
            made.Select(s => CookbookRules.FindNameProblem(s.Name))
                .FirstOrDefault(p => p is not null) is
            { } problem
        )
            return Result.Fail<IReadOnlyList<CookbookSection>>(
                new CookbookSectionNameInvalid(problem)
            );
        if (cookbook.Sections.Count + made.Count > CookbookRules.MaxSections)
            return Result.Fail<IReadOnlyList<CookbookSection>>(
                new CookbookSectionsFull(CookbookRules.MaxSections)
            );
        var keys = cookbook.Sections.Select(s => s.NameKey).Concat(made.Select(s => s.NameKey));
        if (keys.Distinct().Count() != cookbook.Sections.Count + made.Count)
            return Result.Fail<IReadOnlyList<CookbookSection>>(new CookbookSectionNameTaken());

        var changed = await cookbooks.AddSuggestedSectionsAsync(
            householdId,
            command.CookbookId,
            into,
            made,
            CookbookRules.MaxSections,
            clock.GetUtcNow(),
            cancellationToken
        );
        if (changed != CookbookSectionChangeResult.Changed)
            return Result.Fail<IReadOnlyList<CookbookSection>>(
                changed switch
                {
                    CookbookSectionChangeResult.Full => (Error)
                        new CookbookSectionsFull(CookbookRules.MaxSections),
                    CookbookSectionChangeResult.NameTaken => new CookbookSectionNameTaken(),
                    CookbookSectionChangeResult.Mismatch => new SuggestedSectionsMismatch(),
                    _ => new NoSuchCookbook(),
                }
            );

        var now = await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken);
        return now is null
            ? Result.Fail<IReadOnlyList<CookbookSection>>(new NoSuchCookbook())
            : Result.Ok(now.Sections);
    }

    public static async Task<Result<CookbookSection>> Handle(
        RenameCookbookSection command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail<CookbookSection>(new NoSuchCookbook());
        if (cookbook.Sections.FirstOrDefault(s => s.Id == command.SectionId) is not { } current)
            return Result.Fail<CookbookSection>(new NoSuchCookbookSection());

        var name = CookbookRules.CleanName(command.Name);
        if (CookbookRules.FindNameProblem(name) is { } problem)
            return Result.Fail<CookbookSection>(new CookbookSectionNameInvalid(problem));
        var renamed = current with { Name = name };
        if (cookbook.Sections.Any(s => s.Id != current.Id && s.NameKey == renamed.NameKey))
            return Result.Fail<CookbookSection>(new CookbookSectionNameTaken());

        return await cookbooks.RenameSectionAsync(
            householdId,
            command.CookbookId,
            command.SectionId,
            name,
            clock.GetUtcNow(),
            cancellationToken
        ) switch
        {
            CookbookSectionChangeResult.Changed => Result.Ok(renamed),
            CookbookSectionChangeResult.NameTaken => Result.Fail<CookbookSection>(
                new CookbookSectionNameTaken()
            ),
            _ => Result.Fail<CookbookSection>(new NoSuchCookbookSection()),
        };
    }

    public static async Task<Result> Handle(
        RemoveCookbookSection command,
        ICookbookRepository cookbooks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await cookbooks.FindAsync(householdId, command.CookbookId, cancellationToken)
            is not { } cookbook
        )
            return Result.Fail(new NoSuchCookbook());

        return
            cookbook.Sections.Any(s => s.Id == command.SectionId)
            && await cookbooks.RemoveSectionAsync(
                householdId,
                command.CookbookId,
                command.SectionId,
                clock.GetUtcNow(),
                cancellationToken
            )
            ? Result.Ok()
            : Result.Fail(new NoSuchCookbookSection());
    }

    public static async Task<Result<IReadOnlyList<CookbookRef>>> Handle(
        ListCookbooksOfRecipe query,
        ICookbookRepository cookbooks,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        return await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken)
            ? Result.Ok(
                await cookbooks.ListForRecipeAsync(householdId, query.RecipeId, cancellationToken)
            )
            : Result.Fail<IReadOnlyList<CookbookRef>>(new NoSuchRecipe());
    }

    private static Error? FindCookbookRefusal(string? name, string? description)
    {
        if (CookbookRules.FindNameProblem(CookbookRules.CleanName(name)) is { } problem)
            return new CookbookNameInvalid(problem);
        return
            CookbookRules.CleanDescription(description)
                is { Length: > CookbookRules.DescriptionMaxLength }
            ? new CookbookDescriptionTooLong(CookbookRules.DescriptionMaxLength)
            : null;
    }
}
