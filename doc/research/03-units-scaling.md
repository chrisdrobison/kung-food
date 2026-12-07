# 03 - Units, Scaling, Conversion, Density, Substitution, Nutrition, Barcodes

Research date: 2026-12-06. Legend: **[V]** verified by fetching the cited page this session; **[U]** unverified (from memory / secondary source / not reachable). Treat every [U] as a hypothesis to test before it drives design.

---
## 1. How existing tools handle "human-friendly" scaling

### 1.1 What could be verified
| Tool | Finding | Status |
|---|---|---|
| Cooklang | Quantity `=` prefix locks an amount (`@salt{=1-2%tsp}` never scales); ranges scale both ends (`2-3 cloves` x2 = `4-6`); optional ingredients scale like required; no non-linear rules and no unit-promotion rules in the spec; units are just strings, no rounding. https://cooklang.org/docs/spec/ | [V] |
| Paprika | A competitor's test (biased source) claims Paprika scales only the first measurement ("1 cups (4 ounces; 113g)" - alternates not scaled) and fails compound forms ("1/2 cup + 2 tbsp"). Paprika does have a "scale + convert" feature. https://www.deglaze.app/blog/recipe-scaling-done-right | [V] that the claim exists, [U] that it is accurate |
| Mizen (small OSS app) | Scales first, then converts to the target unit system; uses a fixed fraction list (1/8, 1/3, 2/3 ...). https://www.mintlify.com/parse-n-plate/mizen/features/ingredient-scaling | [V] |
| CACFP teaching memo | Practical rule: round 0.72 cup up to 3/4 cup (round to nearest measuring-cup size). | [V] |

### 1.2 Could not be verified (searches returned nothing authoritative)
Mela, Crouton, Tandoor, Mealie, KitchenOwl, NYT Cooking, King Arthur (recipe scaler), Serious Eats. From general knowledge only **[U]**:
- Tandoor: has a Unit/Food model with `UnitConversion` rows (base unit, converted unit, optional per-Food conversion = density). Docs URL guessed (`docs.tandoor.dev/features/unit_conversion/`) returned 404; verify in the repo (`TandoorRecipes/recipes`, `cookbook/models.py`). Scaling in UI is linear with decimal display; no practical-measure snapping **[U]**.
- Mealie: parses with the `ingredient-parser` NLP model; stores quantity as float, displays fractions via a simple rounding; scaling is linear **[U]**.
- Paprika/Mela/Crouton: linear scale, fraction display with small denominators, unit conversion toggles; none are known to do compound promotion ("1 cup + 2 tbsp") well **[U]**.
- NYT Cooking / King Arthur: show scaled amounts, but King Arthur pushes weights (grams/oz) alongside volume as the primary fix for scaling error **[U]**.
- Takeaway: **nobody in the open-source space appears to ship a good practical-measure algorithm.** This is a genuine differentiator; the algorithm in section 1.4 is ours to design and test.

### 1.3 Libraries (any language)
- **fraction.js** (JS), **Fractions** (.NET): exact rational arithmetic. Fractions NuGet 8.3.2, MIT, net8.0/netstandard2.0/2.1, no dependencies, parses "n/m", `FromDoubleRounded` available. https://www.nuget.org/packages/Fractions [V]
- **js-quantities / convert-units / pint (Python)**: general physical-unit libraries. They convert correctly but have no notion of "kitchen measure snapping" or promotion **[U]**. Pint is the best model for a unit registry with contexts (a pint "context" is the idiomatic way to model density-based volume<->mass conversion) **[U]**.
- Recipe-parsing libraries (not scalers): `ingredient-parser` (Python, used by Mealie), `ingredient-phrase-tagger` (NYT CRF) **[U]**.
- `recipe-scaler`, `sharp-cooking`: could not be located; assume they do not exist as maintained, notable libraries **[U]**.

### 1.4 Best algorithm (synthesised; design proposal, not an existing implementation)
Principles:
1. Store exact rationals in a canonical base unit (mL for volume, g for mass, count). Never floats. Scale in exact arithmetic.
2. **Format-time** pipeline: scaled exact value -> choose unit -> choose measure(s) from a candidate set -> render. The stored recipe is never mutated by display rounding.
3. Snap error tolerance is relative, per ingredient class; the choice among candidates minimises (error, number of measures, "ownership" penalty).

Candidate measure sets (US customary, volume; all exact rationals in tsp):
- tsp: 1/8, 1/4, 1/2, 3/4, 1 (then 1 1/4, 1 1/2, 1 3/4, 2, 2 1/2; promote at 3 tsp)
- tbsp: 1/2, 1, 1 1/2, 2 ... (1 tbsp = 3 tsp; promote to cup at >= 4 tbsp = 1/4 cup)
- cup: 1/8 (2 tbsp), 1/4, 1/3, 1/2, 2/3, 3/4, 1, then 1/8-granular or 1/4-granular above 1 cup (1 1/4, 1 1/3, 1 1/2, 1 2/3, 1 3/4)
- fl oz / pint / quart / gallon for liquids above ~2 cups (4 cups = 1 qt; 16 cups = 1 gal). Cooks say "2 cups", "1 quart" but not "1 pint 1 cup".
- Metric: mL steps 1, 2.5, 5, 10, 15, 20, 25, 30, 50, 60, 75, 80, 100, 120, 125, 150, 175, 200, 250...; round to 5 mL above 30 mL, 10 mL above 100 mL, 25 mL above 250 mL; litres above 1000 mL. Grams: 1 g to 10 g, 5 g to 100 g, 10 g to 500 g, 25 g above; kg above 1000 g. (Round weights harder than volumes: people use scales.)

Tolerance: accept a single snap if |error| / value <= ~5% (leavening/salt/spices stricter: <= 3% and never round up beyond +10%) **[U: thresholds are tunable defaults, validate with a golden-test table]**. Otherwise try a compound ("1 cup + 2 tbsp" = 18 tbsp exactly). Compound = greedy largest-first over {cup-set, tbsp, tsp} with at most 2 terms; accept if error <= tolerance and the compound is shorter than the nearest single decimal. If no candidate within tolerance below 1/8 tsp -> "a pinch"/"a scant 1/8 tsp".

When to switch to weight: if ingredient has a density, is flagged `prefers_weight` (flour, sugar, butter, chocolate, nuts) and scaled volume >= ~1/4 cup OR scale factor >= 2 or <= 0.5, offer/show grams (primary or secondary per user preference). King Arthur's chart (e.g. 1 cup AP flour = 120 g / 4 1/4 oz) is the canonical reason: volume scaling of dry goods is the largest error source. https://www.kingarthurbaking.com/learn/ingredient-weight-chart [V that chart exists and says 120 g; a commenter claims some entries deviate from NIST - verify before importing]

Ingredient classes (data-driven, on the `Food`/`RecipeIngredient`):
- `ScaleMode`: `Linear` (default), `Fixed` (cooklang `=`), `Sublinear` (salt, strong spices, chilli, yeast: factor^0.8-0.9 when factor > 2, **[U]** common cooking heuristic, no primary source), `Discrete` (eggs, cloves, cans, packages, sticks), `ToTaste` (never scaled).
- Discrete: round to nearest allowed step (whole, or 1/2 for eggs only if recipe says "1 egg yolk + 1 white"; for eggs offer "1 egg" or weigh: 1 large egg ~50 g shelled **[U]**). Packages/cans: scale by whole cans, show remainder as volume/weight ("1 can + 1/4 cup"). "Can (14.5 oz)" stays count-with-size-annotation; do not scale the 14.5 oz.
- Butter: stick = 1/2 cup = 8 tbsp = 113 g (US) **[U]** - allow "1 1/2 sticks", compound with tbsp.
- Leavening: snap to practical spoon sizes; if scale factor outside [0.5, 3], show a warning "leavening does not scale linearly; consider test batch".
- Pans: scaling by area, not by servings. Recompute factor = new_area / old_area; flag cook time as `time ~ factor^0.5..` **[U]**; show "Check doneness early" rather than a computed time. Never auto-scale oven temperature.
- Cook times: unchanged by default; provide hint only.

Anchor-ingredient scaling ("I have 2.3 lb chicken, recipe wants 1.5 lb"):
`factor = Rational(have) / Rational(recipeAmount)` computed in base units after converting both to the same dimension (lb -> g). Result factor 2.3/1.5 = 23/15 stays exact; surface as "x1.53 (about 1 1/2x)" and offer "round to nearest sensible multiplier" (1/2, 2/3, 3/4, 1, 1 1/2, 2) as a toggle because other amounts will be snapped anyway. If dimensions differ (recipe says "2 chicken breasts" and user has weight), use `Food.typical_unit_weight` to bridge; otherwise ask.

### 1.5 Pseudocode (proposed)
```
type Q = exact rational + dimension {Volume, Mass, Count, Other} + kind {Exact, Range(lo,hi), Approx, ToTaste}

Scale(ri, factor):
  if ri.ScaleMode == Fixed or ToTaste: return ri.qty
  f = factor
  if ri.ScaleMode == Sublinear and f > 2: f = 2 * pow(f/2, 0.85)    # tunable
  return ri.qty * f                                                  # exact; ranges scale both ends

Display(q, food, prefs):                       # prefs: system (US|Metric|UK|AU), weightPreference
  if q.kind == ToTaste: return "to taste"
  if q.dim == Count:     return FormatCount(q, food)                 # eggs/cloves/cans
  if q.dim == Volume and ShouldUseWeight(q, food, prefs) and food.density != null:
       q = ToMass(q, food.density); (mark estimated if density.confidence < verified)
  if q.dim == Mass:      return SnapMass(q, prefs)
  if q.dim == Volume:    return SnapVolume(q, food.class, prefs)

SnapVolume(v_ml, class, prefs):
  tol = TolFor(class)                          # spice 0.03, dry 0.05, liquid 0.07
  unitLadder = prefs.system == US ? [tsp, tbsp, cup, quart, gallon] : [ml, l]
  best = null
  for each single-measure candidate c in CandidateSet(prefs.system, v_ml):   # sec 1.4 sets
      err = abs(c - v_ml)/v_ml
      if err <= tol: best = min(best, (cost = err + 0.01*ownershipPenalty(c)))
  if best != null: return Render(best)
  for each compound (a in cups, b in tbsp|tsp) with a>0,b>0, total within tol (exact tsp arithmetic):
      best = min by (err, term count)
  if best != null: return Render(best)
  if v < 1/8 tsp: return "a pinch"
  return RoundToFinestAllowedStep(v, prefs)    # e.g. nearest 1/8 cup, never a decimal fraction

Promote(v): choose the largest unit u in ladder with v >= u.min  (tbsp>=1 tbsp but <4 tbsp? stay tbsp up to 3 tbsp
            then 1/4 cup; cup up to 3 cups? then promote to quarts only for liquids at >= 4 cups)
Demote: below 1/8 tsp -> pinch/dash; between 1 tsp..: 3 tsp -> 1 tbsp
Render: mixed numbers with Unicode vulgar fractions (1/8..7/8), never "0.33"; "1 cup + 2 tbsp"
```
Golden tests required: 0.72 cup -> 3/4 cup; 18 tbsp -> 1 cup + 2 tbsp; 3 tsp -> 1 tbsp; 1/3 cup x 3 -> 1 cup; 1/4 tsp x 0.4 -> 1/8 tsp; 1/8 tsp x 0.5 -> pinch; 0.333... exact -> 1/3 (never 0.33).

---
## 2. .NET libraries and build-vs-buy

- **UnitsNet** (MIT-0 per repo page): https://github.com/angularsen/UnitsNet [V]. Volume.json lists: `MetricCup`, `UsCustomaryCup`, `UsLegalCup`, `UsTablespoon`, `AuTablespoon`, `MetricTablespoon`, `UkTablespoon`, `MetricTeaspoon`, `UsTeaspoon`, `UsOunce`, `ImperialOunce`, `UsPint`, `ImperialPint`, `UsQuart`, `ImperialQuart`, `UsGallon`, `ImperialGallon` plus SI/cubic units. https://raw.githubusercontent.com/angularsen/UnitsNet/master/Common/UnitDefinitions/Volume.json [V]. So the US-customary/legal/metric/AU/UK distinctions exist. Missing (from that list): a UK/Imperial teaspoon and cup (Imperial cup is not a thing in practice), dessert-spoon, stick, pinch, dash. Mass: Gram, Ounce, Pound etc. **[U]** (not listed here). UnitsNet uses `double`/`decimal` quantities, not rationals, so snapping errors accumulate unless you do the arithmetic in `Fraction`. Also has `Density` (kg/m3) quantity, so volume*density -> mass is expressible **[U]**.
- **Fractions** NuGet 8.3.2 (MIT, no deps) [V].
- Others **[U]**: `Math.NET Numerics` (has BigRational? not recommended), `System.Numerics.BigInteger` for custom Rational, `QuantityParser`/`Sprache` for parsing, `Recognizers-Text` (Microsoft) for number/unit recognition in strings, `Ingredient parser` ports - none known in .NET.

**Recommendation (build thin, buy the rest):**
- Build a small domain `Quantity` value object: `Amount` (Fraction), `Unit` (domain enum/table row, not UnitsNet's), `Kind` (Exact | Range | Approx | ToTaste), `Dimension`. ~300 lines; it is the product's core IP and must be exact + serialisable.
- Use **Fractions** for rational arithmetic (or a 60-line `BigInteger`-based `Rational` to avoid a dependency; Fractions is fine).
- Use **UnitsNet only as a cross-check / for the factor table** or not at all: the kitchen factor table is ~25 rows (NIST: 1 tsp 5 mL, 1 tbsp 15 mL, 1 cup 240 mL "approximate" for home cooking; exact US customary values are 4.92892159375 mL tsp, 236.5882365 mL cup). NIST: https://www.nist.gov/pml/owm/metric-si/metric-kitchen/metric-kitchen-cooking-measurement-equivalencies [V]. Store factors as exact rationals of mL (a US customary cup = 3785.411784 mL / 16 exactly -> rational).
- Ranges: `Quantity` holds `Low`/`High` Fractions. "to taste"/"pinch"/"1 handful" = non-scalable kinds with optional numeric hint.

---
## 3. Density / portion data

| Source | What | Licence / access | Notes |
|---|---|---|---|
| USDA FoodData Central | SR Legacy, Foundation, FNDDS, Branded. `foodPortions` with `gramWeight` for "1 cup, chopped" style portions in SR Legacy/Foundation | **CC0**; API 1,000 req/h/IP default, DEMO_KEY 30/h, 50/day; credit requested. https://fdc.nal.usda.gov/api-guide/ [V]. Bulk CSV/JSON downloads at fdc.nal.usda.gov/download-datasets **[U - page not fetched]** | Best bootstrap: SR Legacy `food_portion` table gives g per cup/tbsp/each for ~7,800 foods. Download, don't call the API for ETL. |
| King Arthur weight chart | Cup/oz/g for baking ingredients | Copyrighted web page; **do not scrape/redistribute** (licence unknown, [U]). Use as manual cross-check. https://www.kingarthurbaking.com/learn/ingredient-weight-chart [V exists] | Commenter claims divergence from NIST. |
| FAO/INFOODS Density Database v2 | Density for ~600 foods | licence not verified (search returned nothing) **[U]**; check fao.org/infoods before use | Good for flours, oils, liquids. |
| Open Food Facts | Product-level data (not density); barcodes, nutrients, categories, taxonomy | **ODbL** (database), DbCL (contents), CC BY-SA (images); attribution required; share-alike on derived databases. https://world.openfoodfacts.org/data [V] | ODbL share-alike matters if you merge it into your food master: keep OFF data in a separate table/layer. |
| Others **[U]** | Wikibooks Cookbook conversion tables (CC BY-SA), Cook's Illustrated weight charts (copyright), Wikidata densities (CC0, sparse) | | |

Bootstrapping the `Food` master:
1. Seed from FDC SR Legacy + Foundation (CC0): canonical name, FDC id, category, nutrients, portions -> `FoodPortion` rows and derived `density_g_per_ml` (use "1 cup" portion with unit-normalised mL; pick most frequent consistent value).
2. Add curated overlay (hand-maintained CSV in repo): aisle category, aliases ("scallion"="green onion"="spring onion"; "coriander"/"cilantro" regional), typical package sizes (US: 14.5 oz can, 1 lb butter = 4 sticks, 5 lb flour), unit weights (1 large egg ~50 g, 1 clove garlic ~3 g **[U]**), `ScaleMode`, `prefers_weight`.
3. Long tail: on first use of an unknown ingredient, ask an LLM for density + portion weights + category with a strict JSON schema; store as `source = llm_estimate`, `confidence = low`, and show "~" / "estimated" in UI; promote to `curated` after a human check or when >= N users do not override it. Always cross-check LLM answers against physical plausibility (0.1-2.0 g/mL) and nearest USDA neighbour.
4. Density depends on preparation ("flour, sifted" vs "scooped", "chopped" vs "whole"): key portions on (food, prep-form, unit), not just food.

---
## 4. Ingredient ontologies, matching, substitution

- **FoodOn** (OBO foundry food ontology; >28,000 classes per one source), npj Science of Food 2018 (Dooley et al.). https://foodon.org **[U for URL; description V via search summary]**
- **FoodKG**: knowledge graph over Recipe1M + FoodOn + USDA; has substitution work. https://foodkg.github.io [V exists]; Recipe1M needs registration (not freely redistributable) [V].
- **Recipe1MSubs / GISMo** (Meta; github.com/facebookresearch/gismo): substitution pairs benchmark, GNN model **[V via search; licence not checked - likely research-only, check]**.
- **Open Food Facts taxonomies** (ingredients/categories, multilingual, ODbL) **[U on detail]**.
- Wikidata (CC0): Wikidata food items with links to FoodOn/USDA ids; good for multilingual alias seeds **[U]**.
- Embeddings: sentence embeddings over `name + category + aliases` for candidate retrieval; fine-tuned on Recipe1MSubs gives better "substitutable" than generic similarity **[U]**.

Recommended approach (3 layers):
1. **Matching** (recipe line -> `Food`): normalise (singularise, strip prep words) -> alias table exact/trigram match -> embedding nearest neighbours -> LLM disambiguation only for low-confidence; cache result per normalised string.
2. **Curated substitution rules** (hundreds of rows, hand-written, trustworthy): `(from_food, to_food|recipe, ratio (rational), conditions, caveat, cost-of-quality)`; e.g. buttermilk -> 1 cup milk + 1 tbsp lemon juice; AP flour -> cake flour; baking powder <-> baking soda + acid. Source ratios from primary-ish references (King Arthur, Serious Eats) **[U - need licensing review: store facts/ratios, not their prose]**.
3. **Long tail**: embeddings propose candidates from same FoodOn/FDC category; LLM judges with context (recipe, role of ingredient: structure/leavening/fat/flavor), outputs ratio + caveats; flagged `llm_suggested`; user can accept -> promotes into curated table.
Pantry matching = same matcher plus "satisfies" rules (any `Food` descendant of requested class, e.g. recipe "cheddar" accepts pantry "sharp cheddar"; recipe "cheese" does not accept cream cheese).

---
## 5. Unit-system gotchas
- US customary cup = 236.588 mL; **US legal (nutrition labelling) cup = 240 mL**; metric cup = 250 mL (AU, NZ, CA-metric-ish); imperial cup (old UK) = ~284 mL, rare now. Wikipedia: https://en.wikipedia.org/wiki/Cup_(unit) [V via search summary]
- Tablespoon: US 14.79 mL (NIST rounds to 15), metric 15 mL, **Australian 20 mL**, UK usually 15 mL. UnitsNet carries these [V]. Teaspoon 4.93 / 5 mL.
- Gallon/pint/quart: US gallon 3.785 L vs imperial 4.546 L; US pint 473 mL vs imperial pint 568 mL (20 imperial fl oz). fl oz: US 29.57 mL, imperial 28.41 mL.
- **Fluid oz vs weight oz**: "8 oz" of flour is weight, "8 fl oz" is volume; recipes sloppily write "oz" for both - parse hint by ingredient (liquid -> fl oz; dry -> weight) and store as `Ambiguous` when unsure **[U]**.
- Stick of butter (US) = 4 oz = 113 g = 1/2 cup = 8 tbsp; UK/EU butter sold in 250/500 g blocks **[U]**.
- "Can (14.5 oz)": package size annotation, drain weight differs; keep as `Count x PackageSize`, never rescale size. Package sizes vary by region/brand.
- Count units: cloves, eggs (large ~50 g), "medium onion" - need typical-weight data; sizes ambiguous.
- Temperature: F <-> C, gas mark; convert and round to nearest 5 C / 25 F; fan-oven adjustment (-20 C) is a regional hint. Conversions are not linear in scaling - never scale temperature.
- Pan sizes: 9x13 in = 23x33 cm (nearest sold sizes, not exact conversion); scale by area (9" round = 63.6 in2; 8" square = 64 in2 - near-equivalent). Provide a table of equivalents.
- Different-language tolerances: German "EL/TL", "Prise"; keep unit aliases locale-aware.
- Round-trip rule: store original text + parsed quantity; displaying "1 cup (240 mL)" must not feed back as 1 cup = 240 mL if legal cup differs; keep recipe `unit_system` of origin.

---
## 6. Nutrition (adjacent feature)
- USDA FDC (CC0) provides nutrients per 100 g; per-recipe nutrition = sum(grams_i * nutrients_i/100) / servings. Needs volume->gram (section 3) so confidence propagates from density quality. Handle yield/cooking loss (FDC has retention factors in SR Legacy "USDA Table of Nutrient Retention Factors" **[U]**). Show as "estimated". Branded data (for barcode products) is in FDC too. https://fdc.nal.usda.gov/api-guide/ [V]
- Do not give medical claims; label estimates.

---
## 7. Barcode -> product
- **Open Food Facts**: free, ODbL; production use OK "as long as 1 API call = 1 real scan by a user"; scraping blocked, use dumps (nightly MongoDB, JSONL, Parquet on Hugging Face, CSV); send a custom User-Agent/contact header. https://world.openfoodfacts.org/data [V]. US coverage: not verified in this session **[U]**; generally weaker than Europe/France but growing - measure by testing a sample of local barcodes.
- **UPCitemdb**: free tier 100 requests/day combined, search 20-40/day (official pages disagree), per-IP; paid DEV tier ~$99/month (figures vary by source). https://www.upcitemdb.com/wp/docs/main/plan [V from search snippet]. Terms on caching/storage **[U - read before storing results]**.
- **USDA FDC Branded Foods** (CC0): contains GTIN/UPC, brand, ingredients, serving size for US products; ideal US-first lookup with no licence friction; query by `gtinUpc` in search or load bulk branded CSV **[U on exact search syntax; V that Branded Foods exist]**. Often the best US coverage for food (updated roughly quarterly).
- Others **[U]**: GS1 US data (paid), Zebra UPC lookup (free tool, limits unclear), Edamam/Spoonacular (commercial).
- Recommended lookup chain: local cache -> FDC branded (bulk-loaded) -> OFF -> UPCitemdb (fallback, rate-limited) -> manual entry; store `source` and fetched_at; map product to `Food` via category + name matcher; capture package size (net weight/volume) -> `PackageSize` for pantry depletion.

---
## 8. Proposed data model sketch (relational; C# records mirror)
```
Unit(id, code, name, dimension {Volume|Mass|Count|Length|Temp|Other},
     system {US|UK|Metric|AU|Universal}, to_base_num, to_base_den,   -- exact rational to mL or g
     kind {Spoon|Cup|Liquid|Dry|Weight|Package|Pinch}, display_singular, display_plural)
UnitAlias(unit_id, text, locale)

Food(id, name, category_id, aisle, scale_mode {Linear|Fixed|Sublinear|Discrete|ToTaste},
     prefers_weight bool, default_unit_id, fdc_id?, off_taxonomy_id?, foodon_id?,
     density_g_per_ml_num, density_g_per_ml_den, density_source {usda|curated|llm_estimate|user},
     density_confidence, notes)
FoodAlias(food_id, text, locale)
FoodPortion(food_id, prep_form, unit_id, amount_num, amount_den, gram_weight_num, gram_weight_den, source, confidence)
FoodPackage(food_id, unit_id, size_amount, size_unit_id, region, source)       -- 14.5 oz can, 1 lb butter, 5 lb flour
FoodUnitWeight(food_id, descriptor {large|medium|clove|...}, grams, source)    -- eggs, cloves
Substitution(id, from_food_id, to_food_id?, to_recipe_json?, ratio_num, ratio_den, role, caveat, source {curated|llm}, status)

Recipe(id, original_servings, yield_unit, pan_spec_json?, origin_unit_system)
RecipeIngredient(id, recipe_id, group, food_id?, raw_text, prep_text,
     qty_kind {Exact|Range|Approx|ToTaste}, qty_lo_num, qty_lo_den, qty_hi_num?, qty_hi_den?, unit_id?,
     alt_qty_json?,            -- parsed alternates "(113 g)"
     scale_mode_override?, optional bool, is_anchor_eligible bool)
ScalingContext(recipe_id?, factor_num, factor_den, anchor_ingredient_id?, anchor_have_amount, system_pref, weight_pref)  -- ephemeral/UI state
```
C#: `readonly record struct Quantity(Fraction Lo, Fraction? Hi, QuantityKind Kind, Unit? Unit)`; `IMeasureFormatter.Format(Quantity, Food?, DisplayPrefs)`; pure and deterministic -> property-test with FsCheck (formatted value within tol of exact, idempotent re-scale, scale(a)*scale(b) = scale(ab) before display).

## 9. Open items to verify before build
1. Real behaviour of Paprika/Mela/Crouton/Tandoor/Mealie/NYT scaling (test with the golden cases above).
2. FDC bulk-download schema for `food_portion` and `gtinUpc` query form; FDC data licence for Branded (CC0 stated; confirm).
3. FAO/INFOODS density database licence.
4. Recipe1MSubs/GISMo licence (likely non-commercial).
5. OFF US coverage on a sample of real pantry barcodes.
6. Sublinear exponent and tolerance defaults - tune against user tests.
