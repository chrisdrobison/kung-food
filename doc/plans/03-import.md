# Import

## Goal

Getting a recipe into Kung Food should take one action from wherever it lives: a website, an Instagram post, a PDF, a Word file, a Drive folder, a photo of a card. Today the owner's recipes are scattered across ReciMe, Google Drive and Skylight, and importing from sites, Instagram, PDF, Word and Drive is painful. This plan replaces that with one pipeline that every source feeds, plus export that guarantees the data can always leave. It also explains JSON-LD, since that is the main thing import depends on.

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
- URL import: tolerant JSON-LD and microdata reader (AngleSharp, hand-written walker over `JsonElement`), then an HTML pass for known recipe-plugin containers to recover ingredient groups, then LLM fallback on readable text. A Playwright fetch is the second tier for JS-rendered pages. Fetching is SSRF-guarded and ignores robots.txt, because a member asks for each page ([ADR 0162](../decisions/0162-an-import-ignores-robots-txt.md)).
- Bot-blocked and paywalled sites are handled by client-side capture (extension or bookmarklet posting the rendered DOM from the user's own session). We do not evade bot protection or paywalls.
- Ingredient lines: deterministic .NET parser with a confidence score. Low-confidence lines go to an LLM in one batched structured call, with the deterministic guess as a hint. LLM output is rejected if its numbers do not appear in the source line. The original line text is always kept; parsed fields are a derived layer.
- Documents: text PDFs via PdfPig; scanned PDFs, photos and handwritten cards via a vision LLM; DOCX via the Open XML SDK; pasted text directly. Multi-recipe documents are segmented, the user picks from a list, then each is extracted.
- Google Drive: Google Picker with the `drive.file` scope only. Docs come through `files.export`. Folder selection allows batch import. Restricted scopes are avoided because they trigger a security assessment.
- Social video: user-initiated capture only at first (the post's address, pasted caption, screenshots, share sheet where supported). An address is fetched like any other page and the caption read from its description, for as long as the site sends one. A YouTube address is the exception: when the server has yt-dlp on its PATH, the video's description and transcript are read with it, and otherwise the whole description is read from the page ([ADR 0164](../decisions/0164-youtube-videos-are-read-with-yt-dlp.md)). Downloading video and transcribing its sound is later and feature-flagged. The reason is plain: scraping Instagram or TikTok server-side breaks their terms of service and is often blocked, and Instagram's oEmbed forbids using its metadata for anything but display.
- App migrations: Paprika file import in Phase 1; Mealie, Tandoor, Copy Me That and Recipe Keeper later. ReciMe has only per-recipe PDF export, so its path is PDF or screenshot import, or re-import from the original URL. Skylight has no export, so its path is photo or screenshot import.
- Export from day one: schema.org JSON-LD per recipe and a full-account archive. Cooklang export later. See [ADR 0042](../decisions/0042-export.md) and [ADR 0043](../decisions/0043-bringing-an-archive-back-in.md).
- Images: download the hero image at import and never hot-link. Generate responsive AVIF and WebP variants plus a blurhash with Meziantou.Framework.Imaging (see [ADR 0002](../decisions/0002-managed-image-processing.md)). See [ADR 0033](../decisions/0033-recipe-photos.md) and [ADR 0034](../decisions/0034-the-photo-of-an-imported-recipe.md). iPhone HEIC photos are decoded server-side. Phone camera capture offers crop and rotate.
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
7. Dedupe check: canonical and source URL, title plus ingredient-set similarity, image perceptual hash. See [ADR 0028](../decisions/0028-duplicate-imports.md).
8. Review screen: source and draft side by side, per-field confidence flags, "inferred by AI" markers, editable.
9. Save with provenance: source, method, parser and model versions, snapshot link.

## Sources

| Source | How | Phase | Caveats |
|---|---|---|---|
| Recipe website URL | JSON-LD/microdata, plugin HTML pass, LLM fallback | 1 | Groups only from HTML; Playwright tier for JS pages; some sites block servers |
| Pasted text | Straight to LLM and ingredient parser | 1 | Quality depends on the text |
| Photo, handwritten card | Vision LLM; camera capture with crop/rotate. | 1 | Handwriting always needs review |
| PDF (text) | PdfPig then LLM | 1 | Columns need position-aware reading. |
| PDF (scanned) | The PDF itself to a vision LLM as a document, at most 10 pages ([ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md)); no page rendering | 1 | Cost scales with pages |
| DOCX | Open XML SDK, headings and lists kept | 1 | Legacy `.doc` out of scope. |
| Google Drive | Picker, `drive.file`, `files.export`; folder batch | 1 | Only files the user picks; app verification still needed for consent screen |
| Paprika | `.paprikarecipes` file: a zip of gzipped JSON recipes, read by code with no model ([ADR 0067](../decisions/0067-paprika-export-file.md)) | 1 | Built from the format as two open-source importers read it; not run on a real export; ingredients are free text; the photo is embedded |
| Browser extension / bookmarklet | Posts rendered DOM or JSON-LD to the API | 2 | Covers paywalled and bot-blocked sites |
| Share target / email-in | PWA share sheet; email to a private address | 2 | Share target is Chromium and Android; not iOS Safari |
| Mealie, Tandoor, Copy Me That, Recipe Keeper | File importers | 2 | Mealie and Tandoor carry structured ingredients; Copy Me That is HTML |
| ReciMe | PDF or screenshot import, or re-import from original URL | 1 (via generic paths) | No bulk export exists |
| Skylight | Photo or screenshot import | 1 (via generic paths) | No export exists |
| Instagram / TikTok / YouTube | The post's address, pasted caption, screenshots, share sheet | 2 | Caption from the page; for YouTube also the transcript, with yt-dlp on the server; no video |
| Video transcription | Speech-to-text from a video's sound, flagged | 3 | Only for videos with no captions; terms-of-service risk; self-host only |
| Cookbook index | Book and page pointer, no content | 3 | Pointer only |

## Behaviour

1. Given a recipe URL whose page has JSON-LD, when the user pastes it, then a draft appears with title, image, ingredients and steps, and ingredient groups match the page's headings.
2. Given a page whose ingredient groups are missing from JSON-LD, when the user imports it, then the groups are recovered from the page and the review screen shows them.
3. Given a page with no usable structured data, when it is imported, then the draft is built from the page text, fields the AI inferred are marked, and nothing is saved until the user presses Save on the review screen.
4. Given an ingredient line the parser is unsure about, when the draft is shown, then the line is flagged, the original text is visible, and the user can edit the quantity, unit and food.
5. Given a recipe already in the library from the same URL or a near-identical title and ingredients, when the user imports it, then they are told and can open the existing one, save anyway, or cancel.
6. Given a PDF with twelve recipes, when the user uploads it, then a list of found recipes appears, the user ticks some, and each imports as its own import with its own status in the queue. Given a waiting or failed import, when the user discards it, then it leaves the queue and its stored file is removed.
7. Given a Drive folder of Docs, when the user picks it, then only picked files are read, each becomes a draft, and nothing is saved until reviewed.
8. Given a recipe saved from an import, when the user deletes it and confirms, then the recipe, its history, its images and the import's snapshot are removed, the import remains as a record that its recipe was deleted, and the library is as before.
9. Given a paywalled site, when the user uses the extension while logged in, then the draft arrives from their page with no server fetch.
10. Given a saved recipe, when the user exports it, then they receive schema.org JSON-LD with the source link, and the account archive contains every recipe, image and note. See [ADR 0042](../decisions/0042-export.md) and [ADR 0043](../decisions/0043-bringing-an-archive-back-in.md). Given a Download everything zip, when the member uploads it on the account page, then its recipes, photos and cookbooks are added to the household, a recipe already there (same title and content) is skipped, a file that cannot be read is named and the rest come in, and the same zip brought in twice adds nothing.

## Open questions

- Paprika: the format is answered, a zip of gzipped JSON recipes (Tandoor and Mealie read it so, [ADR 0067](../decisions/0067-paprika-export-file.md)). Still open: run it on a real export, and Paprika's menu path to one.
- Mediavine Create's ingredient-group markup is unverified: no sampled page used it (2026-12-08), so it is not read. King Arthur, 101 Cookbooks and Delish publish their ingredients in their own theme markup, not a plugin; King Arthur has three groups there.
- Web Share Target support on iOS is believed absent; verify, and decide whether iOS gets an Apple Shortcut or manual paste. The share target built for Chromium ([ADR 0124](../decisions/0124-sharing-to-the-installed-app.md)) does not reach iOS.
- Meziantou.Framework.Imaging passed the Phase 0 check on 2026-12-07: HEIC decode, orientation, AVIF and WebP encode and limits, on photos that are not real iPhone captures ([ADR 0002](../decisions/0002-managed-image-processing.md)). Still open: re-check with a real iPhone photo, and which blurhash package fits. NetVips is the fallback.
- Google Docs markdown export (added 2024) and the 10 MB export limit are unverified.
- How strict is Google's consent-screen verification for `drive.file` with a self-hosted or small app?
- The owner must decide how Playwright is run (separate container) and whether any bot-block workaround is ever acceptable. The current answer is no.
- Takedown contact and process wording, and whether household sharing ever becomes public.
- Whether to add a Python recipe-scrapers sidecar for per-site fixes if the native extractor underperforms.

## Sources

- [02-import research](../research/02-import.md)
- [01-landscape research](../research/01-landscape.md)
