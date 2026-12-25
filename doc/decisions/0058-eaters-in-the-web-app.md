# 0058: Eaters in the web app

Date: 2026-12-11. Status: accepted.

## Context

Issue 221. The API could already list, add, rename and remove eaters, but the web app only read them, so a household had only its members as eaters and a child (an eater with no login) could not be added, picked on a cook or given foods they do not eat. This slice adds the section "People who eat here" to `/account`, directly above "Foods someone does not eat". It is web app only; no backend behaviour changes.

## What the API does (read from the code, and what the screen relies on)

1. **Add** (`POST .../eaters`): the name is trimmed; empty or whitespace is refused as `eater-name-missing` (400), more than 100 characters (`EaterRules.NameMaxLength`, counted as UTF-16 units like the browser's string length) as `eater-name-too-long` (400). Names are not unique: two eaters may share a name, or a member's. There is no limit on how many eaters a household has. The new eater has no account, and dietary flags are accepted and kept.
2. **Rename** (`PUT .../eaters/{id}`): the same name rules for an eater with no login. For a member the name is their display name and any other name is refused as `eater-is-a-member` (409). The call replaces the dietary flags with what it is given, so the app sends back the flags the eater already has. The eater's foods are kept.
3. **Remove** (`DELETE .../eaters/{id}`): refused for a member (409). For an eater with no login it deletes the `Eaters` row, and the foods they do not eat go with it (cascade). It touches nothing else: cook log verdicts keep the eater's id and the name they had (no foreign key, so a recorded verdict still reads "Robin: Refused" on the recipe and in the cook's history, and can be sent again unchanged when a cook is edited), planned meals keep the id in their list of eaters and the week read leaves out anyone no longer in the household, and Suggest meals ignores the verdicts of anyone no longer in the household. The ids are never reused, so nothing is wrongly shown for a later eater.
4. **Members** are listed without being added, with their account id as the eater id, and their name follows their account's display name. The app has no screen that changes a display name, so it offers no way to rename a member and says nothing about where a name is changed.

## Decision

1. **One list, one owner.** `useEaters()` (`features/household/useEaters.ts`) holds the household's eaters and the load failure; `AccountPage` creates it once and gives it to both sections. An add, rename, remove or a change to someone's foods updates that one list, so the two sections cannot drift. A change keeps the server's order (members first, then the others by name) without asking again. A 404 after a change reloads the list. (Added later: see [0089](0089-account-and-import-in-rows.md): the people are rows under "People who eat here", with a menu for Foods, Rename and Remove; Add someone opens a one-line form.)
2. **Add.** A name field and an Add button. The name is trimmed and checked on the device with the server's rules and words (`eaterNames.ts` holds the limit once, 100, and the two sentences), so a refusal never costs a request; an answer from the server is shown in the section as "Could not change who eats here". After an add the field is cleared and focused, and a hidden status line says "Robin was added."
3. **Rename** only for an eater with no login, in place, with Save and Cancel; Escape cancels; the same name, or the name typed with spaces round it, is not sent; an empty name is explained next to the field and not sent. A refusal keeps the field open with what was typed.
4. **Remove** only for an eater with no login, after a question that says what goes and what stays, from item 3 above: "Robin will no longer be listed here, on the cook form or on planned meals, and the foods Robin does not eat are deleted. What Robin said about recipes stays in the cook log under Robin's name, but no longer counts when meals are suggested. This cannot be undone: adding Robin again starts a new person, without any of this." Focus goes to the add field afterwards.
5. **Marks.** A member is marked "Signs in"; an eater with no login is not marked, and is the only one offered Rename and Remove. Every control names the person in its accessible name.
6. **Online only.** Changes need a connection; offline the list shows if it can be read and the section says "Changing who eats here needs a connection." as the foods section does.
7. **Elsewhere.** The cook form reads the eaters each time it opens and the week plan reads them with each week it loads, so an added or removed eater shows there without any change. Nothing is cached for this.

## Costs accepted

1. Removing an eater leaves their old verdicts on recipes, under their name, and ids in planned meals' lists that the week read hides. That is the API's behaviour; the question says it in words. A tidy removal of both would be a backend decision of its own.
2. Two eaters may have the same name; the screen does not stop it, so a household can confuse itself.
3. A member cannot be renamed or removed here, and nothing in the app changes a display name.
4. The list is read when the page opens; another member's change shows after the page is read again.
5. Dietary flags exist on `Eater` and are kept and sent back on a rename, but nothing shows or edits them, and nothing in the planner uses them.

## Not built

Diet labels (flags) on screen, an age or portion size for an eater, turning an eater into a member (inviting the child later), live updates between members, undoing a removal.

Added later: see [0187](0187-account-people-first-and-rows-that-open-panels.md): the account page shows people first, and the rest in rows that open one side panel.
