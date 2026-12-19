# 0138: The session is checked against the account on every request

Date: 2026-12-19. Status: accepted.

## Context

Issue 454, the fourth slice of epic 450 ([the plan](../plans/11-instance-admin.md)). A disabled account's open sessions must end on their next request, not when the cookie expires 14 days later. ASP.NET Core Identity ends a session when the account's security stamp changes, but it checks the stamp only every 30 minutes and needs a stamp stored on the account. Our account store does not keep one.

## Decision

1. **One read per cookie request.** The application cookie's `OnValidatePrincipal` sends `CheckSignIn` (`Accounts.DisabledAt` read by primary key). When it fails, the principal is rejected and the cookie signed out, so the request is anonymous and answers 401.
2. **The same query decides who may sign in.** `SessionSignInManager.CanSignInAsync` sends `CheckSignIn`, which Identity's passkey sign-in reaches through its pre-sign-in check, and the password and Google actions call before they sign in. One rule, asked in two places.
3. **The security-stamp check is replaced, not kept beside it.** The account store keeps no security stamp, so the interval check had nothing to compare.

## Why the cost is acceptable

A primary-key read on a table with one row per person, once per cookie request, on a server for a household or a few. It adds a round trip to each API call from the web app; at this scale that is far below the cost of a recipe's own queries, and a stamp checked every few minutes would leave a disabled person working for those minutes. If a server grows past the point where it shows, a short in-memory cache keyed by account id, with `DisableAccount` clearing it, is a local change in the one method.

## Not covered

A live SignalR connection already open stays open until it reconnects; it is not closed by this check.

## Checks

The rule on real Postgres: Integration tier. A disabled account's open session answering 401, and each sign-in answering `account-disabled`: Web tier, and passkey and Google end to end in the Integration tier.
