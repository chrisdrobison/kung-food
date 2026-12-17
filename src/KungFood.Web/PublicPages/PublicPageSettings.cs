#pragma warning disable CS1591 // public only so a controller can take it; not part of the API document

namespace KungFood.Web.PublicPages;

/// <summary>What the public pages need from configuration: the site's own address.</summary>
public sealed record PublicPageSettings(string Origin);
