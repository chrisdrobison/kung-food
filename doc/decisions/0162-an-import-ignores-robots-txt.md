# 0162: An import ignores robots.txt and reads a caption from the page's description

Date: 2026-12-21. Status: accepted.

## Context

Issue 514. A member imported an Instagram reel by its address and was refused because of the site's robots.txt, which the fetcher honoured ([ADR 0020](0020-guarded-page-fetch.md), decision 6). robots.txt is written for crawlers (RFC 9309). An import is one page, fetched once, because a member asked for it.

The reel would have failed without that rule too. Fetched on 2026-12-21 as `KungFoodImporter/1.0`, it answered 200 with no structured data and only "Log In" and "Sign Up" to see. The whole caption, ingredients and steps included, was in its `description` and `og:description` meta tags.

## Decision

1. **robots.txt is not read**, for a page or for its photo. This replaces decision 6 of ADR 0020. Every other guard stays.
2. **A long description stands in for a page that shows almost nothing.** When the visible text is under 300 characters and the longer of `description` and `og:description` has at least 300, `IReadableText` gives the description, one line to a line. The model reads it and the member confirms it, as with any page text ([ADR 0025](0025-model-fallback-for-imports.md)).
3. **`NotAllowedByRobots` stays as a value** of the two failure enums, because imports that failed before this keep it in their row. Nothing sets it now, and its sentence says to try again.

## Costs accepted

1. A site may not want this, and Instagram's terms do not allow automated collection. The fetcher still names itself and does nothing to get past a block, so such a site can refuse it with a status.
2. Instagram can stop sending the caption at any time. The import then fails as `NothingReadable`, and the member can paste the caption.
3. A caption needs a model to be read. With none available the import fails as `NothingReadable`.
4. The photo of a post is not copied: a photo's address comes only from structured data.

## Not chosen

1. **A setting to honour robots.txt.** Nobody asked for one.
2. **A browser's `User-Agent`.** That is evasion, which ADR 0020 rules out, and the page answers without it.
3. **Always adding the description to the text.** On an ordinary page it repeats the introduction.

Added later: see [ADR 0164](0164-youtube-videos-are-read-with-yt-dlp.md) for a YouTube page, whose full description is read from its script data.
