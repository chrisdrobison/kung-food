using KungFood.Application.DataProtection;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.DataProtection;

[WolverineHandler]
public static class DataProtectionHandlers
{
    public static async Task<KeptDataProtectionKeys> Handle(
        ListDataProtectionKeys query,
        IDataProtectionKeyStore keys,
        CancellationToken cancellationToken
    ) => new(await keys.ListAsync(cancellationToken));

    public static Task Handle(
        KeepDataProtectionKey command,
        IDataProtectionKeyStore keys,
        CancellationToken cancellationToken
    ) => keys.KeepAsync(command.Name, command.Element, cancellationToken);
}
