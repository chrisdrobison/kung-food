using KungFood.Application.OAuth;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class OAuthMapping
{
    public static OAuthConsentDetails ToDetails(this OAuthConsent consent) =>
        new(
            consent.ClientHost,
            consent.ClientName,
            consent.RedirectHost,
            consent.OnlyLoopbackRedirects,
            consent.Requested.ToNames(),
            [.. consent.Households.Select(h => new OAuthHouseholdOption(h.Id, h.Name))]
        );
}
