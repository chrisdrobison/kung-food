---
title: Accounts
description: The admin's list of every account on the server, what it shows and how to search it.
---

# Accounts

**Accounts** in the [admin](index.md) lists every account on the server, newest first.

![The admin Accounts page](@site/screenshots/452-admin-accounts/accounts-desktop.webp)

Each account shows its name, an **Admin** mark if it is an admin, and its email. Under that:

- **Joined**: the day the account was made.
- **Last sign-in**: the day and time of its latest sign-in, by passkey, password or Google.
- **Signs in with**: its sign-in methods.
- **Households**: the households it belongs to, and whether it is an owner or a member in each. Only the household's name is shown, never what is in it.

## Search and pages

Type part of an email or a name in **Search by email or name**. Case does not matter. The count under the box says how many accounts match.

Fifty accounts fit on a page. **Previous** and **Next** move between pages, and the address keeps your search and page, so the browser's Back button returns to them.

## "Not recorded"

Accounts made before the server kept these times read **Not recorded** under **Joined** and **Last sign-in**. Nothing fills in the join date later. The last sign-in appears the next time the person signs in.

## Granting and revoking admin

Each row has a menu with **Make admin** or **Remove admin**. Both ask you to confirm, and both are recorded in [Activity](index.md#activity). Making someone an admin that already is one, or removing one that is not, changes nothing and records nothing.

You may remove your own admin while another admin remains. Then you leave the admin pages. The server always keeps one admin: removing the last one is refused with "The server needs at least one admin."

## Signing in again

Granting and removing admin need a sign-in from the last 5 minutes. Otherwise the dialog asks you to **Sign in again** with a passkey, your password or Google, whichever your account has. After a passkey or password the action goes through by itself. After Google you land back on the page and repeat it. Google is asked to show its account chooser; it cannot be made to ask for a password.

![Signing in again before making an admin](@site/screenshots/453-audit-log-grant-admin/sign-in-again-desktop.webp)

## Disabling an account

An account's menu also has **Disable account**, or **Enable account** once it is disabled. A disabled account shows a **Disabled** mark beside its name. Disabling asks you to confirm; enabling acts at once. Both are recorded in [Activity](index.md#activity), and doing either to an account already that way changes and records nothing.

![The Accounts page with a disabled account and its menu open](@site/screenshots/454-disable-account/accounts-desktop.webp)

What stops while an account is disabled:

- It cannot sign in, by passkey, password or Google. The sign-in page says "This account is disabled by the server's admin." A wrong password is still just a wrong password.
- Its open sessions end on their next request.
- Its access tokens and OAuth connections, such as Claude's, are refused.

Nothing is deleted. The account's households, tokens and connections are kept, and enabling the account makes all of them work again. The household itself carries on: its other members keep working in it, even when the disabled account was its only owner.

You cannot disable your own account, and the server keeps at least one enabled admin: disabling the last one is refused. For the same reason, removing your own admin is refused while the only other admin is disabled.

A page that is already open on a disabled person's screen, with live updates running, keeps receiving them until it reconnects.

![The confirmation before disabling an account](@site/screenshots/454-disable-account/disable-dialog-desktop.webp)

