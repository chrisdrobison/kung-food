using FluentResults;
using KungFood.Application.CookbookSharing;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.CookbookSharing;

internal static class SharingScenes
{
    public static async Task<string> LinkAsync(
        this UseCaseSystem app,
        Caller owner,
        Cookbook cookbook,
        CookbookShareRole role = CookbookShareRole.Viewer
    ) =>
        (
            await app.Send<Result<IssuedCookbookShare>>(
                new CreateCookbookShare(owner, cookbook.Id, role)
            )
        )
            .Value
            .Token;

    public static Task<Result<SharedCookbookListing>> AcceptAsync(
        this UseCaseSystem app,
        Caller reader,
        string token
    ) => app.Send<Result<SharedCookbookListing>>(new AcceptCookbookShare(reader, token));

    public static async Task<Cookbook> ShareCookbookAsync(
        this UseCaseSystem app,
        Caller owner,
        Caller reader,
        string name,
        params string[] recipeTitles
    )
    {
        var cookbook = await app.MakeCookbook(owner, name);
        foreach (var title in recipeTitles)
            await app.Add(owner, cookbook, await app.MakeRecipe(owner, title));
        await app.AcceptAsync(reader, await app.LinkAsync(owner, cookbook));
        return cookbook;
    }

    public static async Task<SharedCookbookContents> ReadAsync(
        this UseCaseSystem app,
        Caller reader,
        Cookbook cookbook
    ) =>
        (
            await app.Send<Result<SharedCookbookContents>>(
                new GetSharedCookbook(reader, cookbook.Id)
            )
        ).Value;

    public static Task<IReadOnlyList<CookbookShareListing>> ListSharesAsync(
        this UseCaseSystem app,
        Caller owner,
        Cookbook cookbook
    ) =>
        app.Send<Result<IReadOnlyList<CookbookShareListing>>>(
                new ListCookbookShares(owner, cookbook.Id)
            )
            .ContinueWith(t => t.Result.Value);
}
