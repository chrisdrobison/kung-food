using FluentResults;
using KungFood.Application.PublicCookbooks;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.PublicCookbooks;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.PublicCookbooks;

internal static class PublicScenes
{
    public static async Task<(Cookbook Cookbook, PublicCookbookLink Link)> PublishCookbookAsync(
        this UseCaseSystem app,
        Caller owner,
        string name,
        params string[] recipeTitles
    )
    {
        var cookbook = await app.MakeCookbook(owner, name);
        foreach (var title in recipeTitles)
            await app.Add(owner, cookbook, await app.MakeRecipe(owner, title));
        var link = await app.Send<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(owner, cookbook.Id)
        );
        return (cookbook, link.Value);
    }
}
