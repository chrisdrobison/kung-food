---
title: Accounts
description: Listing, searching, promoting and disabling accounts.
---

# Accounts

**Accounts** lists every account on the server, newest first.

![The admin Accounts page](@site/screenshots/452-admin-accounts/accounts-desktop.webp)

Each row shows the name, email, an **Admin** badge where applicable, and:

- **Joined** and **Last sign-in** dates.
- **Signs in with**: passkey, password and/or Google.
- **Households**: names only, with the account's role in each.

Search matches part of an email or name, case-insensitively. Results are paginated at 50, and the search and page are kept in the URL.

Accounts created before these timestamps were tracked show **Not recorded**. The join date stays that way; the last sign-in fills in at the next sign-in.

## Granting and revoking admin

Use **Make admin** or **Remove admin** in a row's menu. Both require confirmation and are recorded in [Activity](index.md#activity).

You can remove your own admin role if another admin exists. Removing the last admin is refused.

### Re-authentication

Both actions require a sign-in within the last 5 minutes; otherwise you're prompted to **Sign in again**. After a passkey or password, the action completes automatically. After Google, you return to the page and repeat the action. Google shows its account chooser but can't be forced to re-prompt for a password.

![Signing in again before making an admin](@site/screenshots/453-audit-log-grant-admin/sign-in-again-desktop.webp)

## Disabling an account

Use **Disable account** or **Enable account** in a row's menu. Disabling requires confirmation; enabling doesn't. Both are recorded in [Activity](index.md#activity).

![The Accounts page with a disabled account and its menu open](@site/screenshots/454-disable-account/accounts-desktop.webp)

A disabled account:

- can't sign in by any method; the sign-in page says the account is disabled (a wrong password still reports a wrong password);
- has its sessions ended on their next request;
- has its access tokens and OAuth connections refused.

Nothing is deleted, and re-enabling restores everything. The account's households keep working for other members, even if it was the only owner.

You can't disable your own account or the last enabled admin. Removing your own admin role is also refused if the only other admin is disabled.

An already-open page keeps receiving SignalR updates until it reconnects.

![The confirmation before disabling an account](@site/screenshots/454-disable-account/disable-dialog-desktop.webp)

