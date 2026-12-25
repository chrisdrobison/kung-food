---
title: Households
description: Listing households, their AI and storage limits, the server-wide AI limit, and suspending and deleting households.
---

# Households

**Households** lists every household on the server, newest first, or by this month's AI spend with **Most AI**, or by storage used with **Most stored**.

![The admin Households page](@site/screenshots/579-admin/households-desktop.webp)

Each row shows the name (**Suspended** or **Deleting** where that applies), the first owner's email and how many members, and what the household uses of its two limits, such as **AI $4.80 of $5** and **4.7 GB of 5 GB**. The bars turn amber when a use is close to its limit and red when it is reached. **AI off** means a $0 limit; a household with no storage limit shows what it stores, such as **860 MB, no limit**.

Search matches part of a household name or any member's email, case-insensitively. Search and order are kept in the URL. Results are paginated at 50.

Selecting a row opens the household in a panel, with its owners, people, recipes and photos, its limits, and suspending. The address keeps which household is open, so Back closes the panel. Household content, such as recipe titles, is never shown.

![A household's panel](@site/screenshots/579-admin/household-panel-desktop.webp)

## A household's own AI limit

Each household has a monthly AI limit in US dollars. It is the household's own amount, else the default on the [Limits](index.md#limits) page, else `Models:MonthlyCapUsd` from [configuration](../../configuration/index.md#example-choose-a-model-provider).

Under **AI a month** in the panel, choose **Own amount** and type $0 to $10,000 in whole cents, or choose **Default** to drop it, then **Save**. Changes apply from the household's next model call and are recorded in [Activity](index.md#activity).

## A household's own storage limit

A household's storage limit is its own, else the default from [Limits](index.md#limits), else `Storage:HouseholdQuotaMb`. See [Storage used and limits](storage.md#limits) for what is refused at the limit.

Under **Storage** in the panel, choose **Own** and type an amount in GB (1 MB to 1 TB), **No limit**, or **Default**, then **Save**. Changes apply from the next upload and are recorded in [Activity](index.md#activity).

## What $0 means

A **$0** limit disables AI for the household: model calls are refused before anything is sent, and **Your account** shows **AI is not included for this household.** Import and other features that don't need a model keep working.

![The usage row of a household with a $0 budget](@site/screenshots/457-admin-households/usage-not-included-desktop.webp)

## Server-wide AI limit

A household's limit holds that household. The server-wide limit holds all of them together, so a server with many households can't spend more on built-in AI than you intend, however their limits add up.

Set it on **Limits** under **AI for the whole server**: $0 to $10,000 in whole cents. Leave it empty for no limit, which is how a server starts. $0 pauses built-in AI on the whole server. A change applies from the next model call, and Activity records it.

Every call checks it after the household's own limit. Once every household's calls this calendar month (UTC) add up to it, no model is asked until the 1st of the next month. A household that has also reached its own limit is told its budget is spent. The Overview then says **AI is paused for everyone** and when it starts again.

### What members see

AI features answer that built-in AI is paused on this server for the month, and the usage row on the account page reads **AI is paused on this server until 1 January (UTC)**. Everything that doesn't need a model still works. A call that is already running when the limit is reached still finishes, so the total can pass the limit by one call.

![A member's usage row when the server is paused](@site/screenshots/463-model-ceiling/usage-paused-desktop.webp)

## Suspending a household

**Suspend** in the panel blocks all access to the household without deleting anything. It takes one press, then a message with **Undo**. A suspended household's panel has **Resume**, which restores access at once.

![A suspended household's panel](@site/screenshots/579-admin/household-suspended-desktop.webp)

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

Only a [suspended](#suspending-a-household) household can be deleted, so suspend it first; that also gives its members time to export from **Your account**. **Delete for good** appears in a suspended household's panel.

The dialog states what goes: the household's recipes, photos and the space its files take. Type the household's name exactly, then choose **Delete household**. Like [granting admin](accounts.md#re-authentication), it needs a sign-in within the last 5 minutes, and prompts you to **Sign in again** otherwise. There is no undo.

![The Delete dialog with the name typed](@site/screenshots/579-admin/delete-household-dialog-desktop.webp)

A background job then removes every file the household stored, followed by all of its rows in one transaction, including its invitations, share links, public cookbooks, access tokens and assistant connections, and the cookbook shares to and from other households. The row shows **Deleting**, and its panel offers nothing, until the job ends. Activity records the deletion with the member count and bytes freed.

A failed job is retried, first within minutes and then over hours. If it gives up, `POST /api/admin/households/{id}/deletion` with the household's name starts it again; running it again is safe. An upload that was in progress when the household was suspended can leave one file behind, which the daily storage check reports as unrecorded.

### Deleted by its owner

An owner can delete the household in use without an admin. **Your account** shows an owner **Delete this household**; members who are not owners do not see it. The dialog states what goes, offers **Download everything** first, and asks for the household's name and a sign-in within the last 5 minutes. The household doesn't need to be suspended first.

![An owner's Delete this household section](@site/screenshots/465-owner-deletes-household/account-section-desktop.webp)

![The dialog before the owner types the name](@site/screenshots/465-owner-deletes-household/delete-dialog-desktop.webp)

The same job then removes it, and Activity records the deletion with the owner as the person who did it. Until it ends, the household is left out of its members' lists, so they move to another household, or get a new empty one, at once. Every other member sees a notice the next time they open the app until they dismiss it.

![The notice a member sees](@site/screenshots/465-owner-deletes-household/notice-desktop.webp)

### What is kept

- Members' accounts. A member whose only household was deleted gets a new empty household the next time the app lists their households, right after sign-in.
- Copies of its recipes that other households saved. They stay as they are, and their link back to the original reads as gone.
- Comments members wrote on other households' shared cookbooks, and the recipe versions they saved there, which belong to those households.
