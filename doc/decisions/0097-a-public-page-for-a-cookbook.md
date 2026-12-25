# 0097: A public page for a cookbook: a link in the path opens a server-rendered page that needs no account and no script

Date: 2026-12-16. Status: accepted.

## Context

Issue 370, the fourth slice of epic 27, on top of [ADR 0041](0041-cookbooks.md) and [ADR 0094](0094-sharing-a-cookbook-with-a-household.md). A member wants to hand a cookbook to someone with no account, in a message, and have the link preview. [ADR 0060](0060-calendar-feed.md) already has an anonymous read by a secret; [ADR 0042](0042-export.md) has the recipe's JSON-LD; [ADR 0065](0065-household-scoping-without-row-level-security.md) says how a row is found before its household is known; [ADR 0033](0033-recipe-photos.md) says what a ready photo is.

## Decision

1. **One link per cookbook.** `PublicCookbookLinks` holds the household, the cookbook (the key), the token, who made it and when; it cascades from the cookbook. It is off until a member of the household that has the cookbook turns it on, and any member may turn it on or off. Turning on a link that is on answers the same link, also when two members do it at once (an insert that does nothing on a conflict, then a read). Turning off deletes it, so the page is gone at once and turning it on again makes a new token. Deleting the cookbook deletes it. It does not expire and is not in the household export.
2. **The address is `/c/<token>`**, the token being `UrlSafeToken` (32 random bytes as 43 characters). The server renders the page, so the token has to be in the path. The owner's endpoints are `GET`, `PUT` and `DELETE /api/households/{householdId}/cookbooks/{cookbookId}/public-link`; the API gives the path and the web app adds its own origin. A cookbook the household does not have, also when it is shared with it, is `no-such-cookbook`.
3. **The token itself is stored**, not its hash, so the share dialog can show the link again. The calendar feed shows its address once and keeps a hash; here whoever reads the database already has the recipes the link opens, so a hash would protect only what is added later, and cost the feature.
4. **Reading is anonymous and finds the household by the token.** `PublicCookbookLinkRepository.FindByTokenAsync` is the one method that ignores the household filter; it returns the household and cookbook, and every later read uses the existing ports with that household id (`CookbookRecipes`, `RecipePhotoImages`). A text not shaped like our token is refused without a database read. Unknown, turned off, deleted, and a recipe not in the cookbook now are one refusal, `NoSuchPublicPage`.
5. **What is shown** starts from `SharedRecipe`: no tags, cook log, versions or how it came in; only the web address is kept, and linked only for `http` and `https`, as "From <host>" with `rel="noopener noreferrer nofollow"`. The household's name and eaters are not shown and no food is marked. Every value is as it is now; the yield is the recipe's own text (`RecipeScaling.YieldText` at a factor of one). Only a photo that is ready is shown.
6. **The recipe's JSON-LD** is `RecipeJsonLd` with its `kungFood` extension left out and the photo's absolute address given; the export's bytes do not change. The writer's encoder escapes `<`, `>` and `&`, so the text cannot close the page's script. It holds no ids, tags or provenance beyond the source address.
7. **Server-rendered Razor components.** `src/KungFood.Web/PublicPages/` has components rendered by `HtmlRenderer` to static HTML: no interactivity, no script, no `blazor.js`. The framework encodes every value, so a title, step, note or cookbook name holding HTML is text. The only raw markup is our one stylesheet and the JSON-LD from the writer.
8. **Headers.** Every page sends `X-Robots-Tag: noindex, nofollow` (and the meta tag), `Referrer-Policy: no-referrer`, `X-Content-Type-Options: nosniff`, `Cache-Control: private, no-cache` and `Content-Security-Policy: default-src 'none'; img-src 'self'; style-src 'sha256-...'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`, the hash being that of the stylesheet text actually sent. A refusal is one 404 page, "This page is not here" and "The link may have been turned off.", with `no-store`. Anything else under `/c/` is that page too, and `/c/` is left out of the single-page app's fallback, its service worker's fallback and the dev proxy; `/cookbooks` is not. `HEAD` answers as `GET`.
9. **Link previews.** Open Graph and Twitter card tags give the title, a description (the cookbook's own, else its recipe count; for a recipe its yield, total time and ingredient count), the address and the photo's WebP variant with the largest edge of at most 1280, or the smallest there is. The cookbook's photo is that of its first recipe that has one. Absolute addresses use the first of `Passkeys:Origins`, never the request's Host.
10. **The share dialog** has two sections, "Another household" as before and "Public page": off, a button "Turn on"; on, the link, "Copy link", "Open page" in a new tab and "Turn off", which asks first. Online only.

## Costs accepted

1. The token is in access logs and in the browser history of whoever opens it.
2. Anyone with the link can pass it on, and nothing tells the household who has.
3. Preview services and browsers keep what they already fetched; turning the page off does not recall it, and a photo already seen stays in a cache for up to a year.
4. Any member may turn it on, not only an owner. They can already export every recipe.
5. A household that may edit a shared cookbook ([ADR 0095](0095-editing-a-shared-cookbook.md)) changes what the public sees without being told.
6. No rate limit. A token is 256 bits, so guessing is not the worry; load is.

## Not built

A public link for one recipe, an expiry date, choosing what is shown, how often it was read, saving a copy from the page, scaling or units, cook mode, a mark on the cookbook that it is public, an MCP tool, comments and the activity feed.

## Not chosen

1. **Hashing the token.** See decision 3.
2. **The token after `#`, as in a share link.** A server that renders the page is never sent it.
3. **The household's name on the page.** The link can be passed on to anyone, and a household name is more than the cookbook's author chose to publish.
4. **Leaving out `noindex` because the page carries JSON-LD.** The JSON-LD is for apps that import a recipe from a page someone gave them, not for a search engine to list a private household's cookbook.
5. **Building the HTML from strings.** Razor components encode by default; a string builder encodes only where someone remembered to.
6. **A client-rendered page.** A message preview, a browser with no script and a search crawler all see nothing.

Added later: the page shows the recipes under their section's heading, see [0101](0101-sections-in-a-cookbook.md).
Added later: the household's own print page reuses the renderer, see [0151](0151-printing-a-cookbook.md).
Added later: the page has the app's look, the fonts from `/c/fonts/`, the cookbook's chosen picture and its preview, and times on the cards, see [0189](0189-the-public-page-in-the-apps-look.md).
