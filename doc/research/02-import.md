# 02 - Recipe import research (as of Dec 2026)

Legend: **[V]** = verified this session against the cited source. **[U]** = unverified / from general knowledge; confirm before relying on it.

## 1. schema.org/Recipe in the wild

**Formats.** Google's recipe docs only show JSON-LD examples and recommend it **[V]** (https://developers.google.com/search/docs/appearance/structured-data/recipe). Google historically accepted microdata/RDFa too **[U]**. In practice: JSON-LD dominates on modern sites and on every major WP recipe plugin (WP Recipe Maker, Tasty Recipes, Mediavine Create output JSON-LD) **[U]**. Microdata survives on older/custom sites (e.g. legacy templates, some European sites) and RDFa is rare **[U]**. The extractor must support all three.

**Google requirements [V]:** required `image`, `name`. Recommended: `aggregateRating, author, cookTime, datePublished, description, keywords, nutrition.calories, prepTime, recipeCategory, recipeCuisine, recipeIngredient, recipeInstructions, recipeYield, totalTime, video`. Prefer `HowToStep`; `HowToSection` only for distinct sections; plain text is allowed but Google splits it heuristically. `recipeYield` should be a number of servings, optionally with extra values like `["6","24 cookies"]`. Because Google rich results drive SEO, nearly all food blogs publish this data (very high prevalence, but no hard number found).

**Reliably present:** name, image, recipeIngredient, recipeInstructions, author, datePublished, description. Usually present: prep/cook/totalTime, recipeYield, recipeCategory/Cuisine, keywords, aggregateRating.

**Messy (design for all of these) [U unless noted]:**
- `@graph` nesting: Yoast/RankMath emit a `@graph` array with WebPage, Person, Article, and a Recipe node; Recipe may also be an array type (`["Recipe","Article"]`). Must walk the graph and resolve `@id` references (author, image often refer to other nodes).
- `recipeIngredient`: array of free-text strings, with inconsistent fractions, unicode vulgar fractions, HTML entities, and sometimes the entire list as a single string.
- `recipeInstructions`: string (possibly with `\n` or HTML), array of strings, array of `HowToStep` (`text` and/or `name`), or `HowToSection` containing `itemListElement` of steps. Sometimes `HowToStep` with HTML inside `text`.
- Durations: ISO 8601 (`PT1H30M`), but also `P0DT0H30M`, plain `"30 minutes"`, or empty `PT0M`.
- `recipeYield`: string `"4 servings"`, number, array `["4","4 servings"]`; sometimes "Makes 24 cookies".
- `image`: string URL, array of URLs, `ImageObject` (with `url`, `width`, `height`), or array of mixed. Often 3 crops (1x1, 4x3, 16x9); choose largest/ best aspect.
- `nutrition`: `NutritionInformation` with strings like `"250 kcal"`, `"12 g"`; per-serving ambiguity.
- `aggregateRating`: `ratingValue` as string; `ratingCount` or `reviewCount`.
- `video`: `VideoObject` with `contentUrl`/`embedUrl`/`thumbnailUrl`.
- `author`: string, Person, array, or reference by `@id`.
- `keywords`: comma-separated string or array; `recipeCategory`/`recipeCuisine`: string or array.

**Ingredient groups/sections.** Schema.org `Recipe.recipeIngredient` is a flat list of Text; there is no grouping construct. Only instructions have `HowToSection`. So JSON-LD from WPRM/Tasty/Create generally **loses ingredient group headings** (e.g. "For the sauce") **[U, consistent with my knowledge of those plugins; not re-verified this session]**. The groups are exposed in the HTML only: WP Recipe Maker renders `.wprm-recipe-ingredient-group` with `.wprm-recipe-group-name` and `li.wprm-recipe-ingredient` items; Tasty Recipes uses `.tasty-recipes-ingredients` with `h4` headings between `ul`s; Mediavine Create uses `.mv-create-ingredients` with `h4`/`h3` group headings **[U - class names from memory; verify against live pages]**. Recommendation: after JSON-LD extraction, attempt an HTML pass for known plugin containers to recover groups, matching strings back to the JSON-LD lines, and fall back to flat.

**Realistic example (abridged, @graph style) [constructed example, not a copy of any site]:**

```json
{
  "@context": "https://schema.org",
  "@graph": [
    {"@type": "WebPage", "@id": "https://example.com/pancakes/#webpage", "url": "https://example.com/pancakes/"},
    {"@type": "Person", "@id": "https://example.com/#/schema/person/1", "name": "Jane Cook"},
    {
      "@type": "Recipe",
      "name": "Fluffy Buttermilk Pancakes",
      "author": {"@id": "https://example.com/#/schema/person/1"},
      "datePublished": "2023-03-04T10:00:00+00:00",
      "description": "Light, tall pancakes.",
      "image": [
        "https://example.com/img/pancakes-1x1.jpg",
        "https://example.com/img/pancakes-4x3.jpg",
        {"@type": "ImageObject", "url": "https://example.com/img/pancakes-16x9.jpg", "width": 1200, "height": 675}
      ],
      "prepTime": "PT10M", "cookTime": "PT15M", "totalTime": "PT25M",
      "recipeYield": ["4", "4 servings"],
      "recipeCategory": ["Breakfast"], "recipeCuisine": ["American"],
      "keywords": "pancakes, buttermilk, breakfast",
      "recipeIngredient": [
        "1 1/2 cups (190g) all-purpose flour, sifted",
        "2 tbsp sugar",
        "1 1/4 cups buttermilk",
        "1 large egg"
      ],
      "recipeInstructions": [
        {"@type": "HowToSection", "name": "Batter", "itemListElement": [
          {"@type": "HowToStep", "text": "Whisk the dry ingredients."},
          {"@type": "HowToStep", "text": "Stir in buttermilk and egg until just combined."}
        ]},
        {"@type": "HowToSection", "name": "Cook", "itemListElement": [
          {"@type": "HowToStep", "text": "Cook 2 minutes per side on a hot griddle."}
        ]}
      ],
      "nutrition": {"@type": "NutritionInformation", "calories": "280 kcal", "fatContent": "8 g"},
      "aggregateRating": {"@type": "AggregateRating", "ratingValue": "4.8", "ratingCount": "312"},
      "video": {"@type": "VideoObject", "name": "How to make pancakes", "contentUrl": "https://example.com/v/pancakes.mp4", "thumbnailUrl": "https://example.com/v/pancakes.jpg"}
    }
  ]
}
```

## 2. How Tandoor and Mealie import URLs; .NET options; hard sites

**recipe-scrapers (Python)** [V] https://github.com/hhursev/recipe-scrapers : parses supplied HTML using site-specific scrapers plus generic schema.org (JSON-LD, Microdata, RDFa) and OpenGraph; API `scrape_html(html, url)`; it is "focused exclusively on HTML parsing", does not fetch for you in the recommended flow, and "does not circumvent bot protection". "Wild mode" (generic scraper for unsupported domains via schema.org) existed in earlier versions (`wild_mode=True`) **[U for current status; the README fetched didn't mention it]**.

**Mealie** [V] (https://github.com/mealie-recipes/mealie/blob/mealie-next/mealie/services/scraper/scraper_strategies.py, https://mealie.io/documentation/getting-started/features/):
- Strategy chain: `RecipeScraperPackage` (recipe-scrapers, non-wild; accepted only if ingredients or instructions found; prefers structured-data instructions when it preserves headings/line breaks without losing text) -> fallbacks: `RecipeScraperOpenAI` (feeds page HTML+URL to an LLM workflow, only if AI enabled) and `RecipeScraperOpenGraph` (title/description/image only, placeholders "Could not detect ingredients"). Fallbacks run after a **FlareSolverr** retry. HTML fetched via a `safe_scrape_html` with browser impersonation list.
- Video: `RecipeScraperOpenAITranscription` for video URLs (YouTube/Instagram...) downloads with yt-dlp, transcribes, sends title+description+transcript to the LLM.
- AI import also accepts text, HTML, JSON, uploaded photos, pasted screenshots. Migrations from Tandoor, Paprika, Recipe Keeper etc. Mealie's own JSON keeps foods, units, step titles.

**Tandoor** [V for formats] https://docs.tandoor.dev/features/import_export/ : formats import+export: Tandoor ZIP, RecipeSage, Safron. Import-only: Nextcloud Cookbook, Mealie, Chowdown, Paprika, Pepperplate, Domestica, CookBook Manager, Mela, Cookmate, Gourmet, Pestle, Rezeptsuite.de, CopyMeThat, Plantoeat, OpenEats, ChefTap, MealMaster, RezKonv; also Recipe Keeper. URL import uses recipe-scrapers plus a bookmarklet/in-browser import and optional AI import **[U - the fetched page did not cover URL import]**.

**.NET options for extraction [U - not re-verified]:**
- **AngleSharp** (MIT) - spec-compliant HTML5 parser, CSS selectors; use to find `script[type="application/ld+json"]`, microdata (`[itemscope][itemtype*=Recipe]`), RDFa, OpenGraph, and plugin HTML containers. Recommended base.
- **HtmlAgilityPack** - lenient, XPath; fine alternative.
- **Schema.NET** (RehanSaeed/Schema.NET, MIT) - strongly typed schema.org types with System.Text.Json/Newtonsoft (de)serialization; handles the "string or object or array" unions via `OneOrMany<>`/`Values<>`. Useful but I'd still hand-roll a tolerant `JsonElement` reader because real-world JSON-LD is dirty. (My first URL guess 404'd; repository path is `RehanSaeed/Schema.NET` **[U]**.)
- Microdata/RDFa libs for .NET are scarce; write a ~200-line AngleSharp microdata walker. Python `extruct` has no .NET equivalent **[U]**.
- No .NET port of recipe-scrapers with comparable site coverage that I know of **[U]**. Options: (a) call recipe-scrapers via a small Python sidecar container (gives per-site fixes for free), or (b) native generic JSON-LD extractor + LLM fallback + a few hand-written site rules. Recommend (b) first, (a) optional.
- Readability fallback: **SmartReader** (.NET port of Mozilla Readability, ~Apache-2.0) **[U]** to get clean article text to feed an LLM; also `Html2Markdown`/`ReverseMarkdown` for HTML->markdown before LLM.

**Paywalled / JS-rendered / bot-blocked:**
- Server fetch: realistic UA, honor robots.txt, timeouts, size caps, SSRF guard (block private IP ranges, re-check after redirects/DNS).
- JS-rendered: **Microsoft.Playwright for .NET** headless Chromium as a second-tier fetch (separate worker container, resource-limited). FlareSolverr is what Mealie uses for Cloudflare challenges [V]; treat that as best-effort, and note it is a bot-detection workaround - avoid making it a product promise.
- Paywalled (NYT Cooking, Bon Appetit etc.): server cannot see content. The robust answer is **client-side capture**: user is already logged in, so a browser extension/bookmarklet/"paste page source"/share-sheet sends the rendered DOM or the extracted JSON-LD to the API. Tandoor and others use bookmarklets [U]. Build a small WebExtension (MV3) and a bookmarklet that posts `document.documentElement.outerHTML` (or only the JSON-LD blocks + recipe-plugin containers, much smaller) to an authenticated import endpoint.

## 3. Ingredient line parsing

Target: "1 1/2 cups (190g) all-purpose flour, sifted" -> qty 1.5, unit cup, alt amount 190 g, food "all-purpose flour", prep "sifted".

- **ingredient-parser-nlp** (Python, MIT) [V] https://github.com/strangetom/ingredient-parser : sequence-labelling (CRF) model trained on >88,000 sentences; 95.15% sentence-level, 98.08% word-level accuracy on its test split. Outputs name, size, preparation, comment, purpose, foundation_foods, and amount entries (quantity, quantity_max, unit, confidence, unit_system, approximate/range/multiplier flags). Handles alt amounts like "(190g)". Python only.
- **NYT ingredient-phrase-tagger** [V] https://github.com/nytimes/ingredient-phrase-tagger : CRF++, Apache-2.0, **archived Mar 2019**, 2015 data. Historical; don't build on it.
- **Zestful** (zestfuldata.com, paid API wrapping a trained model) **[U]** - hosted; adds vendor dependency and per-call cost; not needed if LLM available.
- **LLM structured output**: highest accuracy on odd phrasings, multilingual, groups, "salt to taste", "juice of 1 lemon"; cost per recipe is small (a few hundred tokens per ingredient list) - roughly cents or below with small models **[U for current pricing; check provider pricing]**; downside is latency, nondeterminism, hallucination (invented quantities).
- **.NET-native**: I know of no mature maintained .NET equivalent of ingredient-parser-nlp **[U]**. Options: (1) write a deterministic regex/grammar parser for the easy 70-80% (number/fraction/range/unit-from-dictionary/trailing comma prep), (2) run ingredient-parser-nlp as a Python microservice, (3) train ONNX/ML.NET model from public datasets (NYT, ingredient-parser's) - heavy.

**Recommended hybrid:** 
1. Deterministic .NET parser: normalize unicode fractions, ranges, parenthesised alt amounts, unit dictionary (with aliases, locale), prep after comma. Emit a confidence score. 
2. If confidence < threshold, unit unknown, or no food found -> batch ONLY those lines (whole ingredient list in one request for context and groups) to an LLM with a JSON schema (strict structured output), include the deterministic guess as a hint. 
3. Validate LLM output: reconstruct text and check numbers in the output appear in the source line (reject invented numbers). 
4. Always keep the original line text in the data model; store parsed fields as a derived layer so re-parsing is possible. Food matching to a canonical food table happens after parsing (separate step, fuzzy + LLM assist).
5. Optional later: Python sidecar for ingredient-parser-nlp as a middle tier.

## 4. Social video import

**How competitors do it.** App-store copy (marketing, unverified) [https://techcrunch.com/2024/11/25/pestle-recipe-app-can-now-save-dishes-from-tiktok]: Pestle takes a share-sheet share of a Reel/TikTok and generates ingredients, steps, nutrition with AI [V from TechCrunch summary]. Other apps (Plum, Pare, Qwikdish etc.) claim AI watches the video, transcribes speech; some rely on caption text [V that claims exist; accuracy of claims not verified]. I found no authoritative technical write-up of ReciMe/Honeydew/Flavorish **[U]**. Mealie's open implementation is concrete evidence [V]: yt-dlp download -> speech-to-text -> LLM with title+description+transcript.

**Typical pipeline [U design]:** (1) metadata/caption/description + hashtags (many creators put the full recipe in the caption or pinned comment), (2) audio -> STT (Whisper/provider API), (3) optional keyframes -> OCR/vision LLM for on-screen text overlays (very common in TikTok recipes), (4) LLM merges into one recipe with a "confidence/inferred" flag per field.

**Legal/technical constraints:**
- Instagram oEmbed [V] https://developers.facebook.com/docs/instagram-platform/oembed : returns embed `html`, `version`, `provider_*`, `type`, `width`; limited to embedding content; "using the metadata or content for other purposes, including analytics, is strictly prohibited"; no private/age-restricted accounts, no Stories; 1,000 requests/hour. Thumbnail availability not confirmed on the page. Token/app-review requirements: page didn't say; I believe a Meta app with Oembed Read feature is required since 2020 **[U]**. Conclusion: oEmbed is for display, not for harvesting caption text for import.
- Server-side scraping of Instagram/Facebook violates their ToS and is aggressively blocked (login walls, rate limiting) **[U - ToS not fetched]**. yt-dlp works intermittently on public TikTok/YouTube/Instagram but is a cat-and-mouse tool and downloading may violate platform ToS; YouTube has an official Data API for captions/description (videos.list description is fine; captions download needs owner auth) **[U]**.
- TikTok has an oEmbed endpoint (title, author, thumbnail) without auth **[U]**.

**Practical, lowest-risk approaches (recommend in this order):**
1. **User-initiated capture**: Web Share Target API [V https://developer.mozilla.org/en-US/docs/Web/Manifest/share_target]: installed PWA appears in the system share sheet; `params` `title/text/url`; use POST+multipart for files (screenshots!). MDN marks it experimental/not Baseline; I believe it is Android/Chromium-only and **not supported on iOS Safari** **[U - verify the compat table]** - so iOS needs an Apple Shortcut, or a native/wrapped share extension, or manual paste.
2. **User-pasted caption/text** and **screenshots/screen-recordings upload** (user owns the file) processed by vision LLM/STT. Legally cleanest.
3. **Public YouTube/TikTok**: fetch description via official API/oEmbed; transcript via yt-dlp is optional, behind a feature flag, self-host only, with a clear risk note.
4. Never promise Instagram URL-only import server-side.

## 5. Document import

**PDF (text-based):** PdfPig (UglyToad.PdfPig, Apache-2.0) extracts words with positions - good for column-aware reading **[U]**. Feed text (or page-by-page markdown) to the LLM. QuestPDF is for generation, not reading. **PDF scanned / photos:** render pages to images (PDFium via PDFiumCore or `Docnet.Core`) **[U]** and send to a vision-capable LLM; or Tesseract OCR (`Tesseract` NuGet) as cheap first pass. Modern vision LLMs generally beat classic OCR for cookbook pages with columns, fractions, and handwriting, and can output structured recipe JSON directly; OCR+LLM is cheaper for large volumes. Handwritten cards: vision LLM only; always require human review.

**DOCX:** DocumentFormat.OpenXml (Open XML SDK, MIT) to read paragraphs, headings, numbering (lists), tables **[U]**; convert to markdown-ish text keeping heading/list structure (headings are useful for splitting multi-recipe docs). `.doc` legacy: out of scope or convert via LibreOffice headless.

**Google Docs/Drive [V]** https://developers.google.com/workspace/drive/api/guides/api-specific-auth : `drive.file` is non-sensitive and grants access only to files the user opens with the app or via the **Google Picker**; `drive.readonly` and `drive` are **restricted** scopes needing restricted-scope verification, and an app that stores/transmits restricted data on servers must pass a **security assessment** (the CASA program; cost/time is substantial - details **[U]**). Restricted scopes are limited to specific app categories. Recommendation: `drive.file` + Picker only. Export a chosen Google Doc via `files.export` to `text/plain`, `text/html`, or `text/markdown` (markdown export was added in 2024 **[U - verify]**), or `application/vnd.openxmlformats-officedocument.wordprocessingml.document` and reuse the DOCX path. Doc >10 MB export limit **[U]**.

**Plain pasted text:** straight to the LLM (and to the deterministic ingredient parser if it looks like a list).

**Multi-recipe documents:** two-pass: (1) segmentation - cheap heuristics (headings, "Ingredients"/"Method" markers, page breaks) or a single LLM call returning recipe boundaries (title + char/page ranges) for long docs, (2) per-recipe extraction. Show a "found N recipes" selection screen; process in a background job with per-recipe status.

## 6. Interchange formats worth supporting

| Format | Notes | Priority |
|---|---|---|
| schema.org JSON-LD | Export as `Recipe` JSON-LD; import is the main web path | Must (import+export) |
| Paprika `.paprikarecipes` | Zip of gzipped JSON per recipe (name, ingredients text, directions, photo base64, categories, etc.) **[U - format details from memory; Paprika help page fetched had no format spec]** | Must import |
| Mealie JSON/zip | Mealie keeps foods, units, step titles [V features page]; also Mealie's migration page | Should import |
| Tandoor ZIP | Tandoor default export (import and export supported in Tandoor) [V] | Should import |
| Recipe Keeper | Exports HTML/zip **[U]**; imported by Mealie/Tandoor [V] | Should import |
| Copy Me That | Export is HTML/zip **[U]**; imported by Tandoor [V] | Should import |
| Nextcloud Cookbook | Folder per recipe with `recipe.json` (schema.org-based) + image **[U]**; Tandoor imports it [V] | Nice (cheap: it is schema.org) |
| Cooklang | Plain-text markup (`@ingredient{qty%unit}`, `#cookware`, `~timer`) - has real ingredient quantities in-step; Tandoor lists Cooklang export as planned [V] | Nice (export good fit) |
| Open Recipe Format (ORF) | YAML-based, sections for ingredients **[U]**; low adoption | Skip / later |
| Meal-Master (MMF) | Legacy text format; Tandoor imports [V]; many old recipe archives | Nice (old archives) |
| RecipeSage | JSON-LD-ish; import+export in Tandoor [V] | Nice |

Design note: internal model should be richer than schema.org (ingredient groups, structured quantities, step groups), with schema.org JSON-LD as the lossy canonical export; import adapters implement `IRecipeImporter` yielding a common `RawRecipe` draft that enters the same review pipeline.

## 7. Recommended pipeline

```
Input (URL | DOM capture | file | text | image | share)
  -> Fetch/Acquire  (SSRF-safe HttpClient -> Playwright tier -> client-side capture)
  -> Snapshot       (store raw HTML/file/screenshot + headers, URL, fetch time, hash)
  -> Extract (deterministic first): JSON-LD -> microdata -> RDFa -> plugin HTML (groups) -> OpenGraph
  -> Score completeness (name, >=2 ingredients, >=1 step, image)
  -> if poor or non-web input: readability/text -> LLM extraction (schema-constrained)
  -> Normalize: durations, yield, instructions flatten/sections, ingredient parse (hybrid, section 3), units, tags
  -> LLM normalization only for gaps (not rewriting author text)
  -> Dedupe: canonical URL, source-URL match, title+ingredient-set similarity (normalized foods, Jaccard/minhash), image perceptual hash
  -> Review screen: side-by-side (source snapshot / draft), per-field diff, confidence flags, "inferred by AI" markers; user edits
  -> Save recipe + link to snapshot + provenance (method, model, version)
```

Practical notes: jobs in a background queue (Hangfire/Channels/Quartz) with SignalR/polling status; store provenance so re-extraction with improved parsers is possible; keep LLM prompts and model version in provenance; strict JSON schema output; cap tokens by stripping scripts/nav before sending HTML.

**Images [mostly U - verify versions/licenses before choosing]:**
- Download hero (largest suitable from `image` array; check Content-Type, size cap, decode-bomb limits, SSRF), store original, generate responsive variants (e.g. 320/640/1280 wide) in WebP and AVIF, plus a **blurhash/thumbhash** placeholder.
- **ImageSharp** (SixLabors): "Six Labors Split License v1.0" [V on repo page]; commercial use for larger companies requires a paid license, free for open source/small orgs (thresholds **[U]** - confirm at sixlabors.com/pricing). Pure managed, WebP yes; AVIF support **not confirmed** (repo page silent) **[U]**.
- **SkiaSharp** (MIT, Google Skia) - fast, WebP/AVIF encode support varies by build **[U]**; native binaries.
- **NetVips** (MIT, libvips binding) - very fast, low memory, excellent for batch/variant generation, AVIF/WebP/HEIF depending on libvips build (prebuilt `NetVips.Native` includes them) **[U]**. Good default pick for a server.
- **Magick.NET** (Apache-2.0) - broadest formats, heavier, larger binaries **[U]**.
- BlurHash: `Blurhash.ImageSharp`/`Blurhash.SkiaSharp` packages or ThumbHash ports **[U]**.
- Recommendation: NetVips for processing (license-clean, quick), blurhash from a 32px downscale; CDN/ImageKit-style on-the-fly resizing is the alternative.

## 8. Copyright

Not legal advice; jurisdiction matters. **US [V]** (https://www.copyright.gov/help/faq/faq-protect.html): "A mere listing of ingredients is not protected under copyright law"; protection may attach where a recipe has "substantial literary expression in the form of an explanation or directions", and to collections like cookbooks. Hence: ingredient lists and bare method facts are generally free; blog prose, headnotes, photos, videos and the specific expressive wording of directions are protected. The EU/UK treat databases and photos separately and moral rights apply **[U]**.

Practical implications:
- **Private storage** (user's personal library, like a bookmark/clipping): generally low risk; keep source URL + attribution; store the user's own snapshot privately. Caching of full pages may be questionable - store minimal extracted structured data plus a private snapshot, not publicly served **[U]**.
- **Sharing with others** (households, public links): share only the factual core (ingredients, quantities, concise steps) and **link to the original**; do not republish the author's photos, headnotes, story text, or videos; encourage "rewrite in your own words" (LLM paraphrase of directions is a gray area - don't present as a copyright workaround). Do not include imported recipes in any public gallery/search without the source owner's consent.
- Honor takedown requests (DMCA agent / EU DSA notice process) if any public sharing exists.
- Respect robots.txt and site ToS on fetching; prefer user-initiated capture; do not circumvent paywalls server-side.
- Keep provenance (source URL, author, license) visible on every imported recipe and in exports.
- Platform content (Instagram/TikTok): ToS and creator copyright both apply; store user-supplied text/transcripts privately and link back **[U]**.

## Source list (fetched)
- https://developers.google.com/search/docs/appearance/structured-data/recipe
- https://github.com/hhursev/recipe-scrapers
- https://github.com/mealie-recipes/mealie/blob/mealie-next/mealie/services/scraper/scraper_strategies.py
- https://mealie.io/documentation/getting-started/features/
- https://docs.tandoor.dev/features/import_export/
- https://github.com/strangetom/ingredient-parser
- https://github.com/nytimes/ingredient-phrase-tagger
- https://developers.google.com/workspace/drive/api/guides/api-specific-auth
- https://developers.facebook.com/docs/instagram-platform/oembed
- https://developer.mozilla.org/en-US/docs/Web/Manifest/share_target
- https://techcrunch.com/2024/11/25/pestle-recipe-app-can-now-save-dishes-from-tiktok
- https://github.com/SixLabors/ImageSharp
- https://www.copyright.gov/help/faq/faq-protect.html
