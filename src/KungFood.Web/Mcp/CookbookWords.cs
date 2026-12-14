using FluentResults;
using KungFood.Application.Cookbooks;

namespace KungFood.Web.Mcp;

internal static class CookbookWords
{
    public static string Refusal(IError error) =>
        error is NoSuchCookbook
            ? "There is no cookbook with that id in this household. Use list_cookbooks to find one."
            : error.Message;
}
