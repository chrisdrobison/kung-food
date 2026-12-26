# 0193: The Helm chart is published with the images, one chart per image tag

Date: 2026-12-25. Status: accepted. Built by issue 595. Added later: see [ADR 0201](0201-a-github-release-for-each-release-run.md); the workflow also creates a GitHub release.

## Context

The chart ([ADR 0191](0191-a-helm-chart-checked-on-every-change.md)) installed only from a clone, after `helm dependency update`. Its `appVersion`, the default image tag, was raised by hand, so the chart in the repository could name old images, or need images not yet published.

Helm needs a SemVer chart version. Image tags ([ADR 0107](0107-container-images.md)) are `yyyy.MM.dd.N`: four parts, with leading zeros.

## Decision

1. **The Images workflow becomes Release (`release.yml`) and publishes the chart after the images**, in the same job and with the same tag. A failed image push publishes no chart. Only a run from `main` publishes one: Helm takes the newest version by default, so a chart from another branch would reach every reader's next upgrade, migrations included. It goes to `oci://ghcr.io/<owner>/charts/kung-food`, apart from the image `kung-food`.
2. **`./build.ps1 Publish-Chart` does it**: `helm dependency update`, `helm package` with `appVersion` set to the tag, then `helm push`. Without `--registry` it leaves the archive in `artifacts/chart`. The archive holds the Postgres chart, so a reader adds no repository. The workflow signs Helm in with its own `GITHUB_TOKEN`; no secret is stored.
3. **The version is `yyyy.Mdd.N`**: the year, the month and day as one number, the run number. `2026.12.21.2` becomes `2026.1221.2` and `2027.01.05.9` becomes `2027.105.9`. A later tag is always the higher version, so Helm's default of the newest one is right. A tag of any other shape fails the target.
4. **`version` and `appVersion` in the repository's `Chart.yaml` serve only an install from a clone.** They need raising only when a change to the chart needs newer images than the ones named.
5. **`Test-Chart` packages the chart the same way** and installs the archive with no image tag given, so CI proves that a packaged chart runs the images of its tag.

## Consequences

1. The version says when the chart was made, not whether a change breaks a reader's values.
2. A chart fix reaches readers only with the next run of the workflow, which also builds new images.
3. The new package is private on ghcr.io until its owner makes it public, once.
4. A re-run on the same day pushes the same version again over the first, as the images do. A re-run on a later day gets that day's tag, so an old commit would become the newest chart; start a new run instead.
5. GitHub counts runs per workflow file, so the rename starts the run number at 1 again. The date comes first in a tag, so tags and chart versions still rise, except against a run of the old workflow on the same day.
6. A fork's chart still names this repository's images, which `values.yaml` holds.
