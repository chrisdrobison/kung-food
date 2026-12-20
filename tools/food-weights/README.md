# food-weights

Builds `src/KungFood.Domain/Data/food-weights.json` (what a cup, a spoon or one of a food weighs, [ADR 0046](../../doc/decisions/0046-food-weights.md)) and `src/KungFood.Domain/Data/food-nutrients.json` (up to eight nutrients per 100 g, [ADR 0153](../../doc/decisions/0153-nutrition-per-serving.md)) from USDA data. The outputs are derived: never edit them by hand, rerun the script.

## Source

USDA FoodData Central, SR Legacy (April 2018), public domain (CC0 1.0): `FoodData_Central_sr_legacy_food_csv_2018-04.zip` from `https://fdc.nal.usda.gov/fdc-datasets/`, SHA-256 `b80817294b8850530aaedf2e515c02593b1824f763a0ff356e5c2081643e6fd0`. `./build.ps1 Download-Data` fetches and unpacks it into `artifacts/downloads/usda-sr-legacy/`; the script reads `food.csv`, `food_portion.csv`, `nutrient.csv` and `food_nutrient.csv`. The files are not checked in.

## Run

```
./build.ps1 Generate-FoodData
```

That downloads the zip once (`Download-Data`), then runs the tool on the unpacked folder. Neither target is part of `Default` or `All`. The tool's tests run with `./build.ps1 Test-FoodWeights`. The manual form, on any unpacked folder:

```
dotnet run --project tools/food-weights -- <usda folder>
```

Options: `--mapping <file>` (default `src/KungFood.Domain/Data/food-usda.json`), `--catalogue <file>` (default `src/KungFood.Domain/Data/foods.json`), `--out <file>` (default `src/KungFood.Domain/Data/food-weights.json`), `--nutrients-out <file>` (default `src/KungFood.Domain/Data/food-nutrients.json`). Exit 0 on success, 1 when the mapping does not fit the data, 2 on bad arguments. It prints how many rows it read, kept and dropped, by reason, and how many foods have each nutrient. Both files are built before either is written.

## What it does

1. Reads the mapping: catalogue food id, USDA `fdcId` and the USDA description copied from `food.csv`.
2. Fails when an id is not in `food.csv`, when a description differs from the mapping's, when a food is not in the catalogue or is mapped twice.
3. Reads each mapped food's rows in `food_portion.csv` and the `modifier` text of each into a measure (`cup`, `tbsp`, `tsp`, `floz`, a size or a piece word), an optional preparation, an amount and grams, against the fixed lists in `KungFood.Kitchen` (`PortionMeasures`, `PortionPreparations`). A row it cannot read with certainty is dropped and counted.
4. Keeps one portion for each measure and preparation, preferring the amount-1 row.
5. Writes foods sorted by id, portions sorted by measure then preparation, numbers as exact decimal strings, `\n` line endings: the same input gives the same bytes.
6. Nutrients: checks that `nutrient.csv` gives each of the eight ids (`1008` Energy KCAL, `1004` Total lipid (fat) G, `1258` Fatty acids, total saturated G, `1005` Carbohydrate, by difference G, `1079` Fiber, total dietary G, `2000` Sugars, Total G, `1003` Protein G, `1093` Sodium, Na MG) with that name and unit, and fails otherwise. For each mapped food it copies the `amount` of each of those nutrients from `food_nutrient.csv` as written (a plain non-negative decimal, else it fails; two rows for one nutrient fail), and leaves out a nutrient with no row: unknown, never zero. Foods are sorted by id and nutrients are in the order of a label (`calories`, `fat`, `saturatedFat`, `carbohydrate`, `fiber`, `sugars`, `protein`, `sodium`).

## Changing the mapping

Edit `food-usda.json` after looking at the USDA data (search `food.csv` for the description; check `food_portion.csv` for the portions), copy the description exactly, and rerun. Leave a food out when no USDA food is clearly the same. `tests/KungFood.FoodWeights.Tests` runs this logic on a tiny invented USDA-shaped folder and needs no download.
