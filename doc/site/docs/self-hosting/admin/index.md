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

With Compose, put it in `api.env` and run `docker compose up -d`. With the Helm chart, put it under [`settings`](../helm.md#api-settings).

## Recovering admin access

If every admin is locked out, grant the role from the server using the migrator image:

```bash
docker compose run --rm migrator grant-admin ana@example.com
```

With the Helm chart, use [this command](../helm.md#recovering-admin-access).

It reports whether the account was promoted, was already an admin, or doesn't exist. It doesn't run migrations.

## Admin pages

Admins see an **Admin** link at the bottom of the sidebar on desktop and on **Account** on all screen sizes. Both open `/admin`. The admin pages are blue where the rest of the app is green. From 1024 px they have their own sidebar, with the server's address under **Admin** and **Back to Kung Food** at the foot; narrower, a top bar and a tab bar.

![The admin Overview page](@site/screenshots/579-admin/overview-desktop.webp)

`/admin` and `/api/admin` return 404 to non-admins. The pages are:

- **Overview**: what needs attention, four figures and the latest changes.
- [Households](households.md): every household with what it uses of its limits.
- [Accounts](accounts.md): every account.
- [Sign-ups](sign-ups.md): who can create an account.
- [Limits](#limits) and [Activity](#activity), below. On a phone, **Activity** is reached with **See all** on the Overview.

## Overview

**Worth a look** comes first:

1. The server's [AI limit](households.md#server-wide-ai-limit), once it is close or reached.
2. Households that have reached a limit, then those close to one. A use is **close** from 90 % of a limit and **reached** at it; no limit, or a limit of 0, is never either.
3. Files the [storage check](storage.md#daily-reconciliation) found missing or not on the server's list.
4. Suspended households.

At most ten households are listed, then how many more there are. Under it are four figures, each leading to its page: **AI this month**, **Stored**, **Accounts** and **Sign-ups**. **Storage check** shows the latest run in a panel.

## Limits

**Limits** holds the server-wide limits. They apply without a restart and are saved together with one **Save**.

- **AI per household** is the monthly AI spend for households without their own [amount](households.md#a-households-own-ai-limit): $0 to $10,000 in whole cents. It applies from each household's next model call.
- **Storage per household** is the storage for households without their own [limit](households.md#a-households-own-storage-limit), typed in GB and kept in whole MB (1 MB to 1 TB), or **No limit**. See [Storage used and limits](storage.md#limits).
- **AI for the whole server** is the most every household together may spend on AI a month. Leave it empty for no limit. See [Server-wide AI limit](households.md#server-wide-ai-limit).

![The admin Limits page](@site/screenshots/579-admin/limits-desktop.webp)

`Models:MonthlyCapUsd` and `Storage:HouseholdQuotaMb` are the defaults until a value is saved here; after that the saved value wins. Changes are recorded in [Activity](#activity). `/admin/settings`, the page's old address, leads here.

## Activity

**Activity** is the admin audit log, newest first, one sentence for each change: admin grants and removals, account disabling and enabling, sign-up changes and invites, limit changes, and household suspension and deletion. Admins are named by their display name, or by email once the account is gone or when two admins share a name. Select an admin or a target to filter by it. Actions that change nothing, such as making an admin an admin, aren't recorded.

![The admin Activity page](@site/screenshots/579-admin/activity-desktop.webp)

## Storage

The server tracks each household's storage and reconciles it against the bucket daily. See [Storage used and limits](storage.md).
