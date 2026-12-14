# 0073: Access tokens can expire

Date: 2026-12-14. Status: accepted.

## Context

Issue 302, Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). [ADR 0061](0061-mcp-server-with-access-tokens.md) decided a token does not expire and a member revokes one they stop using; people forget, and a token that leaked years ago still works. Out of scope: changing a token's expiry or permissions later, renewing a token, OAuth, and a warning before a token expires.

## Decision

1. **The member chooses a lifetime when making a token: 30 days, 90 days, a year or never, 90 days by default.** The domain's `AccessTokenLifetime` is `Days30`, `Days90`, `Year` or `Never`; the API names it in `NewAccessToken.Lifetime`, left out meaning `Days90`, and a name that is none of the four is refused as `access-token-lifetime-invalid` (400). It is a closed choice, not a number of days, so no token can be made to last an unusual time. Like the permissions, it cannot be changed afterwards.
2. **Stored as an exact instant.** The nullable column `AccessTokens.ExpiresAt` (timestamp with time zone) holds `AccessTokenRules.ExpiryOf(lifetime, now)` with `now` from `TimeProvider`: 30 or 90 days added, or one calendar year added. Null is never. The migration adds the column with no backfill, so a token made before it never expires.
3. **From the expiry instant on, the token is refused.** `ResolveAccessToken` fails with `InvalidAccessToken` when `now >= ExpiresAt` (`AccessTokenRules.IsExpired`; the instant itself is expired), before it looks at the household and without touching last-used. That is the answer for an unknown or revoked secret, so the 401 at `/mcp` is the same and does not say which. The check uses the server's clock, never the client's.
4. **An expired token stays listed and can be removed.** The list and the answer to making a token carry `expiresAt`, absent when it never expires, like `lastUsedAt`. Revoking an expired token is the same delete as any other.
5. **`/account`.** A select "Stops working" with "After 30 days", "After 90 days", "After a year" and "Never", 90 days chosen, sits under the permissions. Each token's row says "Expires on 16 March 2027", "Never expires" or, in the error colour, "Expired on 10 December 2026". The page compares the instant with the browser's clock only to choose the wording; the server decides whether a token works. The info popover's line about what is fixed at making says so of the lifetime too; nothing else is explained twice.

## Costs accepted and limits

1. A token's expiry cannot be extended: a member makes a new token and revokes the old one.
2. Nothing warns that a token is about to expire; an assistant's client sees a 401 and the member sees the date on `/account`.
3. The 90-day default means a member who takes it must make a new token four times a year; the choice "Never" is one click and is not discouraged beyond the default.
4. The page's "Expired" wording depends on the browser's clock, so a device with a wrong clock may mislabel a row; what `/mcp` accepts does not.
