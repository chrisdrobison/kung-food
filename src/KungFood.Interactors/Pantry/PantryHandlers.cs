using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Foods;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Live;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Imports;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Pantry;

[WolverineHandler]
public static class PantryHandlers
{
    public static async Task<Result<PantryView>> Handle(
        GetPantry query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            PantryRules.BuildView(
                await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken)
            )
        );

    public static async Task<Result<PantryRecipeFits>> Handle(
        ListRecipePantryFits query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var stocked = await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken);
        var onHand = PantryRules.FindOnHandFoods(stocked);
        if (onHand.Count == 0)
            return Result.Ok(PantryRecipeFits.NotStocked);
        return Result.Ok(
            PantryRecipeFits.AssessRecipes(
                await recipes.ListIngredientLinesAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken),
                onHand,
                PantryRules.FindOutOfStockFoods(stocked),
                Substitutes.Curated.Without(
                    await ListExcludedFoodsAsync(
                        query.Caller.HouseholdId,
                        eaters,
                        cancellationToken
                    )
                ),
                PantryRules.FindDueSoonFoods(stocked, query.Today),
                PantryRules.FindOnHandOwnKeys(stocked)
            )
        );
    }

    public static async Task<Result<RecipePantryFit>> Handle(
        GetRecipePantryFit query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<RecipePantryFit>(new NoSuchRecipe());
        var stocked = await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken);
        var onHand = PantryRules.FindOnHandFoods(stocked);
        if (onHand.Count == 0)
            return Result.Ok(RecipePantryFit.NotStocked);
        var excluded = await ListExcludedFoodsAsync(
            query.Caller.HouseholdId,
            eaters,
            cancellationToken
        );
        var substitutes = Substitutes.Curated.Without(excluded);
        var similar = SimilarFoods.Curated.Without(excluded);
        return Result.Ok(
            RecipePantryFit.AssessRecipe(
                recipe
                    .IngredientGroups.SelectMany(g => g.Lines)
                    .Select(l => new RecipeLineText(recipe.Id, l.Id, l.Text, l.Food)),
                await foods.GetAsync(cancellationToken),
                onHand,
                PantryRules.FindOutOfStockFoods(stocked),
                substitutes,
                similar,
                PantryRules.FindDueSoonFoods(stocked, query.Today),
                PantryRules.FindOnHandOwnKeys(stocked),
                PantryRules.FindLowFoods(stocked)
            )
        );
    }

    public static async Task<Result<IReadOnlyList<PantryStockRecipe>>> Handle(
        ListRecipesUsingPantryStock query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var household = query.Caller.HouseholdId;
        var stocked = await pantry.GetAsync(household, cancellationToken);
        if (PantryRules.FindStock(stocked, query.StockId) is not { } stock)
            return Result.Fail<IReadOnlyList<PantryStockRecipe>>(new NoSuchPantryStock());
        return Result.Ok(
            PantryStockRecipes.ChooseRecipes(
                stock,
                stocked,
                await recipes.ListIngredientLinesAsync(household, cancellationToken),
                await recipes.ListAsync(household, cancellationToken: cancellationToken),
                await foods.GetAsync(cancellationToken),
                Substitutes.Curated.Without(
                    await ListExcludedFoodsAsync(household, eaters, cancellationToken)
                )
            )
        );
    }

    public static async Task<Result<PantryUseProposal>> Handle(
        GetRecipePantryUse query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<PantryUseProposal>(new NoSuchRecipe());
        if (CookLogRules.ParseScale(query.ScaleNumerator, query.ScaleDenominator) is not { } scale)
            return Result.Fail<PantryUseProposal>(
                new CookLogScaleInvalid(CookLogRules.ScalePartMax)
            );

        return Result.Ok(
            PantryUseProposal.Propose(
                recipe.IngredientGroups.SelectMany(g => g.Lines),
                scale,
                await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken),
                await foods.GetAsync(cancellationToken)
            )
        );
    }

    private static async Task<IReadOnlySet<string>> ListExcludedFoodsAsync(
        Guid householdId,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        (await eaters.ListAsync(householdId, cancellationToken))
            .SelectMany(e => e.FoodExclusions)
            .Select(x => x.FoodId)
            .ToHashSet();

    public static Task<Result<PantryPhotoProposal>> Handle(
        ProposePantryFoodsFromPhotos query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    ) =>
        ProposeFromPicturesAsync(
            query.Caller,
            query.Photos,
            ModelCapability.ReadPantryPhoto,
            PantryPhotoPrompt.Instructions,
            PantryPhotoPrompt.Input,
            pantry,
            foods,
            images,
            models,
            cancellationToken
        );

    public static Task<Result<PantryPhotoProposal>> Handle(
        ProposePantryFoodsFromReceipt query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    ) =>
        ProposeFromPicturesAsync(
            query.Caller,
            query.Photos,
            ModelCapability.ReadReceipt,
            PantryReceiptPrompt.Instructions,
            PantryReceiptPrompt.Input,
            pantry,
            foods,
            images,
            models,
            cancellationToken
        );

    private static async Task<Result<PantryPhotoProposal>> ProposeFromPicturesAsync(
        Caller caller,
        IReadOnlyList<byte[]> photos,
        ModelCapability capability,
        string instructions,
        string input,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (photos.Count is 0 or > PantryPhotoReading.MaxPhotos)
            return Result.Fail<PantryPhotoProposal>(new PantryPhotosInvalid());
        if (photos.Any(p => p.LongLength > PantryPhotoReading.MaxPhotoBytes))
            return Result.Fail<PantryPhotoProposal>(new PantryPhotoTooLarge());
        if (
            photos.Any(p =>
                p.Length == 0 || ImportFileTypes.Detect(p) is not { } kind || !kind.IsPicture()
            )
        )
            return Result.Fail<PantryPhotoProposal>(new PantryPhotosInvalid());

        List<ModelAttachment> attachments = [];
        foreach (var photo in photos)
        {
            if (
                await ImportScanReading.RenderUprightJpegAsync(photo, images, cancellationToken)
                is not { } jpeg
            )
                return Result.Fail<PantryPhotoProposal>(new PantryPhotosInvalid());
            attachments.Add(new ModelAttachment(jpeg, ImportFileTypes.JpegContentType));
        }

        var asked = await models.AskAsync<PantryPhotoAnswer>(
            caller,
            capability,
            instructions,
            input,
            attachments,
            cancellationToken
        );
        if (asked.IsFailed)
            return asked.ToResult<PantryPhotoProposal>();

        return Result.Ok(
            PantryPhotoReading.Read(
                asked.Value.Value,
                await foods.GetAsync(cancellationToken),
                await pantry.GetAsync(caller.HouseholdId, cancellationToken)
            )
        );
    }

    public static async Task<Result<PantryBarcodeLookup>> Handle(
        LookUpPantryBarcode query,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        IProductLookup products,
        CancellationToken cancellationToken
    )
    {
        if (!Barcode.TryParse(query.Barcode, out var barcode))
            return Result.Fail<PantryBarcodeLookup>(new PantryBarcodeInvalid());

        var householdId = query.Caller.HouseholdId;
        var catalogue = await foods.GetAsync(cancellationToken);
        var current = await pantry.GetAsync(householdId, cancellationToken);

        PantryPhotoFood? ToPhotoFood(Food food) =>
            new(food.Id, food.Name, PantryPhotoReading.FindStockingLocation(current, food.Id));

        if (
            await pantry.FindFoodByBarcodeAsync(householdId, barcode, cancellationToken) is { } id
            && catalogue.Find(id) is { } remembered
        )
            return Result.Ok(
                new PantryBarcodeLookup(
                    barcode.Digits,
                    PantryBarcodeSource.Household,
                    ToPhotoFood(remembered),
                    null
                )
            );

        var outcome = await products.FindAsync(barcode, cancellationToken);
        if (outcome.Kind == ProductLookupKind.Unavailable)
            return Result.Fail<PantryBarcodeLookup>(new BarcodeLookupUnavailable());
        if (!outcome.IsFound)
            return Result.Ok(
                new PantryBarcodeLookup(barcode.Digits, PantryBarcodeSource.None, null, null)
            );

        var match = BarcodeProductMatcher.MatchProduct(outcome.Product, catalogue);
        return Result.Ok(
            new PantryBarcodeLookup(
                barcode.Digits,
                PantryBarcodeSource.OpenFoodFacts,
                match.Food is null ? null : ToPhotoFood(match.Food),
                match.ProductName
            )
        );
    }

    public static async Task<Result<IReadOnlyList<SubstituteSuggestion>>> Handle(
        SuggestRecipeSubstitutes query,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IEaterRepository eaters,
        IFoodCatalogue foods,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (
            await recipes.FindAsync(query.Caller.HouseholdId, query.RecipeId, cancellationToken)
            is not { } recipe
        )
            return Result.Fail<IReadOnlyList<SubstituteSuggestion>>(new NoSuchRecipe());

        var stocked = await pantry.GetAsync(query.Caller.HouseholdId, cancellationToken);
        var excluded = await ListExcludedFoodsAsync(
            query.Caller.HouseholdId,
            eaters,
            cancellationToken
        );
        var catalogue = await foods.GetAsync(cancellationToken);
        var onHand = PantryRules.FindOnHandFoods(stocked);
        var lines = recipe
            .IngredientGroups.SelectMany(g => g.Lines)
            .Select(l => new RecipeLineText(recipe.Id, l.Id, l.Text, l.Food))
            .ToList();
        var fit = RecipePantryFit.AssessRecipe(
            lines,
            catalogue,
            onHand,
            PantryRules.FindOutOfStockFoods(stocked),
            Substitutes.Curated.Without(excluded),
            SimilarFoods.None,
            new Dictionary<string, DateOnly>(),
            PantryRules.FindOnHandOwnKeys(stocked)
        );
        var toBuy = SubstituteSuggestions.SelectLinesToBuy(lines, fit, catalogue);
        var usable = onHand.Where(id => !excluded.Contains(id)).ToHashSet();
        List<string> names =
        [
            .. usable
                .Select(catalogue.Find)
                .OfType<Food>()
                .Select(f => f.Name)
                .Order(StringComparer.Ordinal),
        ];
        if (toBuy.Count == 0 || names.Count == 0)
            return Result.Ok<IReadOnlyList<SubstituteSuggestion>>([]);

        var asked = await models.AskAsync<SubstituteSuggestionAnswer>(
            query.Caller,
            ModelCapability.SuggestSubstitutes,
            SubstitutePrompt.Instructions,
            SubstitutePrompt.BuildInput(recipe, toBuy, names),
            cancellationToken
        );
        return asked.IsFailed
            ? asked.ToResult<IReadOnlyList<SubstituteSuggestion>>()
            : Result.Ok(SubstituteSuggestions.Read(asked.Value.Value, toBuy, usable, catalogue));
    }

    public static Task<Result<PantryView>> Handle(
        AddPantryLocation command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.AddLocation(current, Guid.CreateVersion7(), command.Name),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        RenamePantryLocation command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RenameLocation(current, command.LocationId, command.Name),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        ReorderPantryLocations command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.Reorder(current, command.LocationIds),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        RemovePantryLocation command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RemoveLocation(current, command.LocationId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        StockPantryFood command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            !PantryRules.TryParseAmount(
                command.AmountNumerator,
                command.AmountDenominator,
                command.AmountUnit,
                out var amount
            )
        )
            return Result.Fail<PantryView>(new PantryAmountInvalid());
        var (item, problem) = PantryRules.ResolveItem(
            command.FoodId,
            command.Name,
            await foods.GetAsync(cancellationToken)
        );
        if (item is null)
            return Result.Fail<PantryView>(ToError(problem!.Value));

        return await ChangeAsync(
            command.Caller,
            current =>
                PantryRules.AddStock(
                    current,
                    command.LocationId,
                    Guid.CreateVersion7(),
                    item.FoodId,
                    command.State,
                    amount,
                    item.OwnName
                ),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static async Task<Result<PantryView>> Handle(
        MarkPantryFoodsOnHand command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var catalogue = await foods.GetAsync(cancellationToken);
        var (placements, problem) = PantryRules.ResolvePlacements(command.Entries, catalogue);
        if (placements is null)
            return Result.Fail<PantryView>(ToError(problem!.Value));

        List<RememberedBarcode> remember = [];
        foreach (var entry in placements.Where(e => e.Barcode is not null))
        {
            if (!Barcode.TryParse(entry.Barcode, out var barcode))
                return Result.Fail<PantryView>(new PantryBarcodeInvalid());
            if (entry.FoodId is null)
                continue;
            remember.RemoveAll(r => r.Barcode == barcode);
            remember.Add(new RememberedBarcode(barcode, entry.FoodId));
        }

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.StockFoods(current, placements, Guid.CreateVersion7),
            pantry,
            notices,
            foods,
            cancellationToken,
            remember
        );
    }

    public static async Task<Result<PantryView>> Handle(
        SetPantryStocks command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        List<PantryStockEntry> entries = [];
        foreach (var setting in command.Entries)
        {
            if (
                !PantryRules.TryParseAmount(
                    setting.AmountNumerator,
                    setting.AmountDenominator,
                    setting.AmountUnit,
                    out var amount
                )
            )
                return Result.Fail<PantryView>(new PantryAmountInvalid());
            entries.Add(
                new PantryStockEntry(setting.StockId, setting.State, amount, setting.UseBy)
            );
        }

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.SetStocks(current, entries),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        SetPantryStockState command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.SetState(current, command.StockId, command.State),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        SetPantryStockAmount command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (
            !PantryRules.TryParseAmount(
                command.AmountNumerator,
                command.AmountDenominator,
                command.AmountUnit,
                out var amount
            )
        )
            return Result.Fail<PantryView>(new PantryAmountInvalid());

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.SetAmount(current, command.StockId, amount),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        SetPantryStockUseBy command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.SetUseBy(current, command.StockId, command.UseBy),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static Task<Result<PantryView>> Handle(
        MovePantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.MoveStock(current, command.StockId, command.LocationId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    public static async Task<Result<PantryView>> Handle(
        LinkPantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if ((await foods.GetAsync(cancellationToken)).Find(command.FoodId ?? "") is not { } food)
            return Result.Fail<PantryView>(new PantryFoodUnknown());

        return await ChangeAsync(
            command.Caller,
            current => PantryRules.LinkStock(current, command.StockId, food.Id),
            pantry,
            notices,
            foods,
            cancellationToken
        );
    }

    public static Task<Result<PantryView>> Handle(
        RemovePantryStock command,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.Caller,
            current => PantryRules.RemoveStock(current, command.StockId),
            pantry,
            notices,
            foods,
            cancellationToken
        );

    /// <summary>Applies a change to the pantry and returns its view; a no-op keeps the version.</summary>
    private static async Task<Result<PantryView>> ChangeAsync(
        Caller caller,
        Func<HouseholdPantry, PantryChange> change,
        IPantryRepository pantry,
        ILiveNotices notices,
        IFoodCatalogue foods,
        CancellationToken cancellationToken,
        IReadOnlyList<RememberedBarcode>? remember = null
    )
    {
        PantryProblem? refused = null;
        var kept = await pantry.UpdateAsync(
            caller.HouseholdId,
            current =>
            {
                var made = change(current);
                refused = made.Problem;
                return made;
            },
            remember ?? [],
            cancellationToken
        );
        if (refused is { } problem)
            return Result.Fail<PantryView>(ToError(problem));

        var catalogue = await foods.GetAsync(cancellationToken);
        if (kept is null)
            return Result.Ok(
                PantryRules.BuildView(
                    await pantry.GetAsync(caller.HouseholdId, cancellationToken),
                    catalogue
                )
            );

        await notices.NotifyChangedAsync(
            caller.HouseholdId,
            LiveEntity.Pantry,
            kept.Version,
            cancellationToken
        );
        return Result.Ok(PantryRules.BuildView(kept, catalogue));
    }

    private static Error ToError(PantryProblem problem) =>
        problem switch
        {
            PantryProblem.NameMissing or PantryProblem.NameTooLong => new PantryNameInvalid(
                problem
            ),
            PantryProblem.NameTaken => new PantryNameTaken(),
            PantryProblem.NoSuchLocation => new NoSuchPantryLocation(),
            PantryProblem.NoSuchStock => new NoSuchPantryStock(),
            PantryProblem.FoodAlreadyStocked => new PantryFoodAlreadyStocked(),
            PantryProblem.OrderInvalid => new PantryOrderInvalid(),
            PantryProblem.EntriesInvalid => new PantryEntriesInvalid(),
            PantryProblem.UseByInvalid => new PantryUseByInvalid(),
            PantryProblem.ItemNameInvalid => new PantryItemNameInvalid(),
            PantryProblem.FoodUnknown => new PantryFoodUnknown(),
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };
}
