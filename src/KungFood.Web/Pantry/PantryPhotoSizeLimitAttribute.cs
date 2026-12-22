using KungFood.Domain.Pantry;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace KungFood.Web.Pantry;

/// <summary>Refuses an upload bigger than three photos may be before the body is read or buffered, and has the server stop reading one that outgrows the limit anyway.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class PantryPhotoSizeLimitAttribute : Attribute, IResourceFilter
{
    internal const long Framing = 64 * 1024;

    internal const long BodyLimit =
        PantryPhotoReading.MaxPhotos * PantryPhotoReading.MaxPhotoBytes + Framing;

    internal const string TooLargeDetail =
        "A photo may be at most 20 MB, and at most 3 photos can be sent at once. Choose smaller photos.";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.Request.ContentLength > BodyLimit)
        {
            context.Result = new ObjectResult(
                Problems.PantryPhotoTooLarge.CreateProblemDetails(TooLargeDetail)
            )
            {
                StatusCode = Problems.PantryPhotoTooLarge.Status,
            };
            return;
        }

        var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = BodyLimit;
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
