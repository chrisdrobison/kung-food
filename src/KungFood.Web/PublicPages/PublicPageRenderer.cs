using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

#pragma warning disable CS1591 // public only so a controller can take it; not part of the API document

namespace KungFood.Web.PublicPages;

/// <summary>Renders a component to static HTML. The framework encodes every value; nothing runs in the browser.</summary>
public sealed class PublicPageRenderer(IServiceProvider services, ILoggerFactory loggers)
{
    public async Task<string> RenderAsync<TComponent>(Dictionary<string, object?> parameters)
        where TComponent : IComponent
    {
        await using var renderer = new HtmlRenderer(services, loggers);
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (
                await renderer.RenderComponentAsync<TComponent>(
                    ParameterView.FromDictionary(parameters)
                )
            ).ToHtmlString()
        );
        return "<!DOCTYPE html>" + html;
    }
}
