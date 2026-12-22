using KungFood.Application.OAuth;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class OAuthMapping
{
    public static OAuthConsentDetail ToDetails(this OAuthConsent consent) =>
        new(
            consent.ClientHost,
            consent.ClientName,
            consent.RedirectHost,
            consent.OnlyLoopbackRedirects,
            consent.Requested.ToNames(),
            [.. consent.Households.Select(h => new OAuthHouseholdOption(h.Id, h.Name))]
        );

    public static OAuthConnectionDetail ToDetail(this OAuthConnectionWithHousehold listing) =>
        new(
            listing.Connection.Id,
            new Uri(listing.Connection.ClientId).Host,
            listing.Connection.ClientName,
            listing.Connection.HouseholdId,
            listing.Connection.Permissions.ToNames(),
            listing.Connection.CreatedAt,
            listing.HouseholdName
        );
}
