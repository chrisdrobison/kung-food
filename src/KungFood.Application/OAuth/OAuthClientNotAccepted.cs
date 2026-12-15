using FluentResults;
using KungFood.Domain.OAuth;

namespace KungFood.Application.OAuth;

/// <summary>The client_id names no document the server accepts, or the redirect address is not one the document lists. <see cref="Failure"/> says why the document could not be had, when that is why.</summary>
public sealed class OAuthClientNotAccepted(string reason, ClientMetadataFailure? failure = null)
    : Error($"the client is not accepted: {reason}")
{
    public ClientMetadataFailure? Failure { get; } = failure;
}
