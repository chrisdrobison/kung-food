# 0189: The public page in the app's look

Date: 2026-12-24. Status: accepted.

## Context

Epic 543, issue 585, slice 15 of [the design upgrade](../plans/12-design-upgrade.md). The public page of a cookbook had its own colours and the device's fonts, no picture for the cookbook or for a recipe without a photo, and ingredients as plain lines. It changes [0097](0097-a-public-page-for-a-cookbook.md), [0171](0171-side-panel-undo-on-a-toast-and-drawn-covers.md) and [0182](0182-a-shelf-of-covers-and-panels-for-a-cookbook.md) in part.

## Decision

1. **The page stays server-rendered**, with no script and no account. Its one stylesheet names its colours as `theme.css` does, with the same values in both themes, and a test holds them equal. The device's setting picks the theme.
2. **The server serves the app's two fonts** from `/c/fonts/`, from copies kept beside the pages, cached for a year under an address that carries the file's hash. The content security policy gains `font-src 'self'` and nothing else. Since `style-src` is a hash, no element has a `style` attribute: every colour is a class.
3. **The cookbook is its book**, with the picture the shelf shows (0182). The link preview shows that recipe's photo, else the first photo in the cookbook.
4. **The drawn covers are one data file**, `recipeCovers.json`: the words, the borrowed colours and the drawings. The web app imports it and the server embeds it, each with its own copy of the choosing rule, held together by `src/fixtures/recipe-covers.json`.
5. **An ingredient line is split after its amount, never rewritten.** `IngredientLineParser.SplitAmount` cuts where the parser stops reading; a line it reads no amount in is whole, and so is one where a slash and a second amount follow before a unit is read ("500 ml/2 cups milk"). Stored quantities are not used.
6. **A card has the recipe's time**, and the recipe page shows Total only when the recipe states one that is not prep and cook added up, as the app does. The print page and the link preview's description are as before.
7. **"Steps" is called "Instructions"**, and the numbers count on through the groups.

## Why

1. A link is often the first thing someone sees of Kung Food, and it should look like the app.
2. Fonts from another site would tell that site who reads a household's cookbook.
3. A second list of food words in C# would drift from the app's without anyone seeing.
4. The line as written is what the cookbook's author chose to publish. Writing it again from the stored quantity could change its words.

## Costs accepted

1. The fonts are committed twice over, in the npm packages the app uses and here, and are copied by hand when a package moves.
2. They cover Latin only; other scripts fall back to the device's font.
3. The server's copy of the choosing rule is held to the app's only by the shared rows.
4. A line the parser does not read as an amount first ("Juice of 2 lemons") has nothing set apart, and one it stops reading early sets apart too little ("1 and 1/2 cups flour" gives "1", "1 half-pint/250ml carton" gives "1"). The words stay complete and in order.
5. The stylesheet repeats the values of `theme.css`, so a colour changes in two places; the test says when one is forgotten.

## Differences from the drawings

1. There are no servings buttons, which would need a script. The yield stands in the facts.
2. Notes and the source are kept.
3. No phone drawing of a recipe and no dark drawing existed: the phone follows the app's recipe page, and dark uses the app's dark colours.
4. The drawing sets "3 cloves" and "1 can" apart. The parser knows no such unit, so the amount is "3" and "1".

## Not built

Servings buttons, units and cook mode on the page; the picture of a cookbook another household shares; a public link for one recipe.

## Not chosen

1. **Loading the fonts from a font service.** See Why 2.
2. **The fonts as data in the stylesheet.** Every page would carry them again.
3. **Drawing the covers as image files.** The colours would be fixed in each file, and there would be two sets to keep.
