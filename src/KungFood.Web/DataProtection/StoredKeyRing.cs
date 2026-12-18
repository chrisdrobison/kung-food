using System.Xml.Linq;
using KungFood.Application.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Wolverine;

namespace KungFood.Web.DataProtection;

/// <summary>
/// The key ring of data protection, kept through the bus in the database. Data protection asks for it synchronously, so each call waits
/// for the bus in a scope of its own, as the signing key does.
/// </summary>
internal sealed class StoredKeyRing(IServiceScopeFactory scopes) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = scopes.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var kept = bus.InvokeAsync<KeptDataProtectionKeys>(new ListDataProtectionKeys())
            .GetAwaiter()
            .GetResult();
        return [.. kept.Elements.Select(element => XElement.Parse(element))];
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = scopes.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        bus.InvokeAsync(
                new KeepDataProtectionKey(
                    friendlyName,
                    element.ToString(SaveOptions.DisableFormatting)
                )
            )
            .GetAwaiter()
            .GetResult();
    }
}
