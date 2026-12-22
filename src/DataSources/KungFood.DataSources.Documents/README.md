# KungFood.DataSources.Documents

The uploaded-file adapter. It takes the text out of a PDF with a text layer (PdfPig) or a Word `.docx` file (Open XML SDK) so that an import can read it like pasted text ([ADR 0030](../../../doc/decisions/0030-importing-an-uploaded-file.md)), and it reads the recipes of a Paprika export (`System.IO.Compression` only) behind `IPaprikaRecipeReader` ([ADR 0067](../../../doc/decisions/0067-paprika-export-file.md)). `FetchImport`, `BuildImportDraft` and `GetImport` in the `Imports` slice call it through `IDocumentTextReader`.

## References

`Domain` and `Repositories` only. It never references `Application` (`DependencyRules`). No other project may resolve PdfPig or the Open XML SDK (`The_PDF_and_Word_libraries_are_reached_only_through_the_port`).

## Rules

1. `DocumentTextReader` implements `IDocumentTextReader`. It is `internal sealed`, registered by `AddKungFoodDocuments`, and no library type crosses the port.
2. It does no I/O beyond the bytes it is given, never throws (any library exception is `Unreadable`) and never loads anything from outside the file or follows a link. It trusts the content, not the kind it is told: bytes that `ImportFileTypes.Detect` does not call that kind are `Unreadable`.
3. One printed line or paragraph is one line of text. Nothing is reworded; a table row is a line with a tab between cells; headers, footers, footnotes and comments are left out.
4. Limits, all refusals and never a cut: 50 pages, `ImportRules.TextMaxLength` characters, 1,000 zip entries and 40 MB unpacked (counted from the bytes that come out, not the declared sizes) for a Word file.
5. No letters on any page is `NoTextLayer`; a PDF that wants a password is `PasswordProtected`.
6. Control characters are dropped and ligatures spelled out, so the text can be kept as `jsonb` and read by the headings reader.

7. `DocumentPicturesReader` implements `IDocumentPictureReader` for a file with no text ([ADR 0031](../../../doc/decisions/0031-reading-scans-and-photos-with-a-model.md)): the page count of a PDF (`PdfPictures`), and the pictures of a Word file's body in document order, by drawing and VML references, never headers or footers (`DocxPictures`). It applies the same unpacked-size limit, never throws and never loads anything from outside the file. The limits on pages and pictures are applied by the caller, not here.

8. `PaprikaRecipeReader` implements `IPaprikaRecipeReader`: a zip of `*.paprikarecipe` entries, each gzipped or plain JSON. It counts the bytes that come out of both the zip entry and the gzip (`PaprikaRules`: 20 MB an entry, 256 MB in all, 200 times the compressed size past 1 MB, 500 recipes) and refuses the whole file over any of them; an entry that is not a recipe is skipped and named, and the rest are read. It reads only the fields the draft uses and never `image_url`. How fields become a draft is `PaprikaRecipes` in the domain, not here.

## Where things go

`DocumentTextReader.cs` is the adapter and picks the format; `DocumentPicturesReader.cs`, `PdfPictures.cs` and `DocxPictures.cs` find what a model can read. `PdfText.cs` reads a PDF into lines, `DocxText.cs` reads a Word file, `PlainText.cs` cleans the result. `PaprikaRecipeReader.cs` reads a Paprika export. `DocumentsServices.cs` is the registration.

## Tests

`tests/KungFood.Documents.Tests` builds its files at run time (PdfPig's writer, the Open XML SDK, `System.IO.Compression`). No Docker.

```
./build.ps1 Test-Documents
```
