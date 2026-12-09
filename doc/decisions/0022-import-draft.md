# 0022: An import keeps a draft that is a pure function of its snapshot

Date: 2026-12-08. Status: accepted.

## Context

Issue 133, steps 3, 4 and 6 of the import pipeline ([plan 03](../plans/03-import.md)): after the fetch, read the snapshot with the page reader, parse each ingredient line with the Kitchen parser, and keep the result on the import for a person to review. The snapshot is the raw page; the model fallback comes later and must be able to try again from the same snapshot.

## Decision

1. **The draft is derived and replaceable.** `ImportDraft.From(ExtractedRecipe)` is pure: it carries the page's title, lines, steps, notes, yield, times, image, author and source in their order and never rewords, merges, reorders or drops one. `DraftImport` reads the stored snapshot again every time it runs and replaces the stored draft, so a second delivery or a later re-run with a better reader gives the draft the snapshot gives, not a second one.
2. **A line the parser cannot read is kept, flagged.** `ParsedIngredientLine.IsParsed` is true when the parser found a food; a line with no food is `Unsure`, keeps only its text and has no quantity, unit, food or note. A line with a food and no amount ("Salt, to taste") is read, not unsure. A quantity whose numerator or denominator does not fit 64 bits cannot be handed to the recipe endpoints, so that line is unsure too. Quantities stay exact fractions or exact ranges; nothing is rounded or computed.
3. **Groups.** Structured data has no ingredient groups, so a draft has one unnamed ingredient group, or none when the page gave no ingredients. The group level is in the shape for issue 137. Step sections become named step groups.
4. **Nothing found fails; something found drafts.** A page whose extraction has no title, no ingredient and no step fails the import as `NothingReadable`; any one of the three gives a draft, and its completeness (name, two ingredients, a step, an image) says what is missing. A failed import keeps its snapshot and has no draft, so a later slice can try again from it. `MarkFailed` therefore applies to a queued, fetched or drafted import, drops any draft and keeps the snapshot columns.
5. **Decoding.** The snapshot keeps the charset the site named (`PageSnapshot.Charset`, a nullable column; snapshots kept earlier have none). `PageText.Decode` (domain, pure) chooses: a byte-order mark, else that charset, else a `meta` declaration in the first 1024 bytes, else UTF-8. An unknown name, or a `meta` that says UTF-16 in ASCII-compatible markup, reads as UTF-8; `iso-8859-1`, `latin1` and `us-ascii` read as windows-1252, as browsers do.
6. **Storage.** One `jsonb` column `Draft` on `Imports`, written and read like a recipe version snapshot ([ADR 0017](0017-recipe-versions-as-snapshots.md)): its own records in the Postgres data source, quantity parts as decimal strings, every member added later read as absent. Row-level security is the table's existing policy.
7. **Wire shape.** `GET .../imports/{importId}` returns `draft` when the state is drafted. Its lines have the members of `NewIngredientLine` (`text`, `quantity`, `quantityTo`, `unit`, `food`, `note`) plus `unsure`, so a reviewed draft can go to the create-recipe endpoint as it is. Times are seconds.
8. **Flow.** `FetchImport` cascades `DraftImport` only when it marks the import fetched. `DraftImport` does nothing for an import that is queued, failed or not in the household.

## Costs accepted

1. The draft's JSON is a stored format; a change needs a reader for old rows. The tolerant reader covers added members.
2. The page's `description` is not in the draft; the recipe has no place for it yet.
3. A page that is read twice is parsed twice; the work is small.
4. The import's state is polled, as for the fetch; nothing pushes it.

## Not chosen

1. **Storing the draft in recipe tables.** A draft is not a recipe until a person accepts it ([hard rule 3](../../CLAUDE.md#hard-rules)).
2. **Building the draft in the reader.** The reader does no parsing of lines and knows nothing of the Kitchen engine; the domain function keeps them apart and testable without HTML.
