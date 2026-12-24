# 0028: An import is checked against the library and the member is told

Date: 2026-12-09. Status: accepted.

## Context

Issue 140, step 7 of [plan 03](../plans/03-import.md): importing a recipe the household already has should say so, and leave the choice to the member. The household's recipes keep the page they came from in their provenance ([ADR 0024](0024-saving-an-import-with-provenance.md)); an import keeps its draft as one JSON document ([ADR 0022](0022-import-draft.md)). AI proposes and people approve ([hard rule 3](../../CLAUDE.md)), so the check is deterministic and only informs.

## Decision

1. **Where it runs.** At the end of `DraftImport`, after the deterministic reading and the model fallback ([ADR 0025](0025-model-fallback-for-imports.md)). `DuplicateCheck.Find` (domain, pure) takes the draft, the import's requested and final addresses and the household's recipe fingerprints, and returns at most 5 `ImportDuplicate(recipeId, title, reason)`. The import still ends drafted; a duplicate never blocks, fails or delays it. Running `DraftImport` again recomputes it against the library as it is then.
2. **Stored on the draft, not in a new column.** The duplicates are part of the draft's JSON (`Duplicates`, read as empty when absent), so they are written in the same update as the draft, a rerun replaces both, and no migration is needed. The brief suggested a column on the import; a column would have had to be cleared with the draft by every transition that clears it (failed, recipe deleted), which the JSON gets for free. The list is a snapshot: a listed recipe may be removed afterwards (deleting a recipe removes it), and the web link then leads to the normal "Recipe not found" page.
3. **Same source.** The canonical form (`SourceUrls.Canonical`): `http` and `https` count as one; scheme and host lower case; a leading `www.` dropped; the fragment dropped; the default port dropped; trailing slashes on the path dropped; the path's case kept; query parameters named `utm_*`, `fbclid`, `gclid`, `mc_cid`, `mc_eid`, `igshid` or `ref` dropped (names compared without case) and the rest sorted. Both the address the member gave and the final address after redirects are compared with each recipe's `Provenance.SourceUrl` (which is the final address of the import that made it). A recipe or import with no source address is skipped, so imports of pasted text can reuse the check.
4. **Canonical forms are computed in memory, not stored.** A stored canonical column would need a back-fill that SQL cannot do exactly (query sorting, tracking names) and would freeze today's rules into rows. The cost is reading each recipe's source address, one short string, per check. If the rules change, nothing needs migrating.
5. **Similar content.** Two recipes are the same dish when both hold:
   - the title words, normalised (lower case, diacritics folded, apostrophes dropped, other punctuation to spaces, whitespace collapsed, the words `recipe`, `the`, `best`, `easy`, `a` and `an` dropped), are equal or have a Jaccard overlap of at least `TitleThreshold = 0.8`; and
   - the sets of foods of the ingredient lines (the parsed `Food`, normalised the same way, each word folded to its singular: `ies` to `y`, `oes`, `ches`, `shes`, `xes`, `sses` lose `es`, other words lose a final `s` except `ss` and `us`; lines with no food ignored) have a Jaccard overlap of at least `FoodThreshold = 0.7`, with at least `MinimumFoods = 3` foods on each side.
   No model and no quantity is used. The thresholds are named constants in `ContentSimilarity`. 0.8 for titles lets one extra or missing word through in titles of five or more words and none in shorter ones. 0.7 for foods lets one food differ among five or six, so "add salt" or "leave out the vanilla" still matches while a different dish with the same pantry staples (flour, milk, eggs) does not. Three foods is the least a set can say anything with. Near misses on both sides are table-driven specs: the same title with different ingredients, and the same ingredients under a different dish name, are not duplicates. (Added later: see [0103](0103-likely-duplicates-in-a-cookbook.md): the same comparison, with a title threshold of 0.5, finds duplicates inside a cookbook.)
6. **Order and cap.** Same source first, then by food overlap, then title overlap, then title, then id; the first 5 are kept. A recipe that matches both ways is reported once, as same source.
7. **Reading the library.** `IRecipeRepository.ListFingerprintsAsync(householdId, limit)` is a projection (id, title, provenance address, the food of each line), scoped to the household and under its row-level-security transaction ([ADR 0013](0013-row-level-security.md)); it loads no aggregate. It reads the newest 5,000 recipes (`DuplicateCheck.RecipesCompared`). A household with more has its oldest recipes unchecked; at about ten ingredient lines each, 5,000 recipes are some 50,000 short strings, read once per import and never in a request that waits on it, because `DraftImport` is a background message. A smarter index waits until a household needs it.
8. **API and web.** `ImportDetail.duplicates` is an array (empty when none or when the import is not drafted) of `{recipeId, title, reason}` with the reason `SameSource` or `SimilarContent`. There is no endpoint and no flag to confirm a duplicate: saving anyway is the ordinary `POST recipes` with the `importId`. The review screen shows a notice above the editor, before the AI notice when both apply, that says "You already have this recipe from the same page" or "This looks like a recipe you already have", lists each existing recipe as a link with its reason in words, and names the three choices: open one, keep reviewing and save anyway, or cancel. It is also in the screen's live announcement when the draft appears. (Added later: see [0089](0089-account-and-import-in-rows.md): the notice no longer says "You can still save this one.".)

## Costs accepted

1. A household with over 5,000 recipes is not checked against its oldest ones.
2. The thresholds are judgement, not measured on a corpus. A false report costs the member one glance at a notice; a missed one costs a duplicate they can delete. If a corpus shows otherwise, the constants change in one place and the tables with them.
3. The duplicate list is a snapshot of drafting time.
4. A recipe's foods are what the member saved, so a recipe whose lines have no food boxes filled in never matches by content (it can still match by source).

## Not chosen

1. **A column or a table of duplicates.** See item 2.
2. **A server-side confirmation to save a duplicate.** The member is told; the review screen is the confirmation.
3. **The image perceptual hash of the plan's step 7.** Recipes keep no images yet (issue 142), so there is nothing to hash.
4. **A model to judge sameness.** Slow, costs money, and the decision is cheap to make by rule.

Added later: see [ADR 0184](0184-check-an-import-with-its-photo-and-source.md). The notice of item 8 is plain lines in new words.
