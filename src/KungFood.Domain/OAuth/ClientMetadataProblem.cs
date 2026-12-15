namespace KungFood.Domain.OAuth;

/// <summary>Why a client's metadata document is not accepted.</summary>
public enum ClientMetadataProblem
{
    NotAJsonObject,
    ClientIdDiffers,
    ClientNameMissing,
    RedirectUrisMissing,
    RedirectUriNotAllowed,
    TooManyRedirectUris,
    AuthenticationMethodNotSupported,
    SecretPresent,
}
