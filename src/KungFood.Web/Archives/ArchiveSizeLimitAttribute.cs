using KungFood.Domain.Archives;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KungFood.Web.Archives;

/// <summary>
/// Refuses an upload bigger than an archive may be before the body is read or buffered, and has the server stop reading a body that
/// outgrows the limit anyway. The limit leaves room for the multipart framing around the file.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ArchiveSizeLimitAttribute : Attribute, IResourceFilter
{
    internal const long Framing = 64 * 1024;

    internal const long BodyLimit = ArchiveRules.UploadMaxBytes + Framing;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength > BodyLimit)
        {
            context.Result = new ObjectResult(
                Problems.ArchiveTooLarge.CreateProblemDetails(
                    ArchiveSentences.DescribeProblem(ArchiveProblem.TooLarge)
                )
            )
            {
                StatusCode = Problems.ArchiveTooLarge.Status,
            };
            return;
        }

        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = BodyLimit;
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
