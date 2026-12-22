# 0035: Yield, times and notes are recipe content, and servings scale the recipe by an exact factor

Date: 2026-12-09. Status: accepted.

## Context

Issue 172. A page gives how many a recipe serves, how long it takes and notes from its author. [ADR 0024](0024-saving-an-import-with-provenance.md) saved an import without them and the review screen said "not saved yet". A cook also wants to say "I need 9 servings" and not work out the factor. The project's rules hold: stored quantities are exact, rounding is for display, and the Kitchen engine is the authority for quantity maths.

## Decision

1. **Yield.** `amount` (an exact rational above 0 and at most 100,000, optional), `amountTo` (optional, only with an amount, above it) and `unit` (words, at most 60 characters). At least one of amount and unit is present. A yield of words only ("one 9-inch pie") cannot drive scaling. Scaling by servings uses `amount`, the low end of a range.
2. **Times.** `prepMinutes`, `cookMinutes` and `totalMinutes`, each a whole number from 1 to 10080 (one week), all optional. An import's seconds are rounded up to whole minutes; a time over a week is left out of the draft. When the total is absent and prep and cook are both present, the view shows their sum labelled "Total". The sum is never stored.
3. **Notes.** At most 20 plain-text notes, each at most 2000 characters after trimming; empty ones are dropped. They are shown as text, never as markup.
4. **Aggregate content.** All of these live on `Recipe` and are checked in the aggregate (`RecipeRules`) with typed errors. They are in every version snapshot, in the readable history (`YieldChanged`, `PrepTimeChanged`, `CookTimeChanged`, `TotalTimeChanged`, `NoteAdded`, `NoteRemoved`, `NoteChanged`, and `Notes` as a part that can be reordered) and in restore. A snapshot saved before this change has none of the members and reads as absent. The columns are added by one migration; `Recipes` already has forced row-level security, so no policy changes.
5. **Reading a yield from words is code, not a model** (`YieldReader`, Domain). The rule: drop a leading label (`yield`, `serves`, `servings`, `makes`) and read an amount only when digits or a vulgar fraction come first, with `1 1/2`, `1/2`, `1½`, `2.5`, and a range written `4-6`, `4 – 6` or `4 to 6`. What follows is the unit words, and a bare amount after `serves` or `servings` gets the unit "servings". Anything else keeps the whole text as words with no amount. A reading is refused (words kept) when the amount is not above 0 or above the limit, a range is not rising, the unit would be longer than 60 characters, or what follows the amount looks like a size or a second quantity: it starts with `-`, `(` or a digit, its first word is a size word (`inch`, `cm`, `x`, `by`), or digits remain outside brackets.
6. **Where the rule is wrong.** It reads the first amount only, and a unit with a second number in it ("Serves 4 adults and 2 children") is refused and kept as words. "2 dozen" is 2 "dozen" and is scaled as 2, not as 24. "Makes 1 (9-inch) pie" and "1 9-inch pie" stay words, so such a recipe offers the factor choices only. A number written out ("six servings") stays words. "Serves 6 to 8 people" reads as 6 to 8 "people", which is right, but "Serves 6 or 8" stays words. "1 cup" read as a yield becomes the yield 1 "cup", which is what the page said. The member sees the result beside the page's own words in the review and can correct it.
7. **Kitchen, both languages.** `ServingsScale.Factor(baseAmount, wanted)` gives the exact factor `wanted / base` and refuses a zero or negative base or wanted amount. `ServingsScale.Scale(amount, amountTo, factor)` scales a yield. The shared golden fixtures in `src/fixtures/kitchen/servings/` came first and both engines pass them. A yield amount is shown as a count: to the nearest half, halves up, never zero for a nonzero amount.
8. **Wire.** `RecipeDetail`, `NewRecipe` and `ChangedRecipe` gain optional `yield {amount, amountTo, unit}`, `prepMinutes`, `cookMinutes`, `totalMinutes` and `notes`. A change that leaves one out removes it (the update replaces the recipe). `ImportDraftDetail` keeps the page's own `yield` text and gains the structured `parsedYield` and `prepMinutes`, `cookMinutes`, `totalMinutes` in whole minutes; its notes are the page's notes.
9. **Import.** The review editor is prefilled from the structured yield, the times and the notes. Nothing the member does not save is kept, and an import without them saves as before.
10. **View.** A facts row near the title (a description list: yield, prep, cook, total, only those present). In the ingredient panel, when the yield has an amount, a "Servings" stepper (a labelled number field with − and + buttons, a minimum of 1, whole steps, 44 px targets) beside the factor choices. Choosing a factor sets the servings shown; setting servings selects the matching factor choice or, when none matches, selects none and says the exact factor in words. (Added later: see [0086](0086-ingredients-first-and-one-line-editor.md): the words are said only when there is no servings field; the field shows the scale otherwise.) The label follows the yield's unit ("Servings", "Cookies", "Makes" when there is no unit). (Added later: with no unit it is "Servings", the word most people know.) The scaled yield in the facts row follows the factor. (Added later: see [0160](0160-one-scale-and-units-row.md): the facts show only a yield the servings field cannot, and the factors are in a menu.) The scale is kept per recipe on the device, as before, and any factor above 0 that was kept is read back. It works offline from the saved copy.
11. **Editor.** A "Yield and times" group and a "Notes" list (add, edit, remove, move up and down by buttons). Amount fields take what an ingredient quantity field takes, with the same typed errors. (Added later: see [0086](0086-ingredients-first-and-one-line-editor.md): the group has no heading and the fields are named Makes, Up to, What it makes, Prep, Cook and Total. Later, Makes became Servings and What it makes became Unit.)

## Costs accepted

1. The yield reader is wrong in the cases of item 6, and the review is where it is caught.
2. A total of prep plus cook can differ from what the cook would call the total (resting time); it is shown only when the recipe gives no total.
3. A factor typed through the servings field can be any fraction (`10/7`), so the amounts it gives can be awkward ("1 3/7 cups" is shown rounded); the exact factor is shown in words.
4. Scaling by servings uses the low end of a range.

## Not chosen

1. **A model to read the yield.** The rule is small, testable and never invents an amount; a model could not be checked against the page.
2. **Storing the summed total.** It would go stale when prep or cook changed.
3. **Markdown in notes.** Plain text cannot carry markup into the page.
4. **Scaling the amounts of a yield with no amount.** There is nothing exact to divide by.
