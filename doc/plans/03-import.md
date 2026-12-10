# Import

## Goal

Getting a recipe into Kung Food should take one action from wherever it lives: a website, an Instagram post, a PDF, a Word file, a Drive folder, a photo of a card. Today the owner's recipes are scattered across ReciMe, Google Drive and Skylight, and importing from sites, Instagram, PDF, Word and Drive is painful. This plan replaces that with one pipeline that every source feeds, plus export that guarantees the data can always leave. It also explains JSON-LD, since that is the main thing import depends on.

## Built so far

Steps 1 to 4, the deterministic half of step 6 and steps 8 and 9, for web pages (issues 131 to 134). `POST /api/households/{id}/imports` records an import and answers 202. In the background the page is fetched behind the guards of [ADR 0020](../decisions/0020-guarded-page-fetch.md) and kept in the household's blob store with its final URL, fetch time, SHA-256, type, charset and size (`FetchImport`). The snapshot is then decoded to text, read by `IRecipePageReader` (JSON-LD, then microdata; [ADR 0021](../decisions/0021-recipe-page-reader.md)) into an `ExtractedRecipe`, and turned into an `ImportDraft`: the title, the ingredient groups (below) whose every line keeps its original text beside the Kitchen parser's exact quantity, unit, food and note (a line the parser cannot read is kept as written and flagged `unsure`), the step sections as step groups, notes, yield, times, image URL, author, source URL and the completeness parts (`DraftImport`). A page that gives a title, ingredients or steps gives a draft even when it lacks the rest; a page that gives none of the three fails the import as `NothingReadable`, offers no draft and keeps its snapshot. Running `DraftImport` again reads the same snapshot and replaces the draft with the one it gives. `GET .../imports/{importId}` returns the status, the failure code with a sentence, the snapshot's facts and, once drafted, the draft, with lines shaped like the recipe endpoints' lines. The web app has the screens (issue 134, [ADR 0024](../decisions/0024-saving-an-import-with-provenance.md)). `/recipes/import` (reached from the recipe list) takes a web address and goes to `/recipes/import/:importId`, which reads the import again every 1.5 seconds while it is queued or fetched (a minute at most, then it says so and offers to check again) and shows each state in words with a live region: progress; a failure with the API's reason, the address and **Try again** (a new import of the same address); a draft in the recipe editor, pre-filled by `draftFromImport` and beside a panel about the page (a link to the page that opens in a new tab, the method in words, the author, the page's notes, what the page did not give, and the page's own words for the yield and times); and an import already saved, with a link to its recipe. A line the parser was unsure of is flagged with words and an icon, shows its original text and has its quantity, unit and food boxes open; every other line keeps its original text under a disclosure. Saving is `POST .../recipes` with the import's id: the recipe is made from what the member reviewed, carries provenance (the page's final address, the method, the import, when the page was fetched and `IngredientLineParser.Version`) stamped from the import, and the import becomes saved with the recipe's id; saving twice is refused. The recipe view says "Imported from" the page's host, as a link. Leaving without saving makes nothing. The model fallback (issue 139, [ADR 0025](../decisions/0025-model-fallback-for-imports.md)) follows the deterministic reading: a page whose data lacks a title, an ingredient line or a step has its visible text (at most 24,000 characters) sent to the small model, which may supply only the lacking parts, each as a quote that must be found in that text; every line the parser flagged unsure or doubtful (issue 151: a food with a digit or fraction glyph, a food starting with an `x`, or a number in the line and no quantity) goes in one batched call and is read only when each amount, the unit and the food are in the source line, the Kitchen engine turning the amount texts into exact quantities. The draft marks what a model supplied (`aiFilled`, per-line `suggestedByAi`, `needsAiReview`), the import screen explains it in a notice, marks each part and line with words and an icon and blocks saving until one box is ticked, `POST .../recipes` refuses an unconfirmed save as `import-needs-ai-review`, and the recipe's provenance names the model (`aiModel`) and, for a page with no recipe data, the method `PageText`. A doubtful line is flagged on the review screen ("Check this line: the app may have read it wrongly."; editing the quantity, unit or food clears it), stays flagged when no model answers, never blocks saving and is not an AI mark; the multiplied pack `2 x 400g tins chickpeas` is read exactly by the parser (parser version 2). A refusal of either job, or no model, leaves the deterministic draft; a page with no recipe data and no model still ends as `NothingReadable`. The yield, times and notes are saved with the recipe (issue 172, [ADR 0035](../decisions/0035-yield-times-and-notes.md)): the draft exposes the page's yield words beside a structured yield read by `YieldReader` and its times in whole minutes (seconds rounded up), and the review editor is prefilled from them and from the notes. Suggested tags (issue 179, [ADR 0038](../decisions/0038-recipe-tags.md)): the page reader also takes `keywords` (a comma separated string or an array), `recipeCategory` and `recipeCuisine` from the structured data, by code only, and the draft carries `suggestedTags`: each value split at commas and cleaned, those over 40 characters dropped, repeats (ignoring case and accents) removed, at most 10, in the order keywords, category, cuisine. The review editor starts with them as ordinary tags (not marked as AI's) for the member to keep or remove; pasted text and files offer none; a draft stored before this reads as having none. Ingredient groups (issue 137): after JSON-LD or microdata has given the ingredient lines, a second pass over the same parsed page looks for a WP Recipe Maker or Tasty Recipes card and reads its group headings and lines. It is all or nothing: the card's lines must be the structured lines, in the same number and order (text compared with whitespace collapsed, case ignored, an en dash read as a hyphen), and then each structured line, as the structured data wrote it, goes under its card's heading; otherwise, and for a card with one unheaded group, the draft has one unnamed group, as before. Any recipe can be deleted, an imported one too (issues 135 and 152, [ADR 0029](../decisions/0029-deleting-a-recipe.md), which replaced the undo of ADR 0026): `DELETE /api/households/{id}/recipes/{recipeId}` removes the recipe with its lines, steps, links and versions and, for an imported recipe, the snapshot's blob, and leaves the import as a record in the state `RecipeDeleted` (the address, when the recipe was deleted and by whom, no page, draft or recipe). It asks for no confirmation; another household's recipe, or one already deleted, is `no-such-recipe`. The recipe view has **Delete** beside History and Edit, with a confirmation that says what will be lost, and the import's own page says the recipe was deleted and offers **Import again** (**Paste again** for pasted text). Recipes keep no images yet, so none are removed (issue 142). Ingredient groups (issue 137): after JSON-LD or microdata has given the ingredient lines, a second pass over the same parsed page looks for a WP Recipe Maker or Tasty Recipes card and reads its group headings and lines. It is all or nothing: the card's lines must be the structured lines, in the same number and order (text compared with whitespace collapsed, case ignored, an en dash read as a hyphen), and then each structured line, as the structured data wrote it, goes under its card's heading; otherwise, and for a card with one unheaded group, the draft has one unnamed group, as before. Pasted text (issue 136, [ADR 0027](../decisions/0027-importing-pasted-text.md)): `POST .../imports` also takes `text` (not blank, at most 100,000 characters; with `url` it is refused, `import-source-ambiguous`). The text is kept as the import's snapshot in the blob store (`text/plain`, no final URL) and the import starts fetched and goes straight to `DraftImport`, which reads it with `PastedTextReader` (pure; title, an Ingredients heading, a Method heading, sub-headings as groups, numbered steps, notes) and then the same model gap-filling, AI marks and save confirmation as a page, with no model needed. Text with neither heading is drafted as `unsplit`: the title line and one step holding the rest, for the member to sort by hand beside the pasted text. The recipe's provenance has no address and the method `PastedText`, and the recipe view says "Imported from pasted text". Duplicates (issue 140, [ADR 0028](../decisions/0028-duplicate-imports.md)): when `DraftImport` has the draft, it compares it with the household's recipes and keeps up to five matches on the draft (`duplicates`: recipe id, title and reason, strongest first). A recipe is a same-source duplicate when the canonical form of the import's final or requested address (scheme folded, `www.` and fragment dropped, default port and trailing slash dropped, tracking parameters dropped, the rest sorted) equals that of the recipe's provenance address; it is a similar-content duplicate when the title words (noise words dropped) overlap by at least 0.8 and the foods of the ingredient lines overlap by at least 0.7, with at least three foods on each side. No model and no quantity is involved. A duplicate never blocks or fails an import: the review screen says so in a notice above the editor, lists each existing recipe as a link, and the member opens one, saves anyway with the normal **Save recipe**, or cancels. Not built: the image perceptual hash of step 7 (recipes keep no images yet, issue 142), RDFa, OpenGraph, Mediavine Create and any site's own theme markup, documents beyond text-only PDF and DOCX (see the next paragraph; scanned PDFs, photos, legacy `.doc` and Drive are not built).

Uploaded files (issue 162, [ADR 0030](../decisions/0030-importing-an-uploaded-file.md)): `POST /api/households/{id}/imports/files` takes one multipart part `file`, a PDF with a text layer or a Word `.docx` file of at most 10 MB, judged by its bytes (`ImportFileTypes.Detect`), and answers 202. The file is kept in the blob store as the snapshot (kind `File`, the sanitised name on the import), `FetchImport` takes its text out with `IDocumentText` (`KungFood.DataSources.Documents`: PdfPig for PDF, the Open XML SDK for DOCX; at most 50 pages, 100,000 characters, 40 MB unpacked) and fails the import as `NoTextLayer`, `Unreadable`, `PasswordProtected` or `TooLong` when it cannot, and `DraftImport` reads the text with `PastedTextReader`, so headings, `Unsplit`, the model fallback and the duplicate check are as for pasted text; the draft's method is `DocumentText`. The web app has a "File" choice on `/recipes/import` (a labelled picker with the file's name and size and client-side checks), the review screen shows the file's text beside the editor, a failed file import offers **Choose another file**, and a recipe saved from a file says "Imported from the file <name>". Deleting the recipe removes the stored file.

Scans and photos (issue 165, [ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md)): the same upload also takes a JPEG, a PNG or a HEIC photo, judged by its bytes. When code finds no text (a PDF with no text layer, a photo, a `.docx` with no text and pictures in its body) one vision call, `ReadRecipeFromImage`, reads the file: a scanned PDF goes to the model as the PDF (at most 10 pages), a photo as an upright JPEG of at most 2,000 px with its metadata stripped, a Word file's pictures in document order (at most 10), through `IModelGateway`'s new attachment overload. Limits are checked before the call (`TooManyPages`, `TooManyImages`). The answer is the page job's shape (title, ingredient lines, steps), built by `ScanReading` into a draft with method `ImageRead` whose every part is marked as AI's and so needs the member's confirmation; there is no text to check it against. With no model (or a refusal, a spent budget or an unusable answer) the import fails as `NoTextLayer` for a PDF or `NeedsModel` otherwise, with no draft. The File choice says that scans and photos are read by an AI model and the file is sent to it; the review screen shows the file's name and that AI read it, with no text pane. Not built: an image or PDF preview beside the draft, a second pass over the unsure lines, several recipes in one scan.

Several recipes in one document (issue 167, [ADR 0032](../decisions/0032-several-recipes-in-one-document.md)): after the text is taken out of a PDF or Word file, or when text is pasted, `RecipeSplitter` (domain, pure, code only, no model) looks for a title line above each Ingredients heading. Two or more found: the import waits in the new state `NeedsChoice` and `GET .../imports/{importId}` lists them (`found`: place, title, ingredient lines, steps and the first three lines), up to 50 (more fails it as `TooManyRecipes`); one or none: nothing changes. `POST .../imports/{importId}/choices` with the places chosen starts a child import for each (its own part of the text as its own `text/plain` snapshot, the parent's kind and file name, its parent's id and place), drafted in the background like any text; **Import it all as one recipe** (`whole`) makes one child of the whole text for a file the splitter wrongly split; choosing a recipe again answers its existing import; the waiting import stays so more can be chosen. `GET .../imports` is the queue of unfinished imports (queued, fetched, waiting, drafted, failed), newest first, at most 50, with a name, a status and the parent's id; `DELETE .../imports/{importId}` discards a waiting, drafted or failed import and removes its stored text. The import screen lists the queue under the form ("Imports in progress", children under their document, refreshed while one is being read and not while the page is hidden) and a waiting import shows the checkboxes, **Select all**, **Clear**, **Import the selected recipes** and the recipes already chosen. Scans and photos are never split. Not built: correcting a wrong split (other than importing the whole text as one recipe), splitting a scan or a photo, a model to find recipes the headings miss, and a sweep of stored copies a failed removal left.

The page's photo (issue 142, [ADR 0034](../decisions/0034-the-photo-of-an-imported-recipe.md)): after the draft exists, an import from a web address copies the draft's image in the background through the guarded fetcher (at most 15 MB, at least 200 px, JPEG, PNG, WebP or HEIC by its bytes) and keeps it as its own blob with a 640 px WebP preview. `GET .../imports/{importId}/image?v=` serves the preview privately; `ImportDetail.image` says none, fetching, kept or failed with a reason. The review screen shows the picture with a ticked "Keep this photo"; saving with it moves the blob to the recipe's photo and sizes are made as for any photo, saving without it, discarding the import or deleting the recipe removes it. The draft's `imageUrl` is never used as an image source. A failure leaves the draft untouched and says "The page's photo could not be copied." Not for uploads, scans or pasted text.

## What recipe sites actually publish

Almost every food blog embeds a machine-readable copy of its recipe so Google can show rich results. The format is schema.org/Recipe, usually as JSON-LD: a `<script type="application/ld+json">` block in the page. Older sites use microdata attributes in the HTML, and RDFa is rare. A realistic, abridged example in the common `@graph` style:

```json
{
  "@context": "https://schema.org",
  "@graph": [
    {"@type": "Person", "@id": "https://example.com/#author", "name": "Jane Cook"},
    {
      "@type": "Recipe",
      "name": "Fluffy Buttermilk Pancakes",
      "author": {"@id": "https://example.com/#author"},
      "image": ["https://example.com/p-1x1.jpg", {"@type": "ImageObject", "url": "https://example.com/p-16x9.jpg"}],
      "prepTime": "PT10M", "totalTime": "PT25M",
      "recipeYield": ["4", "4 servings"],
      "recipeIngredient": ["1 1/2 cups (190g) all-purpose flour, sifted", "1 large egg"],
      "recipeInstructions": [
        {"@type": "HowToSection", "name": "Batter", "itemListElement": [
          {"@type": "HowToStep", "text": "Whisk the dry ingredients."}]}
      ]
    }
  ]
}
```

Reliable: name, image, ingredients, instructions, author, description, usually times, yield and rating. Google requires only `name` and `image`.

Messy, and the reader must tolerate all of it:

- The Recipe node can sit inside an `@graph` array, be typed `["Recipe","Article"]`, and refer to author or image by `@id`.
- Ingredients are free-text strings with inconsistent fractions, entities, and sometimes one string for the whole list.
- Instructions may be a string, an array of strings, `HowToStep` objects, or `HowToSection` groups, with HTML inside.
- Durations are ISO 8601 but also `"30 minutes"` or empty. Yield can be a number, a string, or an array. Images can be a URL, an object, or a mixed array of crops.

Ingredient groups ("For the sauce") are not in JSON-LD. `recipeIngredient` is a flat list; only instructions can have sections. The groups exist only in the page HTML, in the recipe plugin's own markup. That is why URL import needs a second HTML pass.

## Decisions

- One pipeline for all sources. Every source is an adapter behind one port, `IRecipeSource`, which returns a `RecipeDraft`. The internal model is richer than schema.org: ingredient groups, step-to-ingredient links, structured quantities with the original line kept.
- Import runs as a background job with progress. A member can delete any recipe, an imported one included, and the import keeps a record. Batch imports show a queue.
- URL import: tolerant JSON-LD and microdata reader (AngleSharp, hand-written walker over `JsonElement`), then an HTML pass for known recipe-plugin containers to recover ingredient groups, then LLM fallback on readable text. A Playwright fetch is the second tier for JS-rendered pages. Fetching is SSRF-guarded and honours robots.txt.
- Bot-blocked and paywalled sites are handled by client-side capture (extension or bookmarklet posting the rendered DOM from the user's own session). We do not evade bot protection or paywalls.
- Ingredient lines: deterministic .NET parser with a confidence score. Low-confidence lines go to an LLM in one batched structured call, with the deterministic guess as a hint. LLM output is rejected if its numbers do not appear in the source line. The original line text is always kept; parsed fields are a derived layer.
- Documents: text PDFs via PdfPig; scanned PDFs, photos and handwritten cards via a vision LLM; DOCX via the Open XML SDK; pasted text directly. Multi-recipe documents are segmented, the user picks from a list, then each is extracted.
- Google Drive: Google Picker with the `drive.file` scope only. Docs come through `files.export`. Folder selection allows batch import. Restricted scopes are avoided because they trigger a security assessment.
- Social video: user-initiated capture only at first (pasted caption, screenshots, share sheet where supported). Server-side video download and transcription is later and feature-flagged. The reason is plain: scraping Instagram or TikTok server-side breaks their terms of service and is blocked anyway, and Instagram's oEmbed forbids using its metadata for anything but display.
- App migrations: Paprika file import in Phase 1; Mealie, Tandoor, Copy Me That and Recipe Keeper later. ReciMe has only per-recipe PDF export, so its path is PDF or screenshot import, or re-import from the original URL. Skylight has no export, so its path is photo or screenshot import.
- Export from day one: schema.org JSON-LD per recipe and a full-account archive. Cooklang export later.
- Images: download the hero image at import and never hot-link. Generate responsive AVIF and WebP variants plus a blurhash with Meziantou.Framework.Imaging (see [ADR 0002](../decisions/0002-managed-image-processing.md)). Built for a photo a member adds to a recipe (issue 169, [ADR 0033](../decisions/0033-recipe-photos.md)): one photo per recipe, widths 320, 640, 1280 and 1920 in AVIF and WebP made in the background, a blurhash placeholder, served only through the API; the hero image of an imported web page is copied once, privately, and offered at review (issue 142, [ADR 0034](../decisions/0034-the-photo-of-an-imported-recipe.md)); no other importer sets a photo. iPhone HEIC photos are decoded server-side. Phone camera capture offers crop and rotate.
- Copyright: imports are private to the household with a visible source link. Sharing outside the household shares the factual core (ingredients, and the method in the user's stored form) plus the source link, and never third-party photos or headnotes. A takedown process exists.
- Phasing: Phase 1 URL, paste, photo/PDF/DOCX upload, Paprika, Google Drive. Phase 2 browser extension, share target, email-in, other app importers. Phase 3 video transcription, cookbook-index pointers (book and page).

## Pipeline

```mermaid
flowchart TD
  A[Receive or fetch] --> B[Store raw snapshot]
  B --> C[Deterministic extract]
  C --> D{Completeness score}
  D -->|good| F[Ingredient-line parsing]
  D -->|poor or non-web| E[LLM extraction, structured output]
  E --> F
  F --> G[Dedupe check]
  G --> H[Review screen: original beside draft]
  H --> I[Save with provenance]
  I --> J[(Recipe can be deleted)]
```

1. Receive or fetch: URL fetch (plain, then Playwright), uploaded file, pasted text, or a client-side DOM capture.
2. Store raw snapshot: keep the HTML, file or screenshot with URL, fetch time and hash, private to the household, so re-extraction is possible later.
3. Deterministic extract: JSON-LD, microdata, RDFa, plugin HTML for groups, OpenGraph, in that order; PdfPig or Open XML for documents.
4. Completeness score: name, at least two ingredients, at least one step, an image.
5. LLM fallback or normalise: readable text goes to a schema-constrained call; used only for gaps, never to rewrite the author's wording.
6. Ingredient-line parsing: deterministic first, batched LLM for low-confidence lines, number check on the result.
7. Dedupe check: canonical and source URL, title plus ingredient-set similarity, image perceptual hash. Built for the first two ([ADR 0028](../decisions/0028-duplicate-imports.md)); the image perceptual hash waits for recipe images (issue 142).
8. Review screen: source and draft side by side, per-field confidence flags, "inferred by AI" markers, editable.
9. Save with provenance: source, method, parser and model versions, snapshot link.

## Sources

| Source | How | Phase | Caveats |
|---|---|---|---|
| Recipe website URL | JSON-LD/microdata, plugin HTML pass, LLM fallback | 1 | Groups only from HTML; Playwright tier for JS pages; some sites block servers |
| Pasted text | Straight to LLM and ingredient parser | 1 | Quality depends on the text |
| Photo, handwritten card | Vision LLM; camera capture with crop/rotate. Built: an uploaded JPEG, PNG or HEIC photo, made an upright JPEG and read in one call ([ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md)); camera capture and crop are not | 1 | Handwriting always needs review |
| PDF (text) | PdfPig then LLM | 1 | Columns need position-aware reading. Built (issue 162): one recipe per file, lines in reading order, then the pasted-text reader; the model only fills gaps |
| PDF (scanned) | The PDF itself to a vision LLM as a document, at most 10 pages (built, [ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md)); no page rendering | 1 | Cost scales with pages |
| DOCX | Open XML SDK, headings and lists kept | 1 | Legacy `.doc` out of scope. Built (issue 162): paragraphs and table rows as lines |
| Google Drive | Picker, `drive.file`, `files.export`; folder batch | 1 | Only files the user picks; app verification still needed for consent screen |
| Paprika | `.paprikarecipes` file import | 1 | Format details unverified; ingredients are free text; images embedded |
| Browser extension / bookmarklet | Posts rendered DOM or JSON-LD to the API | 2 | Covers paywalled and bot-blocked sites |
| Share target / email-in | PWA share sheet; email to a private address | 2 | Share target is Chromium and Android; not iOS Safari |
| Mealie, Tandoor, Copy Me That, Recipe Keeper | File importers | 2 | Mealie and Tandoor carry structured ingredients; Copy Me That is HTML |
| ReciMe | PDF or screenshot import, or re-import from original URL | 1 (via generic paths) | No bulk export exists |
| Skylight | Photo or screenshot import | 1 (via generic paths) | No export exists |
| Instagram / TikTok / YouTube | Pasted caption, screenshots, share sheet | 2 | No server-side scraping; terms of service |
| Video transcription | yt-dlp plus speech-to-text, flagged | 3 | Terms-of-service risk; self-host only |
| Cookbook index | Book and page pointer, no content | 3 | Pointer only |

## Behaviour

1. Given a recipe URL whose page has JSON-LD, when the user pastes it, then a draft appears with title, image, ingredients and steps, and ingredient groups match the page's headings.
2. Given a page whose ingredient groups are missing from JSON-LD, when the user imports it, then the groups are recovered from the page and the review screen shows them.
3. Given a page with no usable structured data, when it is imported, then the draft is built from the page text, fields the AI inferred are marked, and the user must confirm before saving.
4. Given an ingredient line the parser is unsure about, when the draft is shown, then the line is flagged, the original text is visible, and the user can edit the quantity, unit and food.
5. Given a recipe already in the library from the same URL or a near-identical title and ingredients, when the user imports it, then they are told and can open the existing one, save anyway, or cancel.
6. Given a PDF with twelve recipes, when the user uploads it, then a list of found recipes appears, the user ticks some, and each imports as its own import with its own status in the queue (built, issue 167). Given a waiting or failed import, when the user discards it, then it leaves the queue and its stored file is removed.
7. Given a Drive folder of Docs, when the user picks it, then only picked files are read, each becomes a draft, and nothing is saved until reviewed.
8. Given a recipe saved from an import, when the user deletes it and confirms, then the recipe, its history, its images and the import's snapshot are removed, the import remains as a record that its recipe was deleted, and the library is as before.
9. Given a paywalled site, when the user uses the extension while logged in, then the draft arrives from their page with no server fetch.
10. Given a saved recipe, when the user exports it, then they receive schema.org JSON-LD with the source link, and the account archive contains every recipe, image and note.

## Open questions

- Paprika file format: sources conflict (gzipped JSON per recipe vs HTML in a zip) and the menu path is unclear. Obtain a real export from the owner before building.
- Mediavine Create's ingredient-group markup is unverified: no sampled page used it (2026-12-08), so it is not read. King Arthur, 101 Cookbooks and Delish publish their ingredients in their own theme markup, not a plugin; King Arthur has three groups there.
- Web Share Target support on iOS is believed absent; verify, and decide whether iOS gets an Apple Shortcut or manual paste.
- Meziantou.Framework.Imaging passed the Phase 0 check on 2026-12-07: HEIC decode, orientation, AVIF and WebP encode and limits, on photos that are not real iPhone captures ([ADR 0002](../decisions/0002-managed-image-processing.md)). Still open: re-check with a real iPhone photo, and which blurhash package fits. NetVips is the fallback.
- Google Docs markdown export (added 2024) and the 10 MB export limit are unverified.
- How strict is Google's consent-screen verification for `drive.file` with a self-hosted or small app?
- The owner must decide how Playwright is run (separate container) and whether any bot-block workaround is ever acceptable. The current answer is no.
- Takedown contact and process wording, and whether household sharing ever becomes public.
- Whether to add a Python recipe-scrapers sidecar for per-site fixes if the native extractor underperforms.

## Sources

- [02-import research](../research/02-import.md)
- [01-landscape research](../research/01-landscape.md)
