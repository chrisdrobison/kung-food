---
title: Admin
description: The instance admin role, how it is assigned and recovered, and the admin pages.
---

# Admin

An **instance admin** manages the server as a whole. This is separate from a household owner, who manages one household. Admins can't see any household's recipes, plans, lists or photos.

## Who the first admin is

On a server with no admin, the first account created becomes the admin.

On a publicly reachable server, set `Admin:FirstAdminEmail` so that only the account with that email (case-insensitive) can become the first admin:

```bash
Admin__FirstAdminEmail=ana@example.com
```

With Compose, put it in `api.env` and run `docker compose up -d`.

## Recovering admin access

If every admin is locked out, grant the role from the server using the migrator image:

```bash
docker compose run --rm migrator grant-admin ana@example.com
```

It reports whether the account was promoted, was already an admin, or doesn't exist. It doesn't run migrations.

## Admin pages

Admins see an **Admin** link at the bottom of the sidebar on desktop and on **Your account** on all screen sizes. Both open `/admin`.

![The admin Overview page](@site/screenshots/462-admin-overview/overview-desktop.webp)

`/admin` and `/api/admin` return 404 to non-admins. The pages are:

- **Overview**: how many accounts and households the server has, the sign-up mode and open invites, this month's model spend (with the ceiling, if one is set), the storage used and the latest [storage check](storage.md#daily-reconciliation).
- [Accounts](accounts.md): every account.
- [Households](households.md): every household with size and model spend.
- [Sign-ups](sign-ups.md): who can create an account.
- [Settings](#settings) and [Activity](#activity), below.

## Settings

**Settings** holds server-wide settings that apply without a restart, saved together with one **Save**. **Model budget per household** is the monthly AI spend limit for households without their own [budget](households.md#a-households-own-budget). Enter $0 to $10,000 in whole cents; it applies from each household's next model call.

**Storage quota per household** is the storage limit for households without their own [quota](households.md#a-households-own-storage-quota). Enter 1 to 1,048,576 whole MB, or tick **No limit**. See [Storage used and quotas](storage.md#quotas).

**Model ceiling for the server** is the most every household together may spend on AI a month. Leave it empty for no ceiling. See [Server-wide model ceiling](households.md#server-wide-model-ceiling).

![The admin Settings page](@site/screenshots/460-storage-quotas/settings-desktop.webp)

`Models:MonthlyCapUsd` and `Storage:HouseholdQuotaMb` are the defaults until a value is saved here; after that the saved value wins. The budget can be changed but not cleared; the quota can be set to no limit; the ceiling can be emptied. Changes are recorded in [Activity](#activity).

## Activity

**Activity** is the admin audit log, newest first: time, admin, action and target. It records admin grants and revocations, account disabling and enabling, sign-up mode changes, sign-up invites, budget and storage quota changes, and household suspension and deletion. Emails are stored as they were at the time, so entries stay readable after an account is deleted. Click an admin or target to filter by it. Actions that change nothing, such as granting admin to an existing admin, aren't recorded.

![The admin Activity page](@site/screenshots/453-audit-log-grant-admin/activity-desktop.webp)

## Storage

The server tracks each household's storage and reconciles it against the bucket daily. See [Storage used and quotas](storage.md).
