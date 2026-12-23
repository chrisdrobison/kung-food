# 0151: Printing a cookbook: a server-rendered print page in a new tab, and the browser's own print dialog makes the paper or the PDF

Date: 2026-12-20. Status: accepted.

## Context

Issue 494, the printable cookbook item of epic 35, on top of [ADR 0041](0041-cookbooks.md), [ADR 0101](0101-sections-in-a-cookbook.md) and the static rendering of [ADR 0097](0097-a-public-page-for-a-cookbook.md). A member wants a cookbook on paper, or as a PDF to keep or send, with a title page, a contents list and a page for each recipe.

## Decision

1. **A page, not a file.** `GET /api/households/{householdId}/cookbooks/{cookbookId}/print`, with `?photos=false` to leave the photos out, answers `text/html`. The browser's print dialog prints it or saves a PDF. The server makes no PDF.
2. **Access** is the household member policy of every household endpoint, and the page needs the signed-in member's session. A cookbook the household does not have, also one shared with it, is `no-such-cookbook` (404 problem). Printing a shared cookbook is not built.
3. **The use case** is the query `PrintCookbook`, handled in `CookbooksHandlers`. It answers the cookbook and the current version of every recipe in the cookbook's one order, with each photo only when ready. The recipes come from one new port method, `IRecipeRepository.ListByIdsAsync` (a split query), and the photos from one list, never a read per recipe: a cookbook holds up to 500.
4. **Server-rendered Razor components**, in `src/KungFood.Web/PrintPages/`, rendered by `PublicPageRenderer` as the public pages are. What both pages show of a recipe (facts, ingredient and step groups, the source) is `PublicPages/RecipeParts`, one copy.
5. **The page:** a bar hidden when printed (a Print button, a link that toggles the photos, one line on saving a PDF); a title page with the name, the description and the recipe count; a contents list with each recipe's number and title linked to `#recipe-<n>`; then each recipe on its own page. Recipes are numbered 1 to N in the cookbook's order, those in no section first, and a section's name is a heading above its first recipe and over its recipes in the contents. Empty sections are left out. Every line is as it was written: no scaling, units, weights, tags, cook log or food marks, and a source is plain text, "From <host>".
6. **Print styles** are black on white whatever the colour scheme, `@page { margin: 18mm }` with the paper size left to the printer, ingredients beside the method from 48rem, no break inside an ingredient line, a step or the title with its facts, and a photo at most 8 cm high.
7. **Photos** are one WebP variant per recipe (the smallest with an edge of at least 640, else the largest) from the household's own photo endpoint, loaded eagerly because a lazy image may not be there when the dialog opens.
8. **Headers** are those of the public pages, `X-Robots-Tag: noindex, nofollow`, `Referrer-Policy: no-referrer`, `X-Content-Type-Options: nosniff` and `Cache-Control: private, no-cache`, and a content security policy that allows the one inline stylesheet and the one inline script (the Print button's) each by its hash: `default-src 'none'; img-src 'self'; style-src 'sha256-...'; script-src 'sha256-...'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`. Razor encodes every value.
9. **The menu** of the cookbook page has "Print" after "Share" when the cookbook holds a recipe; it opens the address in a new tab. Online only, as cookbooks are.

## Costs accepted

1. The page is opened by address, so a signed-out visitor sees the problem document, not the sign-in page.
2. Every recipe's text is in one page, so a cookbook of 500 recipes is a large answer.
3. Browsers differ in how they break pages and in the margins they allow; the contents have no page numbers.
4. The Print button needs an inline script, so the policy names its hash; changing the script changes the hash.

## Not built

Printing a shared cookbook, the public page's print, printing one recipe, a PDF made on the server, page numbers in the contents, a running header or footer, choosing recipes or sections, scale, units or weights, a cover photo, two recipes to a page, an MCP tool.

Added later: printing one recipe is built, see [ADR 0168](0168-printing-a-recipe.md).

## Not chosen

1. **A PDF made on the server with a library.** A dependency, fonts and a layout engine for what the browser already does, and a file that is a second copy of the recipes.
2. **A page of the web app that fetches each recipe.** Up to 500 requests, a page that is not ready when the dialog opens, and print styles fighting the app's own.
3. **Page numbers in the contents with `target-counter`.** Browsers do not support it.
