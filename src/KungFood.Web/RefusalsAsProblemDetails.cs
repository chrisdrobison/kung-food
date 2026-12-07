using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KungFood.Web;

/// <summary>Gives every problem details body its path and the RFC 9457 content type, replacing the global <c>application/json</c>.</summary>
internal sealed class RefusalsAsProblemDetails : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult { Value: ProblemDetails refusal } result)
            return;

        refusal.Status ??= result.StatusCode ?? context.HttpContext.Response.StatusCode;
        refusal.Instance ??= context.HttpContext.Request.Path;
        result.StatusCode ??= refusal.Status;

        result.ContentTypes.Clear();
        result.ContentTypes.Add(Problems.ContentType);
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
