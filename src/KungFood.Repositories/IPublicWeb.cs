namespace KungFood.Repositories;

/// <summary>Reaches public web addresses only, for an address a household chose.</summary>
public interface IPublicWeb
{
    /// <summary>Whether every address the host resolves to is public. False when it does not resolve.</summary>
    Task<bool> LeadsToPublicAsync(Uri address, CancellationToken cancellationToken = default);

    /// <summary>A handler that connects to public addresses only, follows no redirect, and stops an answer over a size limit.</summary>
    HttpMessageHandler CreateHandler();

    /// <summary>Whether a call through the handler failed because the address is not public.</summary>
    bool IsRefusal(Exception exception);
}
