using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace KungFood.Web.Tests;

/// <summary>Data protection's key ring for a test site that has no database: kept in memory, gone with the site.</summary>
internal sealed class InMemoryXmlRepository : IXmlRepository
{
    private readonly List<XElement> _elements = [];

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        lock (_elements)
            return [.. _elements];
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        lock (_elements)
            _elements.Add(element);
    }
}
