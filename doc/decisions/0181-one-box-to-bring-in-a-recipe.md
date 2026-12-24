# 0181: One box to bring in a recipe

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 567, the twelfth slice of [the design upgrade](../plans/12-design-upgrade.md). The import page made the member say what they had (address, text, file or Drive) before giving it, the list of unfinished imports did not say what was waiting, and choosing among a file's recipes was a page of its own. It changes [0032](0032-several-recipes-in-one-document.md), [0089](0089-account-and-import-in-rows.md), [0100](0100-importing-the-page-open-in-the-browser.md) and [0124](0124-sharing-to-the-installed-app.md) in part.

## Decision

1. **One box.** It takes a link or a whole recipe typed or pasted, and a file chosen, taken or dropped. The page reads what it holds: one web address (with or without `https://`), one that starts like an address and is none, else text. Every refusal the page can make is at the box, before anything is sent.
2. **Google Drive is a button** that opens the picker at once.
3. **Not saved yet** is one row for each import: what it is, its name, what waits, one button and a bin. "Paste it" keeps text already in the box. At most one filled button is on the page; while the choice panel is open it is the panel's.
4. **What waits comes from the server.** The list gives the file name, the lines to check (unsure, doubted or suggested by AI, each once), the recipes found and how many are not chosen yet. The number found is a new column, `FoundCount`, empty for older imports.
5. **Several recipes are chosen in a side panel** over the page, all ticked. A waiting import's own address opens the page with the panel.
6. **The bookmark has a panel**, opened from the foot of the page, and is named "Send to Kung Food". The script is unchanged.

## Why

1. The box can tell a link from a recipe; the member should not have to say which.
2. The list is where a member comes back to, so it says what is left to do.
3. Choosing is a short step on the way to checking, not a place.

## Costs accepted

1. A line of one word with a dot and a letters-only ending, such as `soup.txt`, is taken for an address.
2. Google's picker script is loaded when the page opens, where Drive is offered.
3. An import from before this change says "Several recipes in it" with no number.
4. Bookmarks installed earlier keep their old name.

## Differs from the drawings

1. A refused page says "That site didn't give us the page.": the app does not know why a site refused.
2. One filled button only: a row's button is filled only while the box is empty, no panel is open and there is no "Take a photo". While the choice panel is open, the box's buttons are secondary too.
3. Step 3 of the browser button is "Press the bookmark, then Get the recipe."
4. The bin still asks before discarding.
5. A chosen file is shown in the box, in place of the field.

## Not built

Sharing a file or photo to the app; several files at once, except from Drive; pasting a picture; taking a recipe's address along with pasted text.

## Not chosen

1. **Keeping the source switch.** It asks what the box can see.
2. **A page for choosing recipes.** It takes the member away from the list they return to.
3. **Counting lines to check in the web app.** The list would have to carry every draft.
