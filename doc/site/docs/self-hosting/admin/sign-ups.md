---
title: Sign-ups
description: Open or invite only, who can create an account, how household invitations still work when sign-ups are closed, and how an admin invites a person to make an account of their own.
---

# Sign-ups

**Sign-ups** in the [admin](index.md) sets who can create an account on this server. There are two choices:

- **Anyone**: anyone who opens the server can create an account. This is the default, so the first person can sign up.
- **Invite only**: only people with an invitation can create an account.

![The admin Sign-ups page](@site/screenshots/455-sign-up-mode/sign-ups-desktop.webp)

Choosing one saves at once and a message says **Sign-ups are invite only.** or **Sign-ups are open.** If saving fails the choice goes back and the page says why. Each change is recorded in [Activity](index.md#activity) as **Made sign-ups invite only** or **Opened sign-ups**; choosing what is already chosen changes and records nothing.

## What a visitor sees

On an invite-only server the **Create your account** page has no form. It says **This server is invite only.**, asks the visitor to ask someone on the server for an invitation, and offers **Sign in**. A visitor who tries anyway, by passkey, password or Google, is refused and no account is made. After Google the sign-in page shows the same message.

![The sign-up page on an invite-only server](@site/screenshots/455-sign-up-mode/register-invite-only-desktop.webp)

## Household invitations still work

When sign-ups are invite only, a household's owners can still add their own people. A person who opens an owner's invitation link can create an account, by passkey, password or Google, and the account joins that household as a member. It does not start a household of its own. The invitation is used up by that one account.

This is true when sign-ups are open too: creating an account from an invitation joins the household. Without an invitation the account starts its own household, as always.

If the invitation has expired, been used or been withdrawn, the page says **This invitation can't be used.** and nothing is created. People who already have an account are not affected: signing in never needs an invitation.

![The sign-in page after Google was refused on an invite-only server](@site/screenshots/455-sign-up-mode/sign-in-closed-desktop.webp)

## Sign-up invites

A **sign-up invite** lets one person make an account and a household of their own, even when sign-ups are invite only. Admins make them in **Sign-up invites**, a section below the mode on the same page. It works once, for 14 days.

![The Sign-up invites section with two open invites](@site/screenshots/456-sign-up-invites/sign-up-invites-desktop.webp)

**Make a sign-up invite** opens a short form.

- **Email (optional)** binds the invite to one address. Only an account made with that address can use it; anyone else is told **This invitation is for another email address.** and the invite stays open. Leave it empty and anyone who holds the link can use it.
- **Email the link** appears when the server [sends email](../../configuration/index.md#example-email-for-password-reset) and an address is typed. The link is sent while the invite is made, and a message says **Sent to** the address. If the email does not send, the invite is still made and the page says **The email didn't send. Copy the link instead.**

After **Make invite** the link is shown in a read-only field with **Copy**. It looks like `https://your-server/register#<token>`. **Copy this link now. It won't be shown again.** Kung Food keeps only a hash of the token, so it cannot show the link again or send the email again; make a new invite instead.

![The link just made](@site/screenshots/456-sign-up-invites/sign-up-invites-made-desktop.webp)

The list below holds the invites that can still be used, oldest first, each with who it is **For** (an email, or **Anyone**), who it was **Made by** and when it **Stops working**. **Revoke** withdraws one at once, with no question. Used, revoked and expired invites leave the list. **No open invites.** shows when there are none. [Activity](index.md#activity) records **Made a sign-up invite** and **Revoked a sign-up invite** with the invite's email or **Anyone**; using one is not an admin action and is not recorded.

### What the person sees

Opening the link shows the **Create your account** form, even when the server is invite only, and nothing else is added. They can use a passkey, a password or **Continue with Google**. The account is made with a household of its own, which they own, and the invite stops working. If the link has been used, revoked or has expired, the page says **This invitation can't be used.** and **Ask the person who invited you for a new one.**, and shows no form.

![The register page opened from an invite that no longer works](@site/screenshots/456-sign-up-invites/register-dead-invite-desktop.webp)

The token moves from the address into the browser's session storage as the page opens, so it is not in the history or in any log. A household invitation that is waiting in the same browser is used first. Someone who already has an account and signs in with Google is not affected: signing in never needs an invitation.
