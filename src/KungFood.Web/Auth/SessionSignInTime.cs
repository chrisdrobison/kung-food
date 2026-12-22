using System.Globalization;
using Microsoft.AspNetCore.Authentication;

namespace KungFood.Web.Auth;

/// <summary>
/// The time of the sign-in that made the session cookie, kept in the ticket's properties and not in a claim, so that a
/// refreshed principal and sliding renewal keep it. A cookie made before it was kept, or a request not made by a cookie, has none.
/// </summary>
internal static class SessionSignInTime
{
    public const string Key = ".kf.signedInAt";

    public static void StampSignInTime(AuthenticationProperties properties, DateTimeOffset now) =>
        properties.Items.TryAdd(Key, now.ToString("O", CultureInfo.InvariantCulture));

    public static async Task<DateTimeOffset?> ReadSignedInAtAsync(this HttpContext context) =>
        (await context.AuthenticateAsync()).Properties?.GetString(Key) is { } text
        && DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var at
        )
            ? at
            : null;
}
