using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>One refusal's stable name, its summary and its status.</summary>
internal sealed record Problem(string Type, string Title, int Status)
{
    internal ProblemDetails Refusing(string detail) =>
        new()
        {
            Type = Type,
            Title = Title,
            Status = Status,
            Detail = detail,
        };
}
