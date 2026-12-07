using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;

namespace KungFood.Integration.Tests.Google;

// Plays a browser through a sign-in or link by hand: each redirect is followed here, and the person "signs in at the
// provider" by approving the authorize URL. It stops at the redirect that leaves the sign-in endpoints.
internal static class GoogleFlow
{
    private const string Endpoints = "/api/auth/google/";

    public static async Task<HttpResponseMessage> Run(
        Browser browser,
        StandInGoogle google,
        string startPath,
        GooglePerson person,
        Func<Uri, Uri>? changeCallback = null
    )
    {
        var response = await browser.Get(startPath);
        for (var hops = 0; hops < 8 && IsRedirect(response); hops++)
        {
            var next = response.Headers.Location!;
            var target = next.IsAbsoluteUri ? next : new Uri(new Uri(browser.Origin), next);
            if (target.AbsoluteUri.StartsWith(google.Authority, StringComparison.Ordinal))
                target = StandInGoogle.Approve(target, person);
            else if (
                target.AbsolutePath == "/api/auth/google/callback"
                && changeCallback is not null
            )
                target = changeCallback(target);
            else if (!target.AbsolutePath.StartsWith(Endpoints, StringComparison.Ordinal))
                return response;

            response = await browser.Get(target.ToString());
        }

        return response;
    }

    // The redirect that sends the browser to the provider, without following it.
    public static async Task<Uri> Begin(Browser browser, string startPath)
    {
        var response = await browser.Get(startPath);
        return response.Headers.Location!;
    }

    private static bool IsRedirect(HttpResponseMessage response) =>
        (int)response.StatusCode is >= 300 and < 400;
}
