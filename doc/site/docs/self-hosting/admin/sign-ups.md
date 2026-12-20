---
title: Sign-ups
description: Open or invite only, who can create an account, and how household invitations still work when sign-ups are closed.
---

# Sign-ups

**Sign-ups** in the [admin](index.md) sets who can create an account on this server. There are two choices:

- **Anyone**: anyone who opens the server can create an account. This is the default, so the first person can sign up.
- **Invite only**: only people with an invitation can create an account.

![The admin Sign-ups page](/455-sign-up-mode/sign-ups-desktop.png)

Choosing one saves at once and a message says **Sign-ups are invite only.** or **Sign-ups are open.** If saving fails the choice goes back and the page says why. Each change is recorded in [Activity](index.md#activity) as **Made sign-ups invite only** or **Opened sign-ups**; choosing what is already chosen changes and records nothing.

## What a visitor sees

On an invite-only server the **Create your account** page has no form. It says **This server is invite only.**, asks the visitor to ask someone on the server for an invitation, and offers **Sign in**. A visitor who tries anyway, by passkey, password or Google, is refused and no account is made. After Google the sign-in page shows the same message.

![The sign-up page on an invite-only server](/455-sign-up-mode/register-invite-only-desktop.png)

## Household invitations still work

When sign-ups are invite only, a household's owners can still add their own people. A person who opens an owner's invitation link can create an account, by passkey, password or Google, and the account joins that household as a member. It does not start a household of its own. The invitation is used up by that one account.

This is true when sign-ups are open too: creating an account from an invitation joins the household. Without an invitation the account starts its own household, as always.

If the invitation has expired, been used or been withdrawn, the page says **This invitation can't be used.** and nothing is created. People who already have an account are not affected: signing in never needs an invitation.

![The sign-in page after Google was refused on an invite-only server](/455-sign-up-mode/sign-in-closed-desktop.png)

Admin invitations, which create an account with a household of its own, are not built yet.
