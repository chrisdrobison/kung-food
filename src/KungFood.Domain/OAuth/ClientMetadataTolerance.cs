namespace KungFood.Domain.OAuth;

/// <summary>Which failures to get a client's document leave the client it was stored as in place, on the token and revocation requests.</summary>
public static class ClientMetadataTolerance
{
    /// <summary>
    /// True when the host could not be reached, timed out or answered with a status other than 200: a moment's trouble that says
    /// nothing about the client. False when the client id is not allowed or a document was fetched and refused.
    /// </summary>
    public static bool StoredClientMayStandIn(ClientMetadataFailure? failure) =>
        failure
            is ClientMetadataFailure.Unreachable
                or ClientMetadataFailure.TimedOut
                or ClientMetadataFailure.BadStatus;
}
