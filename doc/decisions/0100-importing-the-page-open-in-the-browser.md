# 0100: The page open in the member's browser is handed over by a bookmark, in a tab we own

Date: 2026-12-17. Status: accepted.

## Context

Issue 376, part of the browser route of [plan 03](../plans/03-import.md). The server fetches a page by address ([ADR 0020](0020-guarded-page-fetch.md)) and is refused by some sites (robots.txt, a bot wall, an error status) and by pages that need the member signed in. The member's own browser already has the page. The page must reach the import without the server fetching it, and a page sent by another site must never put anything into a household without the member's yes.

## Decision

1. **A bookmark, not an extension first.** The import page offers "Import to Kung Food", a `javascript:` address the member drags to the bookmarks bar, or copies as a code where there is no mouse. It works in every browser that runs bookmarks, with no store review, no permission prompt and no code to keep per browser. An extension and the phone share sheet stay later work. (Added later: the phone share sheet, see [0124](0124-sharing-to-the-installed-app.md).)
2. **A tab and `postMessage`, not a request from the page.** The bookmark runs in the recipe page, opens `/recipes/import/from-browser` of Kung Food in a new tab and answers one word from it with the page. A cross-site `fetch` from the recipe page would need CORS on our API and would meet the site's `connect-src`; a form post would need a `SameSite` change on our cookie and would meet the site's `form-action`. A message between two windows needs neither: no CORS, no cookie change, and the site's content security policy does not apply to a bookmark's message.
3. **Three checks, then the press.** Our page accepts a message only when (a) its `source` is `window.opener`, (b) the address the page names is `http` or `https` and has the same origin as the message's `origin`, which the browser sets and the page cannot forge, and (c) the data has the expected shape. The bookmark in turn answers only the window it opened, from our origin, to the one word `kungfood:ready`, and sends to our origin. Nothing is sent to the server until the member presses "Import recipe" under "Import this page?", which names the page's title and host. That press is the defence against a hostile site that opens our page and posts a page into the household.
4. **Cleaning is in our page.** The bookmark is minimal because an installed bookmark can never be updated. It sends the page's outer HTML; `cleanPage` in our page removes what is not the recipe's data or text (scripts other than JSON-LD, `style`, `svg`, `iframe`, `object`, `embed`, `canvas`, `template`), what the member typed (`input`, `select`, `textarea`) and inlined `data:` images, with an inert `DOMParser`. The page reader keeps working on what is left: it reads JSON-LD, microdata and the recipe plugins' markup.
5. **The import is a web address import with a snapshot we were given.** `StartPageImport(url, html)` takes the address through `ImportRules.ParseSource`, drops its `#` part, refuses a blank page (`import-page-invalid`, 400) or one over 5 MB (`ImportRules.PageMaxBytes`, `import-page-too-large`, 413), keeps the HTML as the household's blob and records an import of kind `Url` that is already `Fetched`, with that address as both the source and the snapshot's final address. `DraftImport` follows as for a fetched page. No new kind, no new status and no migration. The endpoint is `POST .../imports/pages`, multipart with `url` and `page`. The server never fetches the page; the photo the draft names is still fetched by the server, as for any page, and may be refused.

## Costs accepted

1. A site that sends `Cross-Origin-Opener-Policy: same-origin` cuts the link between the tabs, so no page arrives. The member is told so and offered to paste the text.
2. "Try again" on an import that came this way fetches by the server, as for any address, and fails again for the same site.
3. Text inside frames is not sent: only the document the bookmark ran in.
4. The address is kept with its query, as the page had it.
5. The import does not say that it came from the browser; it looks like any import by address.
6. A browser or a site that blocks `javascript:` addresses, or pop-ups, cannot use it; the bookmark asks to allow pop-ups.
7. Not verified in Safari and Firefox; the journey runs in Chromium.

## Not chosen

1. **A browser extension first.** More reach (frames, no pop-up, no `javascript:` block) and much more to build and keep: one per browser, store review and updates. It can come later behind the same endpoint.
2. **A cross-origin `fetch` or form post from the recipe page.** Needs CORS or a `SameSite` change and runs into the site's own content security policy.
3. **Sending the page at once.** Any site could then add to a household. The press is the point.
4. **Cleaning in the bookmark.** It cannot be changed after it is installed.
5. **A new import kind.** The pipeline after the fetch is the same; the kind would only be a label ([ADR 0027](0027-importing-pasted-text.md) needed one because there was no address).

Added later: see [0181](0181-one-box-to-bring-in-a-recipe.md): the bookmark is "Send to Kung Food", offered in a panel at the foot of the import page.
