namespace KungFood.Domain.OAuth;

/// <summary>Why a client's document could not be had.</summary>
public enum ClientMetadataFailure
{
    ClientIdNotAllowed,
    Unreachable,
    BadStatus,
    TooLarge,
    TimedOut,
    DocumentRefused,
}
