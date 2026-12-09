# Recipe pages

Saved pages for `KungFood.RecipePages.Tests`. Every page publishes an invented recipe; no text, image or address from a real site is kept. Each `lentil-stew-*` page publishes the same Smoky Lentil & Tomato Stew in a different shape, so each must read back as `lentil-stew.html` does. The two plugin pages are hand-written from the markup of real pages checked on 2026-12-08, every value invented; the other group cases are built inline in `ReadingIngredientGroups`.

| Page | Shape it proves |
|---|---|
| `lentil-stew` | Clean JSON-LD: array of `HowToStep`, image as a string, a canonical link |
| `lentil-stew-seo-graph` | `@graph` among Organization, WebSite, ImageObject, WebPage, BreadcrumbList, Person and Article; author and image by `@id` |
| `lentil-stew-type-array` | `@type` as an array with a prefixed name, author as an array, yield as a number |
| `lentil-stew-sections` | `HowToSection` with nested `HowToStep` |
| `lentil-stew-steps-one-string` | Steps as one string with mixed line breaks |
| `lentil-stew-image-object` | Image as an `ImageObject` |
| `lentil-stew-image-array` | Image as an array of a string and an object |
| `lentil-stew-entities` | Entities, double-encoded entities, tags and extra space inside text |
| `lentil-stew-microdata` | Microdata only: `meta`, `time`, `img` and a nested author item |
| `lentil-stew-microdata-sections` | Microdata `HowToSection` and `HowToStep` items, `link` and `a` values |
| `lentil-stew-unreadable-line` | The clean JSON-LD stew with a ninth ingredient line that holds no word or number, so the parser cannot read it |
| `lentil-stew-wprm` | WP Recipe Maker card (written 2026-12-08): JSON-LD lines with notes in parentheses, and three named groups of amount, unit, name and notes spans, one heading with a trailing colon |
| `lentil-stew-tasty` | Tasty Recipes card (written 2026-12-08): two groups, each a bold-only paragraph then a list, the first heading with a trailing colon; list items with checkbox spans |
| `malformed-json-ld-beside-good` | A broken block and an empty one beside a good one |
| `malformed-json-ld` | Only a broken block: nothing found |
| `no-recipe` | JSON-LD and microdata with no Recipe: nothing found |
| `hand-written-no-structured-data` | A recipe in plain markup with no structured data, among a script, style, navigation, hidden elements, a side column, a form, comments and a footer: the visible text for the model fallback |
| `hand-written-with-injected-instruction` | A recipe page whose text holds sentences that try to instruct a reader: they must come through as plain text |

## Pages shaped like real sites

Each `site-*` page keeps the structure of the structured data one real site published on 2026-12-08: the script blocks and their attributes, the node types, the keys, the nesting and the `@id` links. Every value was replaced: the recipe's own fields with the lentil stew, addresses with `example.com` ones, all other text with filler. Lists other than the ingredients, the steps and an `@graph` were cut to two entries. Dates, durations and numbers were left as they were. The pages were fetched once with a plain bot user agent, honouring `robots.txt`; sites that refused are not here.

| Page | What its shape has |
|---|---|
| `site-budgetbytes-com`, `site-minimalistbaker-com`, `site-natashaskitchen-com`, `site-recipetineats-com` | One `yoast-schema-graph` block; the Recipe (WP Recipe Maker) among Article, WebPage, ImageObject, BreadcrumbList, WebSite, Organization and Person; author and `isPartOf` by `@id`; steps with `name`, `text` and `url` |
| `site-sallysbakingaddiction-com`, `site-pinchofyum-com` | The same graph with a Tasty Recipes Recipe |
| `site-101cookbooks-com`, `site-tasteofhome-com` | A Recipe block of its own beside an SEO block |
| `site-kingarthurbaking-com` | `HowToSection` items followed by `HowToTip` items in `recipeInstructions` |
| `site-bbc-co-uk` | Steps as an array of strings; image as an array |
| `site-bonappetit-com`, `site-delish-com`, `site-food-com`, `site-marmiton-org` | Publisher pages: a lone Recipe with article fields, `ImageObject` or image arrays, yield as text |
| `site-smittenkitchen-com` | The Jetpack recipe block: microdata for the name, yield and ingredients; the directions marked only by the `e-instructions` class; no image or author |
