using KungFood.Domain.Imports;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KungFood.Web.Imports;

/// <summary>
/// Refuses an upload bigger than an import file may be before the body is read or buffered, and has the server stop reading a body that
/// outgrows the limit anyway. The limit leaves room for the multipart framing around the file.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ImportFileSizeLimitAttribute : Attribute, IResourceFilter
{
    internal const long Framing = 64 * 1024;

    internal const long BodyLimit = ImportRules.FileMaxBytes + Framing;

    internal const string TooLargeDetail =
        "The file is larger than 10 MB. Choose a smaller file, or one with fewer pages.";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength > BodyLimit)
        {
            context.Result = new ObjectResult(Problems.ImportFileTooLarge.Refusing(TooLargeDetail))
            {
                StatusCode = Problems.ImportFileTooLarge.Status,
            };
            return;
        }

        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = BodyLimit;
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
