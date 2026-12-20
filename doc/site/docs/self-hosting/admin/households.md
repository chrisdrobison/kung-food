---
title: Households
description: The admin's list of every household on the server with its size, storage and model spend, a household's own model budget and storage quota, what a budget of $0 means, and suspending and resuming a household.
---

# Households

**Households** in the [admin](index.md) lists every household on the server, newest first. Choose **Highest spend** to put the households that spent most on models this month first, or **Most storage** for the ones that stored most.

![The admin Households page](@site/screenshots/457-admin-households/households-desktop.webp)

Each household shows:

- its name, and **Owners:** their emails;
- its size, as in **2 members · 3 eaters · 41 recipes · 12 photos**;
- what it spent on models this month against the budget it has, as in **$0.42 of $1.00 this month**, with an **Own budget** mark when the budget is its own;
- what it has stored against its [storage quota](#a-households-own-storage-quota), as in **212 MB of 1 GB stored**, or **212 MB stored, no limit**, with an **Own quota** mark when the quota is its own;
- **Created** with the day, or **Created: unknown** for a household made before the day was kept;
- a **Suspended** mark when it is [suspended](#suspending-a-household).

![The admin Households page with each household's storage](@site/screenshots/460-storage-quotas/households-desktop.webp)

## What it never shows

Only names, owners' emails, counts and spend. Never a recipe's title or anything else inside a household, and there is no way to open one from here.

## Search and pages

The search matches part of a household's name or of any member's email, ignoring case. The search and the sort stay in the address, so a page can be bookmarked. Fifty households fit on a page.

## A household's own budget

Each household may spend up to a **budget** a month on the server's built-in AI, in US dollars. A household has, in order, its own budget, else the default saved on the [Settings](index.md#settings) page, else `Models:MonthlyCapUsd` from the [configuration](../../configuration/index.md#example-choose-a-model-provider).

**Set budget** on a household's menu opens a dialog with a dollar field. **Save** keeps the amount; **Use server default** appears when the household has its own budget and takes it away. A budget is from $0 to $10,000, in whole cents; anything else is refused with **A budget is from $0 to $10,000, in whole cents.**

![The Set budget dialog](@site/screenshots/457-admin-households/set-budget-desktop.webp)

The change is in force on the household's next model call, with no restart. [Activity](index.md#activity) records **Set a household budget** with the amount, or **Cleared a household budget**; saving what a household already has changes and records nothing.

## A household's own storage quota

A household may store up to a **storage quota**. It has, in order, its own quota, else the default saved on the [Settings](index.md#settings) page, else `Storage:HouseholdQuotaMb`. See [Storage used and quotas](storage.md#quotas) for what is refused at it.

**Set storage quota** on a household's menu opens **Storage quota for** the household, with a field in MB and a **No limit** box that turns the field off. **Save** keeps it; **Use server default** appears when the household has its own quota and takes it away. A quota is from 1 MB to 1,048,576 MB, in whole megabytes; anything else is refused with **A storage quota is from 1 MB to 1,048,576 MB, in whole megabytes, or no limit.**

![The Set storage quota dialog](@site/screenshots/460-storage-quotas/quota-dialog-desktop.webp)

[Activity](index.md#activity) records **Set a household storage quota** with the amount or **No limit**, or **Cleared a household storage quota**; saving what a household already has changes and records nothing.

## What $0 means

A budget of **$0** turns the built-in AI off for that household: every model call is refused before anything is sent, and the household's **Your account** page says **AI is not included for this household.** Imports and everything else that needs no model still work.

![The usage row of a household with a $0 budget](@site/screenshots/457-admin-households/usage-not-included-desktop.webp)

## Suspending a household

**Suspend** on a household's menu stops anyone using it, and keeps everything in it. A dialog asks once: **Members can't open \{name\} until you resume it. Nothing is deleted.** Choose **Suspend**. The row then shows **Suspended**, and its menu offers **Resume**, which needs no confirmation and puts everything back as it was.

![The Suspend dialog](@site/screenshots/458-suspend-households/suspend-dialog-desktop.webp)

[Activity](index.md#activity) records **Suspended household** and **Resumed household** with the household's name. Suspending a household that is suspended, or resuming one that is not, changes and records nothing.

### What members see

A member of a suspended household can still sign in and use their other households. In the household chooser on **Your account** it is greyed, with **This household is suspended by the server's admin.**, and cannot be opened. When it is the only household they have, or it is suspended while they have it open, the sentence takes the place of the app and the account link stays.

![A member's chooser with a suspended household](@site/screenshots/458-suspend-households/chooser-desktop.webp)

![The suspended household in place of the app](@site/screenshots/458-suspend-households/suspended-screen-desktop.webp)

A member's access tokens and Claude or ChatGPT connections for it stop working, as if they had been revoked, and work again when the household is resumed.

### What stops answering to outsiders

Everything the household hands out reads as missing, not as suspended, so suspending tells outsiders nothing:

- the pages and photos of its public cookbooks;
- its cookbooks shared with other households: they leave the other household's shared list, and cannot be opened, read, copied or commented on;
- its cookbook share links, which cannot be accepted;
- its calendar feed.

Someone who is not a member and asks for the household by its id still gets **No such household**.
