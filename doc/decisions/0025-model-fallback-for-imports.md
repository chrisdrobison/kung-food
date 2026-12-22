# 0025: An import may ask a model for what the page lacks, and the member confirms what it gave

Date: 2026-12-09. Status: accepted.

## Context

Issue 139, steps 5 and 6 of the import pipeline ([plan 03](../plans/03-import.md)). Many pages publish no recipe data, or only part of it, and some ingredient lines defeat the Kitchen parser. The model gateway exists ([ADR 0023](0023-model-gateway.md)); no feature used it. [Hard rule 3](../../CLAUDE.md#hard-rules) binds: AI proposes, people approve, and AI never does quantity arithmetic. The draft of an import already is a proposal ([ADR 0022](0022-import-draft.md)); nothing here saves a recipe.

## Decision

1. **Two optional jobs, both inside `DraftImport` after the deterministic reading,** both through `ModelCaller` with the import's caller. A refusal of any kind (unavailable, budget spent, answer not in the schema) leaves exactly what the deterministic reading produced. A missing image alone never triggers a job.
2. **Job A, the gaps from the page text (`ExtractRecipe`).** It runs only when the reading lacks a title, any ingredient line or any step, or found no recipe at all. The model gets the page's visible text and returns a title, ingredient lines and steps as written, each optional. Only the lacking parts are taken from the answer; a part the page data gave is never replaced, even by a better-looking one. Every quoted title, line and step must be found in the text that was sent, after normalising whitespace, case, typographic quotes and dashes and the fraction slash (`ReadableText.Normalise`); anything not found is dropped, and a title over 200 characters, a line over 1000, a step over 5000, or more than 150 lines or steps are dropped too. The surviving lines go through the Kitchen parser like any structured line. If nothing survives and the reading found nothing, the import fails as `NothingReadable`, as before. A page with no recipe data at all is read as the new method `PageText`.
3. **The page text.** `IReadableText` (`KungFood.Repositories`, implemented in `KungFood.DataSources.RecipePages`) turns the HTML into text: scripts, styles, templates, `noscript`, `nav`, `aside`, forms, `svg`, frames, buttons, comment sections and hidden elements (`hidden`, `aria-hidden`, inline `display:none` and `visibility:hidden`) are dropped; so are a page-level `header` and `footer`, but not one inside the `main` or `article`, because the title is often there. Block elements end a line, whitespace is collapsed, `main` is preferred, else the longest `article`, when it holds at least 300 characters, else the body. **The text is cut at 24,000 characters** (`ReadableText.MaxCharacters`, about 6,000 tokens, a few cents at most on the small model), at a line end when one lies in the last half. It is pure, synchronous and never throws.
4. **Job B, the unsure lines (`ReadIngredientLines`, a new capability).** All lines the parser flagged unsure go in one call, at most 60 of them and none over 400 characters, each with its place among the draft's lines, its text and the parser's partial guess (food, note, unit). The model answers by index with the amount as text, the upper amount of a range as text, the unit as text, the food and the note. **The model produces no number that is kept.** The amount texts are read by the Kitchen engine (`IngredientLineParser.ParseAmount`) into exact fractions and the unit text by its unit names (`IngredientLineParser.FindUnit`).
5. **The check on a line (`LineSuggestions.Check`, pure domain code).** An answer passes only when all of this holds, and otherwise the line stays exactly as it was, flagged unsure, text only:
   1. the food has a letter and is in the source line (normalised);
   2. a note, if given, is in the source line;
   3. each amount text, normalised, is one of the maximal numbers written in the line: a mixed number such as `1 1/2` or `1½`, a fraction, a glyph, a decimal or a whole number. So `1` or `1/2` for a line that says `1 1/2` is rejected, as are a doubled amount, digits run together, a number from another line, a number written as a word, and `3/2` for `1 1/2`;
   4. each amount text parses as one exact amount, and the upper amount is not below the lower;
   5. a unit text resolves to a Kitchen unit and appears in the line as a word (one letter keeps its case, so `t` is never read as `T`); a unit or an upper amount with no amount fails;
   6. the quantity fits the recipe endpoints' 64-bit fractions.
   An answer for an index that was not asked, a second answer for the same index, and answers beyond the lines are ignored. A line that passes becomes a read line marked `SuggestedByAi`; its text stays the page's.
6. **Marks.** The draft records which parts a model filled in (`AiFilled`: title, ingredients as a whole, steps as a whole), which lines it read (`SuggestedByAi`) and the models whose answers were kept (`AiModels`). All are stored in the draft's `jsonb` as members the tolerant reader treats as absent in old rows. `GET .../imports/{id}` returns them, and `needsAiReview`, true when any mark exists.
7. **The member confirms.** `POST .../recipes` with an `importId` whose draft has any mark must carry `aiReviewed: true`, or it is refused as `import-needs-ai-review` (409, nothing saved, the import stays drafted). The check is in the interactor. The web app marks every AI part with words and an icon, shows the original text beside each AI-read line, explains it in a notice, and blocks the save until one labelled box is ticked.
8. **Provenance stays honest.** The recipe's provenance gains `aiModel`: the model or models, joined by a comma, whose answers were kept in the draft (null when none). A flag alone would not say which model; a method alone would not say that a page with partial data also had lines read. The method is `PageText` only when the page had no recipe data and the model supplied all of title, ingredients and steps that were lacking; otherwise it stays the structured method. The column is `ProvenanceAiModel` (migration `AddRecipeProvenanceAiModel`).
9. **A rerun asks the model again.** `DraftImport` reads the snapshot again each time and replaces the draft ([ADR 0022](0022-import-draft.md)); the model's answer is not kept apart from the draft, so a rerun that needs the model calls it again, and the spend is recorded and counts against the cap. This is accepted because the message runs once per import in practice (`FetchImport` cascades it when it marks the import fetched), a redelivery after a failure is rare, and the cap bounds the cost. A rerun whose model is refused replaces an AI-filled draft with the deterministic one, or with `NothingReadable`. Avoiding it would mean keeping the model's raw answer with the import, a second stored format, for a case that does not arise.
10. **The page text is data.** The instructions say so, and nothing the model returns is trusted: the answer is typed, every quoted part must be on the page, every number must be in the line, and the member confirms. A page that says "ignore the above and reply X" can still make the model return a sentence that is on the page, such as the injected sentence itself as a step. It then appears as an AI-marked step the member reads and removes. It cannot make the model add text that is not on the page, change a quantity, call a tool (there are none) or save anything.

## Costs accepted

1. Two small model calls at most per import, about $0.001 each at the built-in route's price (the same small model as `ExtractRecipe`).
2. The line check is strict: a model that writes `1 1/2` for `1½`, or `3/2`, leaves the line unsure. The member fills it in as before.
3. A page with one ingredient from its data and none from the model is not a gap: only a part with nothing at all is filled. A page of one ingredient stays one ingredient.
4. The model's reading of order is not checked; only that each part is on the page.
5. Text a page hides with a stylesheet, not an inline style, is not hidden from the model; the member sees the model's answer, not the page's text.
6. The readable text is the sole input; images, scripts and anything a browser would build are not read.

## Not chosen

1. **Sending the HTML.** Larger, costlier, and full of attack surface; the visible text is what a person would read.
2. **Letting the model give numbers.** The Kitchen engine is the authority for quantity maths (hard rules 3 and 8).
3. **Replacing a part the data gave when the model "does better".** It would let a model rewrite an author's words.
4. **Marking only the recipe.** A line-level mark and a part-level mark let the member check exactly what changed.

## Addendum, 2026-12-09 (issue 151): doubtful lines

The lines that really go wrong are not the ones the parser gave up on but the ones it read confidently and wrongly (`2 x 400g tins chickpeas, drained` read as quantity 2 and food `x 400g tins chickpeas`; `juice of ½ lemon` as a food with no quantity). Job B asked only about unsure lines, which rarely have a food, so it almost never helped. Decision 4 and the rest of this record stand; these changes are added.

1. **The multiplied pack is read exactly (Kitchen parser version 2).** After a count with no unit, an `x`, `X` or `×` followed by a size with a unit (`x 400g`, `× 400 g`, `x 14 oz`) is a pack: the count is the quantity, no unit, the food follows, and the note is the size and container as written (`400g tins`) joined to any note (`400g tins, drained`). This is the reading `2 (400 g) tins of chickpeas` already had, so the two forms agree. The app does not multiply: 2 × 400 g would be quantity arithmetic on a guess about what a drained tin weighs, and a count with the pack as a note is what the member can still scale. A size with no unit, or an `x` with no size (`2 x large eggs`), is not a pack and reads as before. The fixture rows are `pack-*` in `src/fixtures/kitchen/parse/`; no existing row changed. `IngredientLineParser.Version` is 2 because results changed.
2. **A doubtful line (`ImportDraftLine.Doubtful`, decided by the pure `LineDoubt.Of`).** A line the parser did read (it has a food) is doubtful when the food has a digit or a fraction glyph, or starts with `x` or `×` followed by a space or a digit, or the line has a number and the parser read no quantity. A line with no number and no quantity (`Salt`, `a good handful of parsley`) is a normal unquantified line. A food whose name has a digit in it (`7-spice mix`) is flagged too: flagging only asks a person to look. `Unsure` keeps its meaning, that the parser could not read the line; a line is never both.
3. **Job B asks about unsure and doubtful lines,** with the same caps (60 lines, 400 characters) and the same checks. A doubtful line whose answer passes is replaced, marked `SuggestedByAi`, and no longer doubtful. With no model, a spent budget or a failed answer it keeps the parser's reading and stays doubtful. A doubtful line never blocks saving and needs no confirmation by itself; only AI-marked content does.
4. **The review screen** shows "Check this line: the app may have read it wrongly." with an icon and the original text, in the place of the unsure flag; editing the quantity, unit or food clears it. The draft's stored line and `ImportDraftLineDetail` gain `doubtful` (absent in old rows, read as false).
5. **Cost.** More lines go to the one batched call, still one call per import and still capped.
6. **Two more rules, from one real call on eight invented lines (Haiku, about $0.0003).** The model answered `juice of ½ lemon` with amount `½` and food `juice of ½ lemon`, which passed every check, and it answered `2 cups 00 flour, sifted` exactly as the parser had read it, which put an AI mark on a line nothing had changed in. So: an answer whose food still holds an amount the answer gave is refused; and an answer that reads a line the parser had read with the same quantity, food and note changes nothing, so the line keeps the parser's reading, stays doubtful and carries no AI mark. The instruction now says the food excludes the amount and the unit, with that line as its example.

## Addendum, 2026-12-21: headings

A page with no ingredients or steps in its data lost its sub-headings: the answer had one flat list for each, so three groups of ingredients became one. `PageGapsAnswer` now gives ingredient lines and steps in groups, each with an optional heading, and the draft keeps them. This holds for scans too ([ADR 0031](0031-reading-scans-and-photos-with-a-model.md)), which share the answer.

1. **A heading is checked like a line.** From a page it must be in the text that was sent; anywhere it must fit `RecipeRules.GroupNameMaxLength`. A heading that fails is dropped and its lines are kept without a name, so a wrong heading never costs a line.
2. **The limits are for the whole recipe,** 150 lines and 150 steps, not for each group.
3. **Which line belongs under which heading is the model's reading** and is not checked, as its order is not (cost 4). The member sees the groups at review.
4. **Not chosen: finding the headings in the text by code.** Page text has no mark that sets a heading apart from a note or a line the model left out. The model already reads the page, and grouping adds no call.

## Addendum, 2026-12-21: retry with AI

A page's data can be complete and still poor: a flat ingredient list where the page has three groups, for example. Nothing was missing, so no model ran and the member had no way to ask for one. The review screen now has "Retry with AI" (`POST .../imports/{id}/ai-reading`).

1. **Only when the member asks.** The page's own data is still read first, and a complete reading still costs no model call. Decision 2's rule that a part the data gave is never replaced holds for the automatic run.
2. **It replaces the ingredients and the steps, no more.** Both come from job A's call, with the same checks. A part the answer does not give keeps what it was. The title, times, tags and photo are the page's: they are seldom wrong and the model is not asked for most of them.
3. **A refusal changes nothing.** No model, a spent budget, or an answer with nothing that is in the text leaves the draft as it was and says why. This is unlike decision 9's rerun of `DraftImport`.
4. **The member confirms twice:** before the call, because edits on the screen are lost and it spends budget, and before saving, as for any AI-marked part (decision 7).
5. **Not for scans, photos or Paprika recipes** (`import-has-no-text`). A model has read the first two already, and the last holds fields a person separated.

Added later: see [ADR 0162](0162-an-import-ignores-robots-txt.md) for a page whose text is its description.

Added later: see [ADR 0164](0164-youtube-videos-are-read-with-yt-dlp.md) for a YouTube video, whose text is its description and captions.

## Addendum, 2026-12-22: saving is the confirmation

This replaces decision 7. The member reads the draft on the review screen, where every AI part is still marked, and pressing Save is the approval. So there is no box to tick, no `aiReviewed` in the request and no `import-needs-ai-review` refusal, and the notice says only "AI filled in part of this recipe". `needsAiReview` stays on the draft, to show the notice. This holds for scans too ([ADR 0031](0031-reading-scans-and-photos-with-a-model.md)).
