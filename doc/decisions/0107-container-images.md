# 0107: Container images, built by the SDK and pushed to GitHub's registry by hand

Date: 2026-12-18. Status: accepted. Added later: see [ADR 0192](0192-the-chart-is-published-with-the-images.md); the workflow is now Release (`release.yml`) and publishes the Helm chart too.

## Context

Deployment needs something a host can run. `Publish-Web` already makes one process that serves the API and the web app from one origin ([ADR 0066](0066-pre-generated-handler-code-in-production.md)); the migrator must run to completion before it starts. Where it will run is still open (roadmap, decisions needed 3 and 4), so the image must not assume a host.

## Decision

1. **The .NET SDK builds the images; there is no Dockerfile.** `dotnet publish -t:PublishContainer` puts the published output on Microsoft's `aspnet` base image, runs as a non-root user and listens on 8080. The SDK pushes straight to a registry, so a push needs no Docker. The API's publish still builds the web app into `wwwroot` and compiles the pre-generated Wolverine code in.
2. **Two images with one tag.** `kung-food` is the API with its web app. `kung-food-migrator` runs the migrations and exits; a deploy runs it first. They are built from the same commit and share the tag, so a deploy pairs them by tag.
3. **The tag is `yyyy.MM.dd.N`.** The UTC date the build ran, then GitHub's run number for the workflow, joined by dots: `2026.12.18.42`. A run on a machine has run number 0. There is no `latest` tag, so a deploy always names the build it runs.
4. **One target builds them.** `./build.ps1 Publish-Images` runs `Generate-Code`, then publishes each image. `--tag` overrides the tag; `./build.ps1 Image-Tag` prints the tag it would give now. `--registry` and `--repository-prefix` push them (the prefix is lower-cased, as registries require); without them, the images go to the local Docker. Each image is labelled with its title, description, version (the tag), repository and commit. The repository label links a GitHub package to this repository.
5. **The GitHub container registry, pushed by hand.** `.github/workflows/images.yml` runs only from Actions, Run workflow, on the branch chosen there. A first job runs `Image-Tag`; the publish job is named after that tag (`Publish 2026.12.18.42`) and calls the target with it, `--registry ghcr.io` and the repository owner, and pushes with the workflow's own `GITHUB_TOKEN` (`packages: write`), which the SDK reads from `DOTNET_CONTAINER_PUSH_REGISTRY_UNAME` and `_PWORD`. The run itself is titled `Images #42`, since GitHub fixes a run's title when it starts. No secret is stored. One run at a time; a second waits.

## Consequences

1. The images are `ghcr.io/<owner>/kung-food` and `ghcr.io/<owner>/kung-food-migrator`. A new GitHub package is private until it is made public in its settings, so a host needs a token with `read:packages` to pull one. (Added later: both packages are now public; see [ADR 0118](0118-a-compose-file-checked-on-every-change.md).)
2. The workflow does not run the tests; CI already ran them on the commit. Building from a branch that CI has not passed is the person's choice.
3. A re-run of the same workflow run keeps its run number, so on the same day it pushes the same tag again over the first.
4. The image has no Docker-only steps to keep in step with the project files. A base image or port change is an MSBuild property (`ContainerBaseImage`, `ContainerPort`) in the project.
