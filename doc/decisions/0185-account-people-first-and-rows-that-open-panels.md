# 0185: Account is people first, then rows that open panels

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 577, the eighteenth slice of [the design upgrade](../plans/12-design-upgrade.md). The account page was one long column of sections of equal weight, most of them used rarely, with forms in dialogs and actions in "…" menus. It changes [0058](0058-eaters-in-the-web-app.md) and [0089](0089-account-and-import-in-rows.md) in the web app only.

## Decision

1. **The people you cook for come first and largest**, each with their colour and what they do not eat in words.
2. **The rest is rows** in "Your home" and "You", each a name and its value. A row that changes something opens a side panel; the person opens one too.
3. **One panel** for the whole page, beside it from 1280 px. Its content changes; the panel does not.
4. **The page reads what its rows say** and keeps it, with the token just made. Switching household reads it again, and a late answer for the household before is dropped. An archive being brought in keeps running with its panel closed.
5. **A name saves as it is left**: Enter, leaving the field, or closing the panel.
6. **Changes to one person go one after another**, each built from the newest answer. So do a household's rename and owner changes.
7. **An app is named by the address it proved**: Claude, ChatGPT, else the address. Never by the name it gives itself.
8. **A form stands in its panel**, with its Cancel and Save at the foot. Dialogs ask yes or no, except the two that delete the account or the household: they ask for the email or the name typed, and may ask to sign in again.

## Why

1. Who you cook for changes what the rest of the app says; a theme picker does not.
2. A value in the row answers most visits without opening anything.
3. The foods call replaces the whole list, so two changes sent together would lose one.
4. An app can call itself "Claude"; it cannot prove another's address.

## Differs from the drawings on purpose

1. A phone has the same order as a desktop: people, Your home, You. The phone drawing puts You first; one order is easier to learn and to read aloud.

## Costs accepted

1. The page asks for connections, tokens, usage and storage on every visit, though nobody may look.
2. A name typed and then lost to a household switch from elsewhere is not saved.
3. Removing a person, ending a connection and revoking a token have no Undo, so they ask.

## Not built

Changing your own display name; adding, naming or removing a passkey (only their number is known).

## Not chosen

1. **A panel for each row.** Moving between two would close one and open another, and the page would jump.
2. **Rows that open pages.** The page is short enough to stay on, and the person is compared with the others.
