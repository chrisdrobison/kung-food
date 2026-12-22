using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web;

/// <summary>One refusal's stable name, its summary, its status and when it is raised.</summary>
/// <param name="RaisedWhen">What makes the API refuse, for <c>doc/problems.md</c>; never sent to a client.</param>
internal sealed record Problem(string Type, string Title, int Status, string RaisedWhen)
{
    /// <summary>The part of <see cref="Type"/> after the last colon.</summary>
    internal string Slug => Type[(Type.LastIndexOf(':') + 1)..];

    internal ProblemDetails CreateProblemDetails(string detail) =>
        new()
        {
            Type = Type,
            Title = Title,
            Status = Status,
            Detail = detail,
        };

    /// <summary>Writes the problem to the response, for refusals made outside a controller.</summary>
    internal Task WriteAsync(HttpContext context, string detail)
    {
        var problem = CreateProblemDetails(detail);
        problem.Instance = context.Request.Path;
        context.Response.StatusCode = Status;
        return context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: Problems.ContentType
        );
    }
}
