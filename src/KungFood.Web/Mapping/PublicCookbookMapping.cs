using KungFood.Contracts;
using KungFood.Domain.PublicCookbooks;

namespace KungFood.Web.Mapping;

internal static class PublicCookbookMapping
{
    public static PublicCookbookLinkStatus ToStatus(this PublicCookbookLink? link) =>
        new(
            link is null ? null : PublicCookbookRules.BuildCookbookPath(link.Token),
            link?.CreatedAt
        );
}
