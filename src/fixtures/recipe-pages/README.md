# Recipe pages

Saved pages for `KungFood.RecipePages.Tests`, written for the tests with an invented recipe. None is copied from a site. Each `lentil-stew-*` page publishes the same Smoky Lentil & Tomato Stew in a different shape, so each must read back as `lentil-stew.html` does.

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
| `malformed-json-ld-beside-good` | A broken block and an empty one beside a good one |
| `malformed-json-ld` | Only a broken block: nothing found |
| `no-recipe` | JSON-LD and microdata with no Recipe: nothing found |
