namespace KungFood.Web.PublicPages;

/// <summary>The files of the public pages that are embedded in the assembly.</summary>
internal static class PublicResources
{
    public static byte[] ReadBytes(string name)
    {
        using var stream = typeof(PublicResources).Assembly.GetManifestResourceStream(
            $"KungFood.Web.PublicPages.{name}"
        ) ?? throw new InvalidOperationException($"{name} is not embedded.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
}
