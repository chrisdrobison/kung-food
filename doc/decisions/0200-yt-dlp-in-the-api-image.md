# 0200: yt-dlp is in the API image, at a version this repository names

Date: 2026-12-26. Status: accepted. Built by issue 608. Replaces decision 3 of [ADR 0164](0164-youtube-videos-are-read-with-yt-dlp.md).

## Context

ADR 0164 left yt-dlp out of the image: it changes often, and its executables bundle third-party code. So a server read a video's transcript only after its owner had downloaded a program and mounted it, and a Helm install had no described way to do that.

## Decision

1. **The API image carries yt-dlp's own Linux executable**, at `/app/tools/yt-dlp`. The migrator image does not. The image is still built by the SDK with no Dockerfile ([ADR 0107](0107-container-images.md)): the file is part of the API's published output when `IncludeYtDlp` is true, which `Publish-Images`, `Test-Compose` and `Test-Chart` set. `Publish-Web` and a plain build do not download it.
2. **The version and its SHA-256 are in `YtDlpProgram.targets`** in the data source's project, for x64 and arm64. A download that does not match fails the build. The same commit always gives the same program, and a change of version is a pull request that CI checks.
3. **`/app/tools` is last on the image's PATH.** A file mounted at `/usr/local/bin/yt-dlp` is found first, so a self-hoster can still take a newer version without waiting for a release of ours.
4. **The licences go with it**, in `/app/tools/yt-dlp-third-party-licences.txt`. yt-dlp is in the public domain (Unlicense), and its executable as a whole is GPL version 3 or later, which this repository's AGPL version 3 allows. That file says where the source is.
5. **`Test-Compose` runs `yt-dlp --version` in the API container**, so CI proves that the program is found and starts as the app's user. No test asks YouTube.

## Consequences

1. The image is about 41 MB larger.
2. YouTube imports lose the transcript when YouTube changes, until the version is raised and Release is run, or the self-hoster mounts a newer file.
3. Every server that runs the image now reads YouTube this way. The cost ADR 0164 accepted, that YouTube may object or block the address, was the self-hoster's choice and is now the default.

## Not chosen

1. **The newest yt-dlp at each release.** It would be fresher, but an unreviewed program would go straight into the image.
2. **Python and yt-dlp's small Python file.** It needs a Dockerfile or a base image of our own.
