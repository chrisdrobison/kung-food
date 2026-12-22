# KungFood.Documents.Tests

Tests of the PDF, Word and Paprika readers. No Docker, no network. The files are invented recipes built when the tests run (`DocumentFixtures` in `KungFood.Testing`), never copied from anywhere and never committed.

## References

`KungFood.DataSources.Documents` only, built the way the host registers it (`Documents`) and used through `IDocumentTextReader`; no private code is called.

## Rules

1. A well-formed file is compared with the whole expected text, line by line, so a difference in order or wording fails.
2. A hostile or damaged file is built at run time: a scan with no letters, a truncated PDF, a PDF whose security handler wants a password, a zip that unpacks to 120 MB from a few kilobytes, a zip with too many entries, an old `.doc` header and a plain zip. Each must come back as its typed failure, never an exception.
3. `FindingPicturesInFiles` covers `IDocumentPictureReader`: the page count of a PDF, the pictures of a Word file in order (not those in its header), and the hostile cases.
4. The text of a multi-page PDF and of a Word file with blank paragraphs is fed to `RecipeSplitter` to show line order alone finds several recipes; the rules are specs in `KungFood.Specs/Imports/SplittingRecipes.cs`.
4a. `ReadingPaprikaFiles` covers `IPaprikaRecipeReader` on exports built by `PaprikaFixtures` from invented recipes: gzipped and plain entries, bad entries named and skipped, missing fields, photos, and the recipe, entry and expansion limits. How its fields become a draft is a spec in `KungFood.Specs/Rules/Imports/ReadingAPaprikaRecipe.cs`.
5. Type detection and file names are tested with the other domain tests, in `KungFood.Specs/Imports`.

## Run

```
./build.ps1 Test-Documents
```
