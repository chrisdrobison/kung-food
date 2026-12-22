using FluentResults;
using KungFood.Application.Cookbooks;

namespace KungFood.Web.Mcp;

internal static class CookbookRefusals
{
    public static string DescribeRefusal(IError error) =>
        error is NoSuchCookbook
            ? "There is no cookbook with that id in this household. Use list_cookbooks to find one."
            : error.Message;
}
