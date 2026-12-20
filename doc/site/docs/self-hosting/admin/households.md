---
title: Households
description: Listing households, setting per-household AI budgets and storage quotas, and suspending households.
---

# Households

**Households** lists every household on the server, newest first, by this month's model spend with **Highest spend**, or by storage used with **Most storage**.

Each row shows:

- name and owners' emails;
- counts, such as **2 members · 3 eaters · 41 recipes · 12 photos**;
- model spend this month against its budget, such as **$0.42 of $1.00 this month**, with an **Own budget** badge if it has its own;
- storage used against its [storage quota](#a-households-own-storage-quota), such as **212 MB of 1 GB stored** or **212 MB stored, no limit**, with an **Own quota** badge if it has its own;
- creation date (**unknown** for older households);
- a **Suspended** badge if [suspended](#suspending-a-household).

![The admin Households page](@site/screenshots/460-storage-quotas/households-desktop.webp)

The page shows only these fields. Household content, such as recipe titles, is never shown, and households can't be opened from here.

Search matches part of a household name or any member's email, case-insensitively. Search and sort are kept in the URL. Results are paginated at 50.

## A household's own budget

Each household has a monthly AI budget in US dollars. The effective budget is the household's own, else the default on the [Settings](index.md#settings) page, else `Models:MonthlyCapUsd` from [configuration](../../configuration/index.md#example-choose-a-model-provider).

**Set budget** in a row's menu sets an amount from $0 to $10,000 in whole cents. **Use server default** removes the household's own budget.

![The Set budget dialog](@site/screenshots/457-admin-households/set-budget-desktop.webp)

Changes apply from the household's next model call and are recorded in [Activity](index.md#activity).

## A household's own storage quota

A household's quota is its own, else the default from [Settings](index.md#settings), else `Storage:HouseholdQuotaMb`. See [Storage used and quotas](storage.md#quotas) for what is refused at the quota.

**Set storage quota** in a household's menu sets its own quota in whole MB (1 to 1,048,576), or **No limit**. **Use server default** removes its own quota. Changes apply from the next upload and are recorded in [Activity](index.md#activity).

![The Set storage quota dialog](@site/screenshots/460-storage-quotas/quota-dialog-desktop.webp)

## What $0 means

A **$0** budget disables AI for the household: model calls are refused before anything is sent, and **Your account** shows **AI is not included for this household.** Import and other features that don't need a model keep working.

![The usage row of a household with a $0 budget](@site/screenshots/457-admin-households/usage-not-included-desktop.webp)

## Suspending a household

**Suspend** in a row's menu blocks all access to the household without deleting anything. It requires confirmation. **Resume** restores access immediately.

![The Suspend dialog](@site/screenshots/458-suspend-households/suspend-dialog-desktop.webp)

Both are recorded in [Activity](index.md#activity).

### What members see

Members can still sign in and use their other households. The suspended household is greyed out in the household switcher on **Your account** and can't be opened. If it's their only household, or it's suspended while open, the app is replaced by a suspension notice.

![A member's chooser with a suspended household](@site/screenshots/458-suspend-households/chooser-desktop.webp)

![The suspended household in place of the app](@site/screenshots/458-suspend-households/suspended-screen-desktop.webp)

Access tokens and assistant connections for the household are refused until it is resumed.

### Shared content

To outsiders, the household's shared content returns not found rather than revealing the suspension:

- the pages and photos of its public cookbooks;
- cookbooks shared with other households, which disappear from their shared lists;
- cookbook share links, which can't be accepted;
- its calendar feed.

Non-members requesting the household by id get **No such household**, as before.
