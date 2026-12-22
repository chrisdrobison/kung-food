using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Cookbooks;

/// <summary>Cookbook steps the tests share, through the bus.</summary>
internal static class CookbookScenes
{
    public static async Task<Recipe> MakeRecipe(
        this UseCaseSystem app,
        Caller who,
        string title,
        params string[] tags
    ) =>
        (
            await app.Send<Result<Recipe>>(
                new CreateRecipe(who, title, [], [], Facts: new RecipeFactsInput(Tags: tags))
            )
        ).Value;

    public static async Task<Cookbook> MakeCookbook(
        this UseCaseSystem app,
        Caller who,
        string name,
        string? description = null
    ) => (await app.Send<Result<Cookbook>>(new CreateCookbook(who, name, description))).Value;

    public static Task<Result> Add(
        this UseCaseSystem app,
        Caller who,
        Cookbook cookbook,
        Recipe recipe
    ) => app.Send<Result>(new AddRecipeToCookbook(who, cookbook.Id, recipe.Id));

    public static async Task<CookbookContents> OpenCookbookAsync(
        this UseCaseSystem app,
        Caller who,
        Cookbook cookbook
    ) => (await app.Send<Result<CookbookContents>>(new GetCookbook(who, cookbook.Id))).Value;

    public static Task<IReadOnlyList<CookbookListing>> ListCookbooksAsync(
        this UseCaseSystem app,
        Caller who
    ) => app.Send<IReadOnlyList<CookbookListing>>(new ListCookbooks(who));

    public static string JoinTitles(this CookbookContents contents) =>
        string.Join(", ", contents.Recipes.Select(r => r.Title));

    public static async Task<CookbookSection> MakeSection(
        this UseCaseSystem app,
        Caller who,
        Cookbook cookbook,
        string name
    ) =>
        (
            await app.Send<Result<CookbookSection>>(new AddCookbookSection(who, cookbook.Id, name))
        ).Value;

    /// <summary>Reads the cookbook as stored now.</summary>
    public static async Task<Cookbook> GetStoredCookbookAsync(
        this UseCaseSystem app,
        Caller who,
        Cookbook cookbook
    ) => (await app.OpenCookbookAsync(who, cookbook)).Cookbook;

    public static async Task<Cookbook> GetStoredCookbookByIdAsync(
        this UseCaseSystem app,
        Caller who,
        Guid cookbookId
    ) =>
        (await app.Send<Result<CookbookContents>>(new GetCookbook(who, cookbookId))).Value.Cookbook;

    public static Task<Result> SetCookbookOrderAsync(
        this UseCaseSystem app,
        Caller who,
        Cookbook cookbook,
        IReadOnlyList<Guid> unsectioned,
        params (CookbookSection Section, Guid[] Recipes)[] sections
    ) =>
        app.Send<Result>(
            new SetCookbookOrder(
                who,
                cookbook.Id,
                unsectioned,
                [.. sections.Select(s => new CookbookSectionOrder(s.Section.Id, s.Recipes))]
            )
        );

    public static string JoinSectionNames(this IEnumerable<CookbookSection> sections) =>
        string.Join(", ", sections.Select(s => s.Name));

    /// <summary>Describes every place in order and the change time, for comparing as text.</summary>
    public static string DescribeLayout(this Cookbook cookbook) =>
        string.Join(
            " | ",
            [
                string.Join(",", cookbook.UnsectionedRecipeIds),
                .. cookbook.Sections.Select(s =>
                    $"{s.Id} {s.Name}: {string.Join(",", s.RecipeIds)}"
                ),
                cookbook.UpdatedAt.ToString("O"),
            ]
        );
}
