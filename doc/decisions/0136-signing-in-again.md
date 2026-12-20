# 0136: Signing in again

Date: 2026-12-19. Status: accepted.

## Context

Issue 453, the third slice of epic 450 ([the plan](../plans/11-instance-admin.md)). Granting and revoking instance admin (and later the other admin actions) should need proof that the person at the keyboard is the admin, not a session left open. This record covers how the server knows how long ago a session was made by a sign-in, and how a person signs in again.

## Decision

1. **The time lives in the cookie ticket's properties.** The application cookie's `OnSigningIn` event sets `.kf.signedInAt` (ISO 8601, round-trip) when the properties do not carry it yet. It is not a claim: a refreshed principal rebuilds its claims and would lose it, while the ticket's properties are kept by sliding renewal and by `RefreshSignInAsync`. Every real sign-in (passkey, password, Google, registration) builds new properties, so it gets a fresh time.
2. **Recent is 5 minutes.** `RecentSignIn` in the domain holds when a sign-in was at most 5 minutes before now. An unknown time (a session made before this change, a bearer token) is not recent.
3. **The decision is in the interactor.** The grant and revoke commands carry the session's sign-in time; the handler, with its `TimeProvider`, answers the problem `sign-in-again` (403) before anything changes. The controller only passes the time in.
4. **Signing in again reuses the ordinary sign-in endpoints.** A new sign-in is a new session with a new time. Signing in again as a different account is no hole: the server acts only as whoever is signed in, and the web app sends that person to `/` as a courtesy.
5. **Google cannot be forced to ask for a password.** `GET /api/auth/google/sign-in?reauthenticate=true` asks Google for its account chooser (`prompt=select_account`) with `login_hint` the signed-in account's email. Whoever still holds the Google session can pass it; that is the strongest Google lets a relying party ask for. The web app does not resume the action after the round trip, since the browser leaves the page; the admin repeats it. After a passkey or password the web app retries once by itself.

## Checks

`RecentSignIn` boundaries: Specs. The time set at sign-in and kept across renewal, the `sign-in-again` mapping and the Google parameters: Web tier. The refusal before any write: Integration tier. The dialog switching to signing in again and retrying: Vitest.

Added later: see [ADR 0151](0151-deleting-a-household.md).
