# 0188: A shared cookbook in the app's look, with marks on its cards

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 587, item 14 of [the design upgrade](../plans/12-design-upgrade.md). Another household's cookbook looked unlike the household's own: a list with no cover, its own dialogs, and nothing on a card about what was new, said or unsafe to eat. It changes [0094](0094-sharing-a-cookbook-with-a-household.md), [0095](0095-editing-a-shared-cookbook.md), [0096](0096-saving-a-copy-of-a-shared-recipe.md), [0098](0098-comments-on-a-shared-recipe.md), [0099](0099-activity-of-a-shared-cookbook.md) and [0182](0182-a-shelf-of-covers-and-panels-for-a-cookbook.md) in part.

## Decision

1. **The page is the cookbook page.** The same header with the book in its colour and its cover, the same sections and cards.
2. **The server marks each recipe for the reader:** new, how many comments, who here does not eat what, and the household's newest copy. It takes a fixed number of queries for the cookbook.
3. **New** is an "added" entry of the activity that is new for the person. Reading the cookbook marks nothing as seen.
4. **Warnings count the recipe's own lines,** with the reader's eaters, as the shared recipe does.
5. **One press saves a copy** from a card and stays on the page. The button becomes a tick that opens the copy; a press in its first 600 ms is ignored, so a double tap does not leave the page. The editor's panel does the same. A toast says the copy does not follow later changes.
6. **An editor gets the recipe's panel** in place of the save button: edit, save, section, order and taking it out. Taking out asks first, because an editor cannot add a recipe back.
7. **A recipe's comments are in a side panel** on a shared recipe. What is typed stays while the panel is closed.
8. **Activity is called What's new** everywhere, and an entry about a comment on a shared recipe opens its comments.
9. **Days are said as words:** Today, Yesterday, a weekday within the last six days, else the date, by the reader's local day.
10. **Joining asks which household** when the account has more than one, and works in that household afterwards. Pressing again after an answer that was lost works: the household that used a link gets the cookbook again by it.

## Why

1. A cookbook is the same thing whoever has it.
2. The reader should see what matters before opening a recipe.
3. The foods of a linked recipe would name what a recipe that is not shared holds.
4. Saving is what a reader does most, and it loses nothing.
5. A cookbook added to the wrong household needs a new link.

## Costs accepted

1. "New" stays on the cards until the page is read again after What's new was opened.
2. A save whose answer is lost may have been made, and pressing again before the page has read the cookbook again makes a second copy.
3. The shared cookbook's answer reads the activity, the comment counts, the eaters and the copies.
4. New covers the newest 50 entries, as What's new does: after more than that, a recipe added earlier has no New.
5. After an editor changes the order or takes a recipe out, the page reads the cookbook again for its cover, which the server decides.

## Differences from the drawings

1. On the recipe the warnings are the full sentences.
2. A person's own comments show their household, not "You".
3. Comment counts are on a phone too.
4. "No section" stays a choice in the editor's panel.
5. Taking a recipe out asks.
6. What's new names the household of each entry.

## Not built

Warnings for the foods of linked recipes on a shared recipe; "New" on a card changing while the page is open.

## Not chosen

1. **Marking a recipe seen when its card is shown.** What's new is where a person reads what happened, and two marks would disagree.
2. **Undo in place of the question for taking out.** Only the household that has the cookbook can put a recipe in.
