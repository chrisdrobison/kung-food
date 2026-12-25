# 0192: A large household is generated on request

Date: 2026-12-25. Status: accepted.

## Context

The sample data ([0170](0170-sample-data-goes-through-the-api.md)) has 17 hand-written recipes. The owner wants to see how the app performs with 1000, in numbers chosen each time, and asked whether the pictures call for Git LFS.

## Decision

1. **A command on the `sample-data` resource**, "Generate recipes", whose pop-up asks for the recipes, the cookbooks and the share of recipes with a photo. `Start` still adds the hand-written data.
2. **A household of its own** (`max@sample.test`), beside the hand-written ones.
3. **Recipes are combined from written parts**: a main, a side, a flavor and a kind of dish. Recipe number 7 is the same in every run, so the number asked for is a total and a later run adds the rest.
4. **The generator makes an ordinary sample set**, which the existing fillers send through the public API.
5. **The 14 photos are used again**, and nothing goes to Git LFS.

## Why

1. Aspire draws the pop-up from the command's declared arguments, checks them, and gives the CLI the same options.
2. The small household stays readable, and the two can be compared.
3. No model call, no large file in the repository, and no two recipes with one title.
4. Each recipe's photo is stored and served under its own address, so a repeated picture costs the server and the browser what a new one does. The sample photos are under 5 MB; `doc/screenshots` is about 155 MB of the 179 MB of tracked images, and that is not yet a problem.

## Costs accepted

1. The list looks repetitive, and some combinations are odd to eat.
2. Asking for fewer removes nothing: remove the volumes.
3. The share of photos is exact for each hundred recipes and close for other numbers.
