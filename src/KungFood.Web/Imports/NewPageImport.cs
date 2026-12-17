using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Imports;

/// <summary>The form of a page sent from the member's browser.</summary>
public sealed class NewPageImport
{
    /// <summary>The address of the page the browser had open.</summary>
    [FromForm(Name = "url")]
    public string? Url { get; init; }

    /// <summary>The page's HTML.</summary>
    [FromForm(Name = "page")]
    public IFormFile? Page { get; init; }
}
