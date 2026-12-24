# 0124: The installed app is a share target: a GET to the import page that fills it in

Date: 2026-12-18. Status: accepted.

## Context

Issue 431, part of the share-target work of [plan 03](../plans/03-import.md). A member on a phone finds a recipe in a browser or in a caption and wants it in Kung Food without copying it by hand. The web app is installed as a PWA ([ADR 0011](0011-pwa-shell.md)), and the import by a pressed button already exists ([ADR 0100](0100-importing-the-page-open-in-the-browser.md)).

## Decision

1. **A `share_target` in the manifest, method GET.** Action `/recipes/import`, params `title`, `text` and `url`. A browser that supports the Web Share Target offers the installed app in its share sheet and opens `/recipes/import?title=…&text=…&url=…`.
2. **The page fills itself in and starts nothing.** `sharedImportOf` reads the three parts: the address is `url` if it is `http` or `https`, otherwise the first `http(s)` address in `text`, then in `title` (Chrome on Android sends the page's address in `text`). The words are the text without the address, with the title first when it adds something. An address fills Web address, with the words kept in Pasted text; words alone fill Pasted text. The page then replaces its address with `/recipes/import`, so a reload or Back does not fill it again.
3. **The press is the consent.** The share address is a plain GET that any site can link to, so nothing is imported until the member presses Import recipe, as with the bookmark (ADR 0100).
4. **Signed out and offline need nothing new.** The sign-in guard keeps the path with its query as `redirect`, so the page fills in after signing in. `/recipes/import` is precached and not on the navigation denylist; the press meets the existing offline message.
5. **`check:pwa` holds the manifest to it.** It fails on a manifest without this `share_target`, with POST, or with another action or params, and proves each against a broken copy of the build.

## Costs accepted

1. Only text and links: no files or photos.
2. iOS Safari has no Web Share Target, so nothing appears in its share sheet. The iOS route (an Apple Shortcut or paste) is still to decide.
3. Support is Chromium's for the installed app (Chrome and Edge on Android, ChromeOS and Windows). Browser support was not checked on a real device in this slice; it rests on the specification and on the browser documentation.
4. The shared text, title and address pass through the address bar and the browser's history before the page replaces them.
5. A member who shares a very long text meets the existing refusal at 100,000 characters on the press.

## Not chosen

1. **A POST share target.** It would carry files, but needs a service worker that answers the post, and `generateSW` does not write one; ADR 0011 chose it over a hand-written worker. A POST buys only files, which this slice leaves out.
2. **Starting the import on arrival.** Any site could then add to a household; see ADR 0100.
3. **Telling the member that the page was filled in.** The filled field and the Import recipe button are the whole of it.
4. **A different import for an Instagram, TikTok or YouTube address.** It is imported like any other address.

Added later: see [0181](0181-one-box-to-bring-in-a-recipe.md): what is shared fills the one box, and the button is "Get the recipe".
