# 0186: Admin in blue, with what needs a look first and a panel for each household or account

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 579, slice 19 of [the design upgrade](../plans/12-design-upgrade.md). The admin pages were cards with a menu on each, and every change went through a dialog. The overview counted, but did not say which household was about to run out. It changes [0134](0134-instance-admin.md) and [0145](0145-admin-households-and-model-budgets.md) in part.

## Decision

1. **Admin is blue.** One class on the page's root swaps the green tokens while an admin page is open, so panels, dialogs and toasts follow. The contrast check covers admin in both themes.
2. **Its own bars.** A side bar on a wide window, a tab bar on a phone. A phone reaches Activity from the overview.
3. **One rule for how full a limit is,** in the domain: reached at or over it, close from 90 % of it, else fine. No limit, and a limit of 0, are fine. The server judges; the pages only draw it.
4. **The overview names households.** It lists those that reached a limit, are close to one or are suspended: ten at most, and how many there are in all. Until now it read counts only. A name, a spend and a size are what the Households list already shows; what is inside a household is still never read.
5. **One household or account opens in a side panel** with everything an admin can change about it. The panel is in the address (`open`), so Back closes it and other pages can link to it. `GET /api/admin/households/{id}` answers one that is not on the page shown.
6. **Suspending and disabling ask nothing and offer Undo.** Making or removing an admin and deleting still ask, and still need a recent sign-in.
7. **Settings is called Limits,** because limits are all it holds. Storage is typed in GB and kept in whole MB.
8. **The log reads as sentences** with the admin's name as it is now. The stored email stands in when the account is gone, or when two admins on the page share a name.

## Why

1. An admin who also cooks should see at once which of the two they are in.
2. A share of the limit works for $1 and for $1,000; a fixed amount would not.
3. Suspending and disabling delete nothing, and one press puts both back. The panel is already the second step that [the plan](../plans/11-instance-admin.md) asks for.

## Costs accepted

1. The overview reads the use of every household each time it opens. It is a few sums over indexed columns, for a page few people open.
2. A person who is disabled by mistake is signed out, and Undo does not sign them in again.
3. Suspending and undoing leave two entries in the log.
4. A quota set through the API in MB can show as a rounded GB. It is saved again only when someone changes the field.
5. Closing the panel before copying a new invite's link loses the link. The invite can be cancelled and made again.

## Differences from the drawings

1. "Signed in yesterday", not "Seen yesterday": the server keeps when someone signed in, not when they were last active.
2. The log says "deleted the household" also when its owner did it: the entry does not tell the two apart.
3. An invite's row says who made it, and signing in again offers a password.
4. The log names a target account by its email, which is what the log keeps, not by display name.
5. The storage check has a panel, since the drawings give its details no place.

## Not built

Telling an admin by email or push, hiding a row from "Worth a look", and when someone was last active.

## Not chosen

1. **Working out "close" in the browser.** The overview needs it on the server to choose the households, and two rules would drift.
2. **Opening a household by searching its name.** Two households can share one.
3. **Keeping the questions before suspending and disabling.** They repeated the sentence that now stands beside the button.
