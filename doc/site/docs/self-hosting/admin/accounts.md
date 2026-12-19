---
title: Accounts
description: The admin's list of every account on the server, what it shows and how to search it.
---

# Accounts

**Accounts** in the [admin](index.md) lists every account on the server, newest first.

![The admin Accounts page](/452-admin-accounts/accounts-desktop.png)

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

![Signing in again before making an admin](/453-audit-log-grant-admin/sign-in-again-desktop.png)
