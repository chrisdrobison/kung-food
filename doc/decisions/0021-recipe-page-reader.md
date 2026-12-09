# 0021: AngleSharp and a hand-written JSON-LD walker read a recipe page

Date: 2026-12-08. Status: accepted.

## Context

Issue 132, step 3 of the import pipeline ([plan 03](../plans/03-import.md)): turn a page's HTML into an extracted recipe from schema.org JSON-LD first and microdata second, and say how complete it is. Almost every recipe site publishes a Recipe, but in many shapes: inside an `@graph` among SEO nodes, typed as an array, instructions as a string, an array of steps or sections, images as a string, an object or an array, entities and tags inside text. The reader sits behind a port; `DraftImport` calls it ([ADR 0022](0022-import-draft.md)).

## Decision

1. **AngleSharp parses the HTML** (MIT, spec-compliant HTML5). It finds the `<script type="application/ld+json">` blocks and walks microdata. Nothing else in the solution may resolve it (`The_HTML_parser_is_reached_only_through_the_port`).
2. **A hand-written walker over `System.Text.Json` reads JSON-LD.** It does not expand or frame the document; it looks for the Recipe node and reads the properties it needs. A bare `{"@id": ...}` reference is followed to the node with that id, so an author or image that an SEO plugin emits as a reference still resolves.
3. **Tolerance rules.** Every block is tried and one that does not parse is skipped. A top-level array, `@graph`, `mainEntity` and `mainEntityOfPage` are searched; `@type` is a string or an array, with or without a `schema.org` prefix; the first Recipe with a name, an ingredient or a step wins. Ingredients are an array of strings or one string (split at line breaks), with the legacy `ingredients` as a fallback. Instructions are a string (split at line breaks), an array of strings, `HowToStep` (`text`, else `name`), `HowToSection` (its `name` is the section name), `ItemList`, or any mixture, and steps outside a section form unnamed sections in the page's order. An image is a string, an `ImageObject` (`url` or `contentUrl`) or an array of either, first usable one, made absolute against the page address. Durations are ISO 8601; one that cannot be read is absent. Microdata follows the value rules of each element kind and does not descend into nested items except for instructions and the author.
4. **Text is cleaned and never reworded.** Entities are decoded (twice when the first pass leaves one, for `&amp;amp;`), tags are stripped (a break or paragraph tag becomes a space, or a line break when a string is split into steps), whitespace is collapsed and trimmed. Nothing is reordered, merged, deduplicated or dropped except a line that is empty after cleaning.
5. **The reader never throws.** The input is limited (a page of 16 million characters, a JSON-LD block of 4 million, nesting of 64 levels), regular expressions have time limits, and any exception becomes "nothing found". No recipe is `null`; a recipe with only some parts is an `ExtractedRecipe` that `CompletenessScore` marks poor.
6. **The port is synchronous.** `IRecipePageReader.Read(string html, Uri pageUrl)` does CPU work on text it is handed and no I/O, so it has no household and is listed in the household-scope allow-list with that reason.
7. **The completeness score** is a domain type over `ExtractedRecipe`: which of a name, at least two ingredients, at least one step and an image are present. A name, two ingredients and a step are good enough to skip the model fallback; a missing image lowers the score but does not block.

## Not chosen

1. **A JSON-LD processor (JsonLd.Net, dotNetRDF).** Expansion and framing turn the many shapes into one graph, but they need a context loader (a network fetch of `schema.org`, which is blocked or slow and a risk in a server), they rewrite property names, and they fail on the small mistakes sites make. The walker needs about 250 lines and fails softly.
2. **A scraper sidecar (Python recipe-scrapers).** It brings per-site fixes, but also a second runtime, a container and a process boundary for something that is text in, text out. It stays an option if this reader underperforms ([plan 03](../plans/03-import.md), open questions).
3. **A typed schema.org library (Schema.NET).** Its types do not tolerate the string-or-object-or-array shapes without custom converters, and we need the author's strings as they are.

## What is left

1. **Ingredient groups** ("For the sauce") are not in JSON-LD. A later HTML pass over known recipe-plugin containers recovers them (issue 137); the extracted recipe carries a flat list of ingredient lines until then.
2. **Pages with no usable data** go to the model fallback on readable text, only for the gaps (issue 139). The score says when.
3. **RDFa and OpenGraph** are not read. Nor is the `<title>` or the page text.

## Checked against real pages

On 2026-12-08 one recipe page from each of 30 well-known sites was asked for with a plain bot user agent, honouring `robots.txt`. Eight refused the request (403), one disallowed it, six had no recipe on the pages tried, and 15 gave a page. The reader's title, ingredient lines and step count matched an independent reading of the JSON-LD on all 14 pages that had it. Two gaps showed and were closed: `HowToTip` items beside the steps were read as steps (they are now `Notes`), and the Jetpack recipe block marks its directions with the `e-instructions` class and no `itemprop` (the microdata reader now falls back to that class). The pages themselves are not kept; `src/fixtures/recipe-pages/site-*.html` keep their structure with every value replaced.

Sites that refuse a server fetch are the case for the client-side capture in [plan 03](../plans/03-import.md), not for evasion.

## Costs accepted

1. A site that publishes two Recipes (a roundup) gets the first only.
2. A steps string that does not break at line breaks is one step; the reader does not guess at sentences.
3. A microdata property in a plugin's nested markup, such as an ingredient span with an inner `name`, can be read as the recipe's own, as the microdata rules say.
