namespace KungFood.Application.OAuth;

/// <summary>Gets the metadata document of the client a client_id names, for the authorization server to know it by.</summary>
public sealed record LookUpOAuthClient(string ClientId);
