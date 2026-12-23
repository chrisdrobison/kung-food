# 0166: The pantry also holds own items, in the member's words

Date: 2026-12-22. Status: accepted.

## Context

Issue 531, epic 23. The pantry held only catalogue foods ([0079](0079-pantry-by-hand.md), points 3 and 5). Frozen pizza, chili crisp and dog food could not be recorded by any route: not by hand, from the shopping list, from a photo or receipt, or from a barcode.

## Decision

1. **A stock is a catalogue food or an own item**, never both. An own item is the member's words (`PantryStock.OwnName`), 1 to 100 characters once trimmed and runs of white space made one, with a `FoodKey` that is not empty. Anything else is `pantry-item-name-invalid`.
2. **Sameness is the food id, or the word key.** An own item is in a location once: case, accents and plurals do not matter. Moving and placing use the same sameness. Own items of the same words in one request are one.
3. **A name that is exactly a catalogue name is that food.** `FoodCatalogue.FindByName` takes no descriptor words off, so "organic spinach" stays the member's words.
4. **Linking.** `PUT .../pantry/stock/{stockId}/food` turns an own item into a catalogue food and keeps its id, state, amount and use-by date.
5. **Recipes.** A line the catalogue does not know is on hand when an own item that is have or low has the word key of the line's food. The recipe fit, the planner and a week's shopping list use that one rule. An own item never stands for a catalogue food.
6. **Elsewhere an own item is not seen**: what is left after cooking, due soon and use-by in the planner, similar foods, substitutes, model suggestions and the MCP planning context. "Stocked", and a week's list leaving anything out, still need a catalogue food on hand.
7. **Every way in offers it.** Put in pantry offers checked items that are not foods, ticked. A photo or receipt name that matched nothing is listed unticked. A scanned product that matched nothing is proposed under its product name. AI still only proposes.
8. **Typing by hand.** The add box lists, after the foods, the own items that hold the text, then the text itself in quotes as "Your own item". That row is there when the text has a letter or digit and no row is exactly it, and also when the search failed. Enter takes the exact food, else the own item of that name in the chosen location, else the typed words. Change in a proposal and Choose a food on an unknown barcode take typed words too. A row's Choose a food links to a catalogue food only.
9. **Words and a food that meet are one.** In one request, words that resolve to a food another entry already puts in the location are that entry. The same food id twice is still refused.

## Why

1. A pantry that refuses what is in the house is not trusted for what it does hold.
2. The member's words cost them nothing to give and can be linked later.
3. One word key for a line and an item is a rule a member can predict.
4. Enter adds what was typed, never another guess.

## Costs accepted

1. An own item is not linked by itself when the catalogue later learns its name.
2. A barcode is not remembered for an own item.
3. Two names that differ only in parentheses are the same item.
4. Enter on a misspelling adds it as typed; Undo takes it back.
5. A spelling variant ("chilli crisp") does not match "chili crisp".

## Not chosen

1. **Adding the words to the catalogue.** The catalogue is shared and carries categories, aisles and weights.
2. **Guessing a food for typed text.** [0079](0079-pantry-by-hand.md) "Not chosen" 3 stands: a wrong match stocks the wrong thing. The member still picks a food; only their own words are now kept instead of refused.
3. **A "not food" mark or categories.** Nothing reads one yet.
