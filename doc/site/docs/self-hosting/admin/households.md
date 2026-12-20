---
title: Households
description: The admin's list of every household on the server with its size and model spend, and a household's own model budget, and what a budget of $0 means.
---

# Households

**Households** in the [admin](index.md) lists every household on the server, newest first. Choose **Highest spend** to put the households that spent most on models this month first.

![The admin Households page](@site/screenshots/457-admin-households/households-desktop.webp)

Each household shows:

- its name, and **Owners:** their emails;
- its size, as in **2 members · 3 eaters · 41 recipes · 12 photos**;
- what it spent on models this month against the budget it has, as in **$0.42 of $1.00 this month**, with an **Own budget** mark when the budget is its own;
- **Created** with the day, or **Created: unknown** for a household made before the day was kept.

## What it never shows

Only names, owners' emails, counts and spend. Never a recipe's title or anything else inside a household, and there is no way to open one from here.

## Search and pages

The search matches part of a household's name or of any member's email, ignoring case. The search and the sort stay in the address, so a page can be bookmarked. Fifty households fit on a page.

## A household's own budget

Each household may spend up to a **budget** a month on the server's built-in AI, in US dollars. A household has, in order, its own budget, else the default saved on the [Settings](index.md#settings) page, else `Models:MonthlyCapUsd` from the [configuration](../../configuration/index.md#example-choose-a-model-provider).

**Set budget** on a household's menu opens a dialog with a dollar field. **Save** keeps the amount; **Use server default** appears when the household has its own budget and takes it away. A budget is from $0 to $10,000, in whole cents; anything else is refused with **A budget is from $0 to $10,000, in whole cents.**

![The Set budget dialog](@site/screenshots/457-admin-households/set-budget-desktop.webp)

The change is in force on the household's next model call, with no restart. [Activity](index.md#activity) records **Set a household budget** with the amount, or **Cleared a household budget**; saving what a household already has changes and records nothing.

## What $0 means

A budget of **$0** turns the built-in AI off for that household: every model call is refused before anything is sent, and the household's **Your account** page says **AI is not included for this household.** Imports and everything else that needs no model still work.

![The usage row of a household with a $0 budget](@site/screenshots/457-admin-households/usage-not-included-desktop.webp)
