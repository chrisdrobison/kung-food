# 0068: The household an account works in is chosen on the device

Date: 2026-12-14. Status: accepted. Built by issue 287. Number 0068 was the next free one when this was written; another branch may also take it. Builds on [ADR 0014](0014-invitations.md) (a member of two households) and [ADR 0065](0065-household-scoping-without-row-level-security.md) (every request names its household).

## Context

Accepting an invitation makes an account a member of two households. The web app worked in the first one `GET /api/households` listed, which is ordered by id: arbitrary, and not changeable. Every API call already carries the household in its path and the server checks membership on each, so the server needs no change.

## Decision

1. **The choice is kept on the device, in the offline store.** It is the key `household` in `kung-food-offline`, which already belongs to one account: another account signing in, sign-out and a 401 clear it. The household's ids the device has seen are kept beside it (`households-seen`). Not on the account: it would need a column, a message and an endpoint, and would make two devices of one person follow each other, when a phone in the kitchen and a laptop at work may want different households.
2. **Picking when nothing is chosen, or the choice is gone.** The app reads the account's households and works in: a household the device has not seen before (someone who has just accepted an invitation lands there); else the chosen one; else, if the chosen one is no longer listed, the first listed. On a device that has seen nothing, a household the account joined (role Member) is preferred to one it owns, else the first listed. The fall-back says nothing: the account page names the household the app is in. Offline, the chosen household is used without asking. The list is read when the app opens and whenever `/account` opens, so a household joined or lost in between is noticed there.
3. **A switch keeps each household's data apart.** Everything kept on the device for use offline is keyed by household and stays, untouched, for when the person comes back: the recipe list (`recipes:<household>`), each recipe (`recipe:<household>:<id>`), the shopping list and its queue of changes (`shopping:<household>`, `shopping-queue:<household>`). What is held in memory is dropped on a switch: the shopping list, its queue and the version it heard of, the live connection (which reconnects to the new household) and what the account page shows. A replay of queued changes checks that the household it is sending to is the household the queue was kept for, and stops otherwise, so a change is never sent to another household's list. Kept per recipe, not per household, and so unaffected: the recipe view's scale and units, and cook mode's resume state (a recipe id is a GUID that exists in one household).
4. **The chooser is on `/account`,** in "Your household", shown only to someone in more than one household. A select named "Switch household"; the page announces the new household. Nothing else changes for a member of one.
5. **Not built.** Creating a second household, leaving one, and a chooser anywhere but `/account`. Two tabs of the app on one device each hold their own household until reloaded; a reload takes the chosen one.

## Costs accepted

1. Which household a person lands in on a new device is a rule, not their wish, until they choose.
2. Data kept for a household the account left stays on the device until sign-out.
3. Landing in the household just joined also moves someone who had chosen another, once, on the next read of the list.

## Not chosen

1. **Keeping the choice on the account.** See decision 1.
2. **Clearing offline data on a switch.** It would lose a queue of changes that has not yet reached its household.
3. **A joined-at time on the server to find the newest household.** The device already knows which households it has seen.
