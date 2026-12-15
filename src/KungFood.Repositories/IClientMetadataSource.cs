using KungFood.Domain.OAuth;

namespace KungFood.Repositories;

/// <summary>
/// Gets the Client ID Metadata Document a client_id names, from a host the server allows and under every guard a fetch of ours has.
/// A good document is kept as its headers allow; an error never is. It never throws for a document it cannot get.
/// </summary>
public interface IClientMetadataSource
{
    Task<ClientMetadataOutcome> GetAsync(
        string clientId,
        CancellationToken cancellationToken = default
    );
}
