using KungFood.Domain.Imports;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KungFood.Web.Imports;

/// <summary>Refuses a page sent from the browser that is bigger than a page may be before the body is read or buffered, and has the server stop reading a body that outgrows the limit anyway.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ImportPageSizeLimitAttribute : Attribute, IResourceFilter
{
    internal const long BodyLimit = ImportRules.PageMaxBytes + ImportFileSizeLimitAttribute.Framing;

    internal const string TooLargeDetail =
        "The page is larger than 5 MB, so it cannot be imported. Paste the recipe's text instead.";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength > BodyLimit)
        {
            context.Result = new ObjectResult(
                Problems.ImportPageTooLarge.CreateProblemDetails(TooLargeDetail)
            )
            {
                StatusCode = Problems.ImportPageTooLarge.Status,
            };
            return;
        }

        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = BodyLimit;
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
