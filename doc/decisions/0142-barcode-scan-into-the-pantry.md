# 0142: Barcode scan into the pantry: the browser reads the number, the household's memory first, Open Food Facts second, the member confirms

Date: 2026-12-19. Status: accepted.

## Context

Issue 480, the last capture flow of the pantry but receipts, after the pantry by hand ([ADR 0079](0079-pantry-by-hand.md)), the checked items to the pantry ([ADR 0081](0081-checked-items-to-the-pantry.md)), the photo ([ADR 0082](0082-pantry-from-a-photo.md)) and the one-line rows ([ADR 0087](0087-shopping-and-pantry-in-one-line-rows.md)). A packaged food has a number printed on it, so no model is needed to name it. AI proposes, people approve ([hard rule 3](../../CLAUDE.md#hard-rules)): nothing is stocked until the member presses Put in pantry, and a model is never asked.

It has to work on an iPhone, whose Safari has no `BarcodeDetector`.

No real phone camera and no real Open Food Facts were used while building this: the sheet was driven with the camera refused and a number typed, and the lookup was tested against a stand-in server.

## Decision

1. **The number is read in the browser.** `BarcodeDetector` where the browser has it and reports EAN-13, EAN-8 and UPC-A; otherwise the `barcode-detector` ponyfill (zxing-wasm). Both load only when the sheet opens. The `.wasm` file is a Vite asset the app serves itself and hands to `prepareZXingModule`, never fetched from a CDN, and it is left out of the service worker's precache. A frame is read about every 200 ms from the rear camera; the first valid read stops the camera. When the camera cannot be opened the sheet offers a photo (`capture="environment"`, decoded the same way) and typing the number; typing is also a link under the live view. The client sends the digits as read.
2. **`Barcode` and `BarcodeProductMatch` are pure rules in the Domain.** A barcode is digits only after trimming, 8 (EAN-8), 12 (UPC-A) or 13 (EAN-13) long, with the GS1 mod-10 check digit holding; a UPC-A is kept as 13 digits with a leading 0, an EAN-8 as 8. Anything else is `pantry-barcode-invalid` (400). A product is matched to one catalogue food by trying its English categories from the most specific to the most general, then its generic name, then its product name, each through `FoodCatalogue.Match`; the first to match wins. With no match the product name is given back cleaned as the photo flow cleans "not matched" names (`PantryPhotoReading.PlainText`: letters, digits, spaces and hyphens), cut to 60 characters.
3. **A use case, `LookUpPantryBarcode`** (`KungFood.Application/Pantry`, one `Handle` overload in `PantryHandlers`): the household's remembered food for the barcode first (source `household`, nobody outside is asked); else Open Food Facts through the port `IProductLookup` (found and matched: `openFoodFacts` with the food and product name; found, not matched: `openFoodFacts` with the product name only; not found: `none`); a timeout, connection failure, other status or unreadable body is `barcode-lookup-unavailable` (503). A proposed food says `stockedIn` as the photo flow does. A remembered food that has left the catalogue is not proposed, and Open Food Facts is asked instead. The lookup stores nothing.
4. **A data source, `KungFood.DataSources.OpenFoodFacts`** (`AddKungFoodOpenFoodFacts`), an `internal sealed` adapter that asks `GET {base}/api/v2/product/{code}?fields=product_name,product_name_en,generic_name,generic_name_en,categories_hierarchy` with `User-Agent: KungFood/<version> (https://github.com/chrisdrobison/kung-food)` and a 5 s limit, never following a redirect. The English name is preferred to the plain one. Settings `OpenFoodFacts:BaseUrl` (default `https://world.openfoodfacts.org`; https, or http on a loopback host) and `OpenFoodFacts:Enabled` (default true; false asks nobody and every unconfirmed barcode is `none`). The AppHost passes `OpenFoodFacts__BaseUrl` on when set, as it does for `GoogleDrive:ApiBase`, so a stand-in can take its place.
5. **The household remembers what it confirmed.** `StockFoodsInPantry` entries gain an optional `barcode`. An invalid one refuses the whole command with `pantry-barcode-invalid` before anything is changed. A valid one is kept in table `PantryBarcodes` (household id, barcode, food id; one row per household and barcode, a later confirm replacing the food) in the same transaction as the stock, also when the stock itself was already as asked (the pantry's version and notice then do not move). A refused command remembers nothing. The food id is checked against the catalogue as a stock's is, and is not a foreign key. Removing a household removes its barcodes.
6. **The edge**: `GET /api/households/{h}/pantry/barcodes/{code}` under `HouseholdMember`, answering `PantryBarcodeLookup`: `barcode`, `source` (`household`, `openFoodFacts`, `none`), `food` (food id, name, `stockedIn`) or null, `productName` or null. The code is checked in the interactor, not at the edge.
7. **The page.** "Scan" beside "From a photo" on `/pantry` (a barcode icon under 1024 px), offered when the household has a location and the device is online; it needs no model. The sheet shows the camera, "Hold the barcode inside the frame." and an info popover, then one row as in the photo sheet (food name, Change, a location select, the product name in muted text); a product found but not matched, a barcode nobody knows and a refusal each say so in one sentence with "Choose a food" where a food can be chosen. Put in pantry stocks the one food with its barcode, shows "{Food} is in {Location}." and goes back to scanning.

## Costs accepted

1. A household's first scan of a barcode goes to a public service, which sees the barcode and the server's address. The instance can switch it off.
2. Open Food Facts is a volunteer database: a product may be missing, named in another language or put in the wrong category. The member sees the proposed food before anything is saved, and chooses another.
3. A food confirmed once is proposed for that barcode forever; there is no way yet to forget it.
4. The zxing-wasm file (about 1 MB) is downloaded on a browser without `BarcodeDetector` the first time the sheet opens, and cached by the browser, not the service worker, so scanning needs a connection.
5. Lookups are not cached across households, so each household asks once per barcode.

## Not built

UPC-E, GTIN-14 and QR codes; USDA Branded foods as a source; an amount or count from the pack size, brands, nutrition and product photos; several barcodes in one sheet; receipt photos; an instance-wide cache of Open Food Facts answers and contributing products back; forgetting or editing a remembered barcode, and remembered barcodes in the household export; an MCP tool; torch control and choosing a camera. A check on a real phone camera and on the real Open Food Facts.

## Not chosen

1. **A model reading the barcode or naming the product.** The number is exact and a model is slower, costs money and may invent.
2. **Asking Open Food Facts from the browser.** The server keeps the User-Agent, the time limit, the switch and the household's memory in one place, and the browser never sends a barcode to a third party itself.
3. **A shared cache of Open Food Facts answers.** It would hold a public database's data, and the household's own confirmation already covers a repeat scan.
4. **Remembering at the lookup.** Nothing is saved until the member confirms; a wrong guess would then be proposed again.
5. **A separate command to remember a barcode.** The confirm is the one place a food is stocked, so the barcode rides on it and cannot be stored without the stock.

Added later: see [ADR 0167](0167-own-items-in-the-pantry.md): a product that matched no food is proposed as an own item, and its barcode is not remembered.
