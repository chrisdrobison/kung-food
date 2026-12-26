# 0201: Each Release run from main ends with a GitHub release

Date: 2026-12-26. Status: accepted. Built by issue 608.

## Context

The Release workflow ([ADR 0193](0193-the-chart-is-published-with-the-images.md)) pushed images and a chart and left nothing in the repository: no git tag, no list of versions, no notes on what changed.

## Decision

1. **A last job creates a GitHub release**, after the images and the chart are pushed. A failed push gives no release. Only a run from `main` makes one, as with the chart.
2. **The release and its git tag are named by the image tag**, `yyyy.MM.dd.N`, on the commit the images were built from, and the release is marked as the latest.
3. **The notes name the images and the chart version**, then GitHub's own list of the pull requests merged since the last release. Nobody writes notes by hand.
4. **`./build.ps1 Publish-Release` does it** with the GitHub CLI and the workflow's own `GITHUB_TOKEN`. Its job alone has `contents: write`. A tag that already has a release is left as it is, so a run can be repeated.

## Consequences

1. The first release lists every pull request so far, since there is no earlier one to count from.
2. The notes are pull request titles. They do not say what breaks.
3. GitHub refuses the release if a workflow file on `main` changed after the run started, since `GITHUB_TOKEN` may not tag such a commit. The images and the chart are then already pushed; run `Publish-Release` by hand on that commit, or start a new Release run.
