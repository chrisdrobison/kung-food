# 0103: Likely duplicates in a cookbook: code compares the recipes, the member removes the extra ones

Date: 2026-12-17. Status: accepted.

## Context

Issue 383, the third slice of epic 28, after [ADR 0101](0101-sections-in-a-cookbook.md) (sections) and [ADR 0102](0102-suggested-sections.md) (suggested sections). A cookbook grows by adding, and the same dish arrives twice: saved from one page, or typed in again under a slightly different name. An import already decides whether a draft is a recipe the household has ([ADR 0028](0028-duplicate-imports.md)); this asks the same of the recipes already in one cookbook. Nothing changes until the member says so ([hard rule 3](../../CLAUDE.md#hard-rules)).

## Decision

1. **Code decides, not a model.** The comparison is `CookbookDuplicates.Find` (Domain, pure), built on `ContentSimilarity` and `SourceUrls` from the import check. It works with no model set up, costs nothing and answers the same each time. The thing being asked is cheap to decide by rule, as it was for imports, and the member can read the reason in words.
2. **Two recipes look alike** when the first of these holds, and the first one that holds is the pair's reason:
   1. `SameSource`: both have a source address and `SourceUrls.Canonical` is the same.
   2. `MatchingNames`: the title words (`ContentSimilarity.TitleWords`) are equal and not empty, whatever the foods.
   3. `SimilarContent`: the title words overlap (Jaccard) by at least `CookbookDuplicates.TitleThreshold = 0.5` and the foods by at least `ContentSimilarity.FoodThreshold = 0.7`, with at least 3 foods on each side.
3. **0.5 for titles, not the import's 0.8.** `ContentSimilarity.Compare` takes the title threshold; an import keeps 0.8 and its behaviour is unchanged. The member opened the sheet to look for duplicates, so a wrong line costs one glance, and the foods still have to overlap by 0.7. "Banana bread" and "Grandma's banana bread" (two words of three) pass; "Lemon cake" and "Lemon cake with poppy seed" (two of five) do not.
4. **Groups are connected components.** Recipes joined by such pairs, directly or through another, are one group of two or more. A group's reasons are those of the pairs inside it, each once, in the order `SameSource`, `MatchingNames`, `SimilarContent`. Recipes in a group are in the cookbook's order, and groups are in the order of their first recipe. Each recipe's word sets and canonical address are made once, then pairs are compared (at most 500 recipes in a cookbook).
5. **A query, `FindCookbookDuplicates`,** in `CookbooksHandlers`, for a cookbook of the caller's household (another household's, or one only shared with the caller's household, is `no-such-cookbook`). Fewer than 2 recipes answers empty and reads no recipe. It writes nothing and asks no model.
6. **Reading the recipes.** A new port method, `IRecipeRepository.ListFingerprintsOfAsync(householdId, recipeIds)`, projects the id, title, source address and foods of only the household's recipes among the ids, with no limit. `ListFingerprintsAsync` is not used: its 5,000 newest could miss a recipe of the cookbook.
7. **HTTP.** `GET .../cookbooks/{cookbookId}/duplicates`, answering `{groups: [{recipeIds, reasons}]}` with the reasons by name, or 401 and 404. It needs no new problem.
8. **Who.** Members of the household that has the cookbook. An editor of a shared cookbook does not find duplicates.
9. **On the page.** "Find duplicates" in the cookbook menu after "Suggest sections" and before "Change order", shown when the cookbook has 2 or more recipes, with or without a model. A sheet asks when it opens and lists each group with its reasons in words ("Saved from the same page", "Matching names", "Similar names and ingredients"), and each recipe as a link with when it was added and last cooked and a "Remove" button. Remove takes the recipe out of the cookbook with the call the page's own menu uses, with no confirmation; the recipe stays in the household's recipes. The sheet then compares again, so recipes that were alike only through the removed one go too. Closing the sheet forgets the answer, and an answer that arrives after it closed or reopened is ignored.
10. **Nothing is saved but a removal the member presses.** No answer, no "not a duplicate" mark.

## Costs accepted

1. The thresholds are judgement, not measured on a corpus. A false line costs a glance; a missed duplicate stays as it is. The constants are in one place.
2. Groups can chain: A looks like B and B like C, so A, B and C are one group though A and C alone would not be. The member sees every recipe and removes only what they choose.
3. A recipe whose lines have no food filled in never matches by content, as in [ADR 0028](0028-duplicate-imports.md); it can still match by name or source.
4. The sheet compares the cookbook when it opens and after each removal. A recipe someone adds in between is not shown until then.
5. Removing the last duplicate takes the recipe out of this cookbook only; the same dish in another cookbook is not looked at.

## Not built

Merging two recipes, deleting a recipe from the sheet, remembering that two recipes are not duplicates, comparing across cookbooks or the whole household, comparing photos, an editor of a shared cookbook finding duplicates, an MCP tool, undo, looking without being asked, and offline.

## Not chosen

1. **Embeddings and a merge,** as the plan says. The app has no embeddings, a cookbook is at most 500 recipes, and a rule that reads the same words the import reads is enough to start.
2. **A model to judge sameness.** It costs money, is slow, does not work without a model and answers differently each time; the member would have to trust a verdict that code can show as a reason.
3. **The import's 0.8 for titles.** It would miss "Grandma's banana bread" next to "Banana bread", which is what a member looking for duplicates wants to see.

Added later: see [ADR 0182](0182-a-shelf-of-covers-and-panels-for-a-cookbook.md): a group can be marked as different, which is remembered for the household.
