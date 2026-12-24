# 0140: Invitation links in the web app

Date: 2026-12-19. Status: accepted.

## Context

Issue 478. [ADR 0014](0014-invitations.md) built the API for invitations; the web app had no screen to make or open one. An invite-only server (issue 455) needs owners to add their own people, so a new person must be able to open a link, make an account and join.

## Decision

1. **Owners work on `/account`**, under Members: Invite someone makes a link `<origin>/households/join#<token>`, shown once; the open invitations are listed, oldest first, with the owner who made each and the day it stops working. Members who are not owners see none of it.
2. **The join page, `/households/join`, is a public route**, so a visitor sees it and a signed-in person sees the same page with a Join button.
3. **The token travels in the fragment, then in `sessionStorage`.** On load the page moves it from the `#` to one `sessionStorage` key and replaces the address without it. No request line, referrer or server log carries it, and it survives sign-in, registration and Google's round trip (the begin endpoint takes a `returnUrl` query, `/households/join`, which holds no token). It is forgotten when joining succeeds or the server refuses it; a network failure keeps it.
4. **Joining** calls `POST /api/invitations/accept`, reads the households again, makes the joined one the household in use ([ADR 0068](0068-choosing-a-household.md)) and goes to `/recipes`.
5. **Withdrawing needs no confirmation**, as with cookbook links: the link can be made again.
6. **A new account still starts its own household**, as before, until issue 455 changes how an account is created from an invitation.

## Costs accepted

1. The page cannot name the household before joining: no API reads an invitation without accepting it.
2. `sessionStorage` is per tab: a link opened in one tab and signed in from another does not carry the token.
3. A script on the page could read the stored token; the app loads none but its own.

## Not chosen

1. **The token in the path or a query.** It would reach the server's logs.
2. **A page for signed-in people only.** A visitor would sign in without knowing why, and the token would need another way across sign-in.
3. **A confirmation before Withdraw.** Nothing is lost that one click cannot make again.

Added later: see [0141](0141-sign-up-mode.md).

Added later: see [0183](0183-sign-in-at-the-set-table.md).
