---
title: Admin
description: The instance admin, who gets the role, how to get it back after a lockout, and where the back office is.
---

# Admin

An **instance admin** is an account with authority over the whole server, above every household. It is not the same as a household owner, who runs one household only. An admin never sees a household's recipes, plans, lists or photos.

## Who the first admin is

The first account created on a server with no admin becomes one. A person signing in on their own machine needs to do nothing.

On a server open to the public, set `Admin:FirstAdminEmail` so a stranger who signs up first gains nothing. Only an account with that email, in any case, then becomes the first admin:

```bash
Admin__FirstAdminEmail=ana@example.com
```

Put it in `api.env` beside `compose.yaml` and run `docker compose up -d` again. Every setting is in the [configuration reference](../../configuration/reference.md).

## Getting the role back

If every admin has lost access, make an existing account an admin from the server. This needs database access, which is the proof that you run the server:

```bash
docker compose run --rm migrator grant-admin ana@example.com
```

It answers `ana@example.com is now an instance admin.`, or `ana@example.com is already an instance admin.`, or `No account uses ana@example.com.` It runs no migration.

## Opening the back office

An admin sees an **Admin** link at the bottom of the side bar on a wide screen, and on **Your account** on every screen. Both open `/admin`.

![The admin Overview page](@site/screenshots/451-instance-admin/overview-desktop.webp)

Nobody else is told it exists: `/admin` and `/api/admin` answer "not found" to everyone who is not an admin. The Overview has the count of admins; [Accounts](accounts.md) lists everyone who has signed up, [Households](households.md) lists every household with its size and model spend, and [Sign-ups](sign-ups.md) says who may.

## Settings

**Settings** holds what applies to the whole server and can change without a restart. Today that is two sections, saved together with one **Save**. **Model budget per household** is what each household may spend on AI a month, unless it has its own budget: type a dollar amount from $0 to $10,000, in whole cents, and choose **Save**. A message says **Saved.** and every household without its own [budget](households.md#a-households-own-budget) has it on its next model call.

**Storage quota per household** is what each household may store, unless it has its own quota: type a whole number of megabytes from 1 to 1,048,576, or tick **No limit**. See [Storage used and quotas](storage.md#quotas).

![The admin Settings page](@site/screenshots/460-storage-quotas/settings-desktop.webp)

`Models:MonthlyCapUsd` and `Storage:HouseholdQuotaMb` are only the starting values: until an admin saves one, it is the default; once saved, the saved value wins. The page can change a default but not clear it, except that the storage quota can be set to no limit. Saving what is already saved changes and records nothing; a change is recorded in [Activity](#activity) as **Set the model budget default** or **Set the storage quota default**.

## Activity

**Activity** lists what admins did, newest first: when, which admin, what, and to whom. That is **Granted admin**, **Revoked admin**, **Disabled account**, **Enabled account**, **Made sign-ups invite only**, **Opened sign-ups**, **Made a sign-up invite**, **Revoked a sign-up invite**, **Set the model budget default**, **Set a household budget**, **Cleared a household budget**, **Set the storage quota default**, **Set a household storage quota**, **Cleared a household storage quota**, **Suspended household** and **Resumed household**; a budget or quota entry shows its amount beside it. The emails are kept as they were, so an entry still reads right after an account is gone. Click an admin's email or a target's name to filter by it; the filters show as chips you can remove. Fifty entries fit on a page.

![The admin Activity page](@site/screenshots/453-audit-log-grant-admin/activity-desktop.webp)

## Storage

The server counts what each household has stored and checks the count against the bucket every day. See [Storage used and quotas](storage.md), which also says what is refused at a household's quota.
