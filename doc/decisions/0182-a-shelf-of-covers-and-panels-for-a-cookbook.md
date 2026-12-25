# 0182: A shelf of covers, sections named in place, and panels for a cookbook

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 569, slice 13 of [the design upgrade](../plans/12-design-upgrade.md). Cookbooks were a grid of names with no picture, and every change to one went through a menu and a dialog. It changes [0041](0041-cookbooks.md), [0101](0101-sections-in-a-cookbook.md), [0102](0102-suggested-sections.md) and [0103](0103-likely-duplicates-in-a-cookbook.md) in part.

## Decision

1. **A cookbook is drawn as a book:** its name on a band of its colour, and a picture under it.
2. **Six colours, stored.** A new cookbook gets the one the household's cookbooks use least. Editing the cookbook changes it.
3. **The picture is one of its recipes:** the one a member chose, while it is in the cookbook; else the first with a photo that is ready; else the first, whose drawn cover shows. The server decides, in one rule for the shelf, the cookbook's page and a household that reads it.
4. **The choice is an id with no foreign key.** Taking the recipe out leaves it, so putting the recipe back brings the cover back.
5. **The shelf says who has it:** the names of the households that accepted the cookbook.
6. **A section is named where it stands.** Its name turns into a field; a new section is made once it has a name.
7. **Panels in place of dialogs** for adding recipes, one recipe (section, order, cover, taking it out), sharing, the name and colour, and suggested sections.
8. **Undo in place of a question** for removing a section and taking a recipe out, back to its place. Deleting a cookbook and ending a share still ask.
9. **"They are different" is remembered** as pairs of recipes, for the household and not for one cookbook. A group of up to 50 can be marked.
10. **A cookbook's cards are the recipe list's:** when each was last cooked and each person's last verdict. A household that reads a shared cookbook sees neither.
11. **The archive carries the colour and the chosen picture.**

## Why

1. A household knows its cookbooks by the food in them.
2. A colour worked out from the id would often give neighbours the same one.
3. A picture that follows the first photo needs no work from the member, and choosing is one press on the recipe.
4. A pair of recipes is the same or not wherever it stands, so one answer should hold in every cookbook.
5. Ending a share cannot be undone: the other household needs a new link.

## Costs accepted

1. Two cookbooks made at once can get the same colour.
2. A recipe put back by Undo counts as added now, by the person who pressed Undo.
3. A section put back by Undo has a new id. Undo reads the cookbook first and puts the recipe or section back in it as it is now, so a newer order is kept.
4. Undo of "They are different" forgets every pair in the group, also one marked before.
5. A pair stays marked when a recipe is edited to be like the other.
6. The page reads the household's list of cookbooks for its own cover and for who has it.

## Differences from the drawings

1. Sharing says Read, not Look, as the join page and the lists do, and does not say "cook from it": a shared recipe has no cook mode.
2. What a household may do is a choice in its row, which the drawing leaves out.
3. "Use as the cover" and "On the cover" are in the recipe's panel, and "They are different" in Find duplicates.
4. On a phone the rows show the verdicts, as the recipe list does.

## Not built

The cover on the public page and on the page of a shared cookbook; uploading a picture for a cover; adding a recipe straight into a section; the marked pairs in the archive, or a list of them.

## Not chosen

1. **A picture for a cover uploaded on its own.** It needs storage, a crop and its own quota for something the recipes already have.
2. **The cover as a mark on the recipe's place.** Taking the recipe out and putting it back would lose it.
3. **Remembering different recipes per cookbook.** The same question would come back in the next one.

Added later: the page of a shared cookbook draws the cover, see [0188](0188-a-shared-cookbook-in-the-apps-look.md).

Added later: the public page shows the book, see [0189](0189-the-public-page-in-the-apps-look.md).
