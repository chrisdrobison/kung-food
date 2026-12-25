# Sample data

Fills the running system with believable households, so every feature has something to show: recipes with photos, eaters, cookbooks, one cookbook shared from a second household, a cook log, three weeks of meals, a pantry, a shopping list and a menu. It uses only the public HTTP API, with a password, and calls no model ([ADR 0170](../../doc/decisions/0170-sample-data-goes-through-the-api.md)).

## Start it

Start the system (`./build.ps1 Run`), then start the `sample-data` resource in the dashboard. It never starts by itself. Its console log says what it added, and its `Open the app` link opens the web app.

From a terminal, while the system runs:

```
aspire resource sample-data start --apphost src/KungFood.AppHost/KungFood.AppHost.csproj
```

It refuses any API that is not on this machine.

## Generate a large household

To see the app with many recipes, use `Generate recipes` on the `sample-data` resource in the dashboard. A pop-up asks for the recipes (10 to 5000), the cookbooks and the percentage of recipes with a photo; tags and cook log follow the recipes ([ADR 0192](../../doc/decisions/0192-a-large-household-generated-on-request.md)). 1000 recipes with 800 photos took about 3 minutes on the owner's Mac.

```
aspire resource sample-data generate-recipes --apphost src/KungFood.AppHost/KungFood.AppHost.csproj -- --recipes 1000 --cookbooks 20 --photo-percent 80
```

The numbers are totals: 1000 after 200 adds 800. Fewer removes nothing.

## Sign in

The accounts are `sam@sample.test` (the household with the data) and `alex@sample.test` (the one that shares a cookbook). The password is written in [`Data/households.json`](Data/households.json) and nowhere else. The generated household is `max@sample.test`, with its password in [`Data/large-household.json`](Data/large-household.json). On a new system Sam is the first account, so Sam is its admin.

## Run it again

A run adds only what is missing: an account, a recipe with a new title, a cookbook, eater or menu with a new name, stock for an empty pantry location, the list when it is empty, a week with no meals and the log of a recipe never cooked. So a run in a later week plans that week, and a run that stopped half way can be repeated. A week it had partly planned stays as it is.

To start over, stop the system and remove its volumes ([AppHost rules](../../src/KungFood.AppHost/README.md#rules)).

## Change the data

`Data/recipes.json` and `Data/households.json`, with photos (JPEG) in `Data/photos/`, where [`SOURCES.md`](Data/photos/SOURCES.md) says where each came from. The fields are the types in [`Model/`](Model/); an unknown field stops the run.

- `Data/large-household.json` holds the parts that generated recipes are combined from. Adding, removing or reordering a part changes which recipe each number gives, so a household generated before gets new recipes beside its old ones.
- Dates are relative to the day of the run: `daysAgo`, `daysAhead`, and `weekOffset` with a weekday.
- A quantity is a string: `"2"`, `"1/2"`, `"1 1/2"`. A count such as cloves has no `unit`.
- In a step, `[words](ref)` or `[words]` links to the ingredient line with that `ref` (its `food` when it has none).
