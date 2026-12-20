---
title: Sign-ups
description: Open and invite-only sign-up modes, household invitations, and admin sign-up invites.
---

# Sign-ups

**Sign-ups** controls who can create an account:

- **Anyone** (default): anyone who can reach the server.
- **Invite only**: only people with an invitation.

![The admin Sign-ups page](@site/screenshots/455-sign-up-mode/sign-ups-desktop.webp)

Changes save immediately and are recorded in [Activity](index.md#activity).

## Invite-only behaviour

On an invite-only server, the **Create your account** page shows **This server is invite only.** and a **Sign in** link instead of the form. Sign-up attempts by any method, including Google, are refused.

![The sign-up page on an invite-only server](@site/screenshots/455-sign-up-mode/register-invite-only-desktop.webp)

## Household invitations still work

Household owners can still invite people when sign-ups are invite only. Someone who opens a household invitation can create an account by any method, and the account joins that household as a member instead of getting its own. Each invitation works once.

The same applies when sign-ups are open; without an invitation, a new account gets its own household.

Expired, used or withdrawn invitations show **This invitation can't be used.** Existing accounts never need an invitation to sign in.

![The sign-in page after Google was refused on an invite-only server](@site/screenshots/455-sign-up-mode/sign-in-closed-desktop.webp)

## Sign-up invites

A **sign-up invite** lets one person create an account with their own household while sign-ups are invite only. Admins create them under **Sign-up invites** on the same page. Each is single-use and expires after 14 days.

![The Sign-up invites section with two open invites](@site/screenshots/456-sign-up-invites/sign-up-invites-desktop.webp)

**Make a sign-up invite** opens a form:

- **Email (optional)** restricts the invite to one address. Without it, anyone with the link can use it.
- **Email the link** sends the invite, if [SMTP is configured](../../configuration/index.md#example-email-for-password-reset) and an address is entered. If sending fails, the invite is still created and the link can be copied.

The link, `https://your-server/register#<token>`, is shown once. Only a hash of the token is stored, so it can't be shown or re-sent later; create a new invite instead.

![The link just made](@site/screenshots/456-sign-up-invites/sign-up-invites-made-desktop.webp)

The list shows open invites, oldest first, with recipient, creator and expiry. **Revoke** withdraws one immediately. Creating and revoking are recorded in [Activity](index.md#activity); redeeming one isn't.

### Redeeming an invite

The link opens the **Create your account** form. The person signs up by any method and owns a new household. A used, revoked or expired link shows **This invitation can't be used.**

![The register page opened from an invite that no longer works](@site/screenshots/456-sign-up-invites/register-dead-invite-desktop.webp)

The token is in the URL fragment and moves to session storage on load, so it never reaches server logs or browser history. If a household invitation is pending in the same browser, it takes precedence.
