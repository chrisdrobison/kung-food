using KungFood.Domain.RecipePhotos;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KungFood.Web.RecipePhotos;

/// <summary>
/// Refuses an upload bigger than a recipe's photo may be before the body is read or buffered, and has the server stop reading a body that
/// outgrows the limit anyway. The limit leaves room for the multipart framing around the file.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RecipePhotoSizeLimitAttribute : Attribute, IResourceFilter
{
    internal const long Framing = 64 * 1024;

    internal const long BodyLimit = RecipePhotoRules.MaxBytes + Framing;

    internal const string TooLargeDetail =
        "The photo is larger than 15 MB. Choose a smaller photo, or one with fewer pixels.";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength > BodyLimit)
        {
            context.Result = new ObjectResult(
                Problems.RecipePhotoTooLarge.CreateProblemDetails(TooLargeDetail)
            )
            {
                StatusCode = Problems.RecipePhotoTooLarge.Status,
            };
            return;
        }

        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = BodyLimit;
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
