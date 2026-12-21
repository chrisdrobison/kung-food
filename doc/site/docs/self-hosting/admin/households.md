---
title: Households
description: Listing households, setting per-household AI budgets and storage quotas, the server-wide AI ceiling, and suspending and deleting households.
---

# Households

**Households** lists every household on the server, newest first, by this month's model spend with **Highest spend**, or by storage used with **Most storage**.

Each row shows:

- name and owners' emails;
- counts, such as **2 members · 3 eaters · 41 recipes · 12 photos**;
- model spend this month against its budget, such as **$0.42 of $1.00 this month**, with an **Own budget** badge if it has its own;
- storage used against its [storage quota](#a-households-own-storage-quota), such as **212 MB of 1 GB stored** or **212 MB stored, no limit**, with an **Own quota** badge if it has its own;
- creation date (**unknown** for older households);
- a **Suspended** badge if [suspended](#suspending-a-household), or **Deleting** while it is [being deleted](#deleting-a-household).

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

## Server-wide model ceiling

A household's budget limits that household. The **model ceiling** limits all of them together, so a server with many households can't spend more on built-in AI than you intend, however the budgets add up.

Set it on **Settings** under **Monthly ceiling**: $0 to $10,000 in whole cents, saved with the one **Save**. Leave it empty for no ceiling, which is how a server starts. $0 pauses built-in AI on the whole server. A change applies from the next model call, and Activity records it.

![The Settings page with the model ceiling](@site/screenshots/463-model-ceiling/settings-desktop.webp)

Every call checks the ceiling after the household's own budget. Once every household's calls this calendar month (UTC) add up to the ceiling, no model is asked until the 1st of the next month. A household that has also spent its own budget is told its budget is spent. The Overview's spend tile shows **of $20.00 ceiling**, then **AI paused until 1 January (UTC)** once it is reached.

![The Overview spend tile at the ceiling](@site/screenshots/463-model-ceiling/overview-paused-desktop.webp)

### What members see

AI features answer that built-in AI is paused on this server for the month, and the usage row on the account page reads **AI is paused on this server until 1 January (UTC)**. Everything that doesn't need a model still works. A call that is already running when the ceiling is reached still finishes, so the total can pass the ceiling by one call.

![A member's usage row when the server is paused](@site/screenshots/463-model-ceiling/usage-paused-desktop.webp)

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

## Deleting a household

Only a [suspended](#suspending-a-household) household can be deleted, so suspend it first; that also gives its members time to export from **Your account**. **Delete** appears in a suspended household's menu.

The dialog states what goes: the household's recipes, photos and the space its files take. Type the household's name exactly, then choose **Delete household**. Like [granting admin](accounts.md#re-authentication), it needs a sign-in within the last 5 minutes, and prompts you to **Sign in again** otherwise. There is no undo.

![The Delete dialog with the name typed](@site/screenshots/461-delete-household/delete-dialog-desktop.webp)

![Signing in again before deleting](@site/screenshots/461-delete-household/sign-in-again-desktop.webp)

A background job then removes every file the household stored, followed by all of its rows in one transaction, including its invitations, share links, public cookbooks, access tokens and assistant connections, and the cookbook shares to and from other households. The row shows **Deleting**, with no menu, until the job ends, and Activity records **Deleted household** with the member count and bytes freed.

![A household being deleted](@site/screenshots/461-delete-household/households-desktop.webp)

A failed job is retried, first within minutes and then over hours. If it gives up, `POST /api/admin/households/{id}/deletion` with the household's name starts it again; running it again is safe. An upload that was in progress when the household was suspended can leave one file behind, which the daily storage check reports as unrecorded.

### Deleted by its owner

An owner can delete the household in use without an admin. **Your account** shows an owner **Delete this household**; members who are not owners do not see it. The dialog states what goes, offers **Download everything** first, and asks for the household's name and a sign-in within the last 5 minutes. The household doesn't need to be suspended first.

![An owner's Delete this household section](@site/screenshots/465-owner-deletes-household/account-section-desktop.webp)

![The dialog before the owner types the name](@site/screenshots/465-owner-deletes-household/delete-dialog-desktop.webp)

The same job then removes it, and Activity records **Deleted household** with the owner as the person who did it. Until it ends, the household is left out of its members' lists, so they move to another household, or get a new empty one, at once. Every other member sees a notice the next time they open the app until they dismiss it.

![The notice a member sees](@site/screenshots/465-owner-deletes-household/notice-desktop.webp)

### What is kept

- Members' accounts. A member whose only household was deleted gets a new empty household the next time the app lists their households, right after sign-in.
- Copies of its recipes that other households saved. They stay as they are, and their link back to the original reads as gone.
- Comments members wrote on other households' shared cookbooks, and the recipe versions they saved there, which belong to those households.
