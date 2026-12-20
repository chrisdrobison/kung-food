# Data

Every data file the app reads, embedded in this assembly as `KungFood.Domain.Data.<file>` (all but `downloads.json`).

| File | Holds | Comes from | Licence | ADR | To change it |
|---|---|---|---|---|---|
| `foods.json` | The food catalogue: id, name, other names, category, aisle, optional scale mode and unsized count | Written by hand for the project | The project's own | [0044](../../../doc/decisions/0044-food-catalogue.md), [0129](../../../doc/decisions/0129-scale-modes-discrete-and-sublinear.md) | Edit it; a catalogue change reaches the database on the next migrator run |
| `food-usda.json` | The reviewed mapping from a catalogue food to a USDA food (`fdcId` and description) | Written by hand, each match checked against the USDA files | The project's own | [0046](../../../doc/decisions/0046-food-weights.md) | Edit it, then run `Generate-FoodData` |
| `food-weights.json` | What a cup, a spoon or one of a food weighs | Generated from USDA SR Legacy by `Generate-FoodData` | CC0 1.0 (USDA) | [0046](../../../doc/decisions/0046-food-weights.md) | Never by hand: change the mapping or the download, run `Generate-FoodData` |
| `food-nutrients.json` | Up to eight nutrients per 100 g of a food | Generated from USDA SR Legacy by `Generate-FoodData` | CC0 1.0 (USDA) | [0153](../../../doc/decisions/0153-nutrition-per-serving.md) | Never by hand: as `food-weights.json` |
| `substitutes.json` | Curated substitutes for a food | Written by hand for the project | The project's own | [0092](../../../doc/decisions/0092-curated-substitutes.md) | Edit it |
| `similar-foods.json` | Groups of foods that do much the same job | Written by hand for the project | The project's own | [0110](../../../doc/decisions/0110-similar-foods.md) | Edit it |
| `downloads.json` | The external downloads below: name, URL, SHA-256, licence, files made from it. Not embedded | Written by hand | The project's own | [0154](../../../doc/decisions/0154-reference-data-in-one-folder.md) | Edit it |

## Downloads

`downloads.json` names each external download and its SHA-256. `./build.ps1 Download-Data` fetches each into `artifacts/downloads/<name>/` (not committed), checks the hash and unpacks it, and skips one it already has. `./build.ps1 Generate-FoodData` runs it, then the [food-weights tool](../../../tools/food-weights/README.md) on the USDA files. Neither runs in `Default`, `Test-Fast`, `All` or CI.

USDA SR Legacy (April 2018) is USDA's final, frozen release, so the generated files change only when the mapping or the script does. To use a newer release, change the URL and hash in `downloads.json`, run `Generate-FoodData` and review the diff.
