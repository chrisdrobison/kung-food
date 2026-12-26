# 0164: A YouTube video is read with yt-dlp when the program is on the PATH

Date: 2026-12-21. Status: accepted. Added later: see [ADR 0200](0200-yt-dlp-in-the-api-image.md), which replaces decision 3; the program is now in the image.

## Context

Issue 517. A YouTube address imported nothing. The page shows only footer links, and its `description` tag is cut to 160 characters. The recipe is often in the full description, or only in what is said.

Tried on 2026-12-21, on three public videos:

1. **The page itself.** It holds the full description in its script data. It also lists the captions, but each caption address answered 200 with an empty body. Their addresses carry `exp=xpe`, which yt-dlp takes to mean that YouTube wants a proof-of-origin token.
2. **The YouTube Data API.** It gives the description for an API key. `captions.download` needs permission to edit the video, so it cannot give the captions of somebody else's video.
3. **yt-dlp 2026.12.12**, on two of the three videos: the full description and the captions, with no token, account or cookie, in about 12 seconds for the two steps below. It asks YouTube's own unpublished API, and says it is YouTube's television or Vision Pro app.

ADR 0020 rules out getting past bot protection by pretending to be a browser. yt-dlp pretends to be another app. That is allowed here, for YouTube only.

## Decision

1. **yt-dlp reads a YouTube address, and nothing else.** This is the one exception to ADR 0020's "no evasion". It covers yt-dlp as it comes: no token, cookies, account or plugins (`--no-plugin-dirs`). Captions that need a token are skipped.
2. **On the PATH is on.** There is no setting. A server without the program reads the page instead.
3. **The program is not in our image.** YouTube changes often and yt-dlp follows: it had 12 releases from late February to mid-December 2026. A self-hoster mounts the file and replaces it without waiting for a release of ours. We also do not redistribute the third-party code bundled in its executables.
4. **It gets a video id, never an address.** `YouTubeAddress` takes the 11-character id from the address, and the library builds the one address yt-dlp is given. An address cannot carry options or name another site, so the address guards of ADR 0020 are not needed around it. The picture is still fetched by the guarded fetcher.
5. **It runs apart from our secrets.** The process gets an environment with the PATH and an empty temporary home only, and arguments as a list, never through a shell. At most two run at once.
6. **Two steps, 40 seconds in all.** The first writes the video's details. We choose one set of captions, and the second step reads those from the saved details without asking for the video again. Captions a person wrote in the video's language come first, then YouTube's own in that language, then written English, then any written.
7. **A failure is never worse than having no yt-dlp.** Captions that fail leave the description. A run that fails or takes too long falls back to the page, whose full description is read from its script data.
8. **The snapshot is the video's details as JSON**, so "Retry with AI" reads the same text without asking YouTube again.
9. **The model still copies word for word** ([ADR 0025](0025-model-fallback-for-imports.md)). A video with no ingredients and no steps found fails as `NothingReadable`.

## Costs accepted

1. It may be against YouTube's terms, and YouTube may block a server's address that asks often.
2. It will stop working from time to time until the program is replaced.
3. An import of a video takes longer than one of a page, up to 40 seconds before the page is tried.
4. A spoken ingredient ("a large pot of salted water") is seldom an ingredient line word for word, so ingredients that are only spoken are patchy. A rule for speech is the next slice.
5. A long video is cut at the 24,000 characters a model is sent.
6. yt-dlp calls reading YouTube without a JavaScript runtime deprecated. The one video tried without a runtime gave the same captions.

## Not chosen

1. **A setting for the program's path or an on/off switch.** One more thing to manage, and the PATH says both.
2. **The program in our image.** See decision 3. It can still be added: the library would not change.
3. **The unpublished API from our own code.** We would have to follow YouTube's changes ourselves.
4. **A plugin that makes proof-of-origin tokens.** It answers YouTube's bot check, which is a further step than this exception.
5. **The transcript panel through the import bookmark** ([ADR 0100](0100-importing-the-page-open-in-the-browser.md)). It needs the member to open the transcript first, and does not work from a shared link.
6. **Downloading the sound and turning it into text.** Heavier, and most videos have captions.
