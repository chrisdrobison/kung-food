# Vision and scope

Status: draft for review, 2026-12-06.

## What we are building

Kung Food is a household recipe system that gets every recipe you own into one place, makes each one pleasant to read, edit, scale and cook from, and then helps decide what to cook using what is already in the house.

It has no built-in chatbot. AI appears in two ways:

1. **Server-side helpers** that do one bounded job each (parse an import, read a pantry photo, estimate a density, explain a plan).
2. **An MCP server** so each person drives the app from their own Claude or ChatGPT account.

## Principles

1. **Structured, not a text box.** A recipe is ingredient groups, quantified ingredients linked to foods, and steps that know which ingredients they use. Everything else (scaling, pantry fit, shopping, planning) depends on this.
2. **AI proposes, people approve.** Every AI output is a reviewable proposal: an import draft, pantry items from a photo, a week plan, a cookbook reorganisation, an estimated density. Nothing AI-generated is saved without a confirm step, and every one has undo.
3. **Deterministic where it counts.** Arithmetic, unit conversion, rounding, shopping-list merging and plan constraint solving are plain code with tests. AI supplies data and judgement, never the maths.
4. **No lock-in.** Full export from the first release. Mealime shut down in October 2026 and deleted its users' data; we will not be that.
5. **Low maintenance beats precision.** Pantry tracking is fuzzy (have / low / out) by default because exact inventory is why people abandon it.
6. **Desktop is a first-class layout.** Wide screens show ingredients, method and context side by side. Phones get a purpose-built layout, not a squeezed desktop and not the reverse.

## Your frustrations mapped to features

| # | Frustration | Feature | Plan |
|---|---|---|---|
| 1 | Recipes scattered across ReciMe, Drive, Skylight | Import pipeline, Drive picker, app importers | [03](03-import.md) |
| 2 | Planning the week is hard | Ratings and cook log, constraint-based planner with leftovers | [05](05-ai-mcp-and-planning.md) |
| 3 | Use my own Claude / ChatGPT | Remote MCP server with OAuth | [05](05-ai-mcp-and-planning.md) |
| 4 | Shopping list needs a voice assistant | List as source of truth plus connectors | [06](06-shopping-pantry-collaboration.md) |
| 5 | No catalogue of what I have; substitutes | Pantry, photo capture, pantry fit, substitutions | [06](06-shopping-pantry-collaboration.md) |
| 6 | Importing is painful | One pipeline, many sources, review screen | [03](03-import.md) |
| 7 | Cookbooks get disorganised | AI organisation proposals | [05](05-ai-mcp-and-planning.md) |
| 8 | Collaboration | Households, shared cookbooks with roles, forks | [06](06-shopping-pantry-collaboration.md) |
| 9 | Food photos | Image pipeline, phone capture | [03](03-import.md) |
| 10 | Recipe editing is a text box | Structured editor with ingredient groups | [02](02-domain-model.md), [07](07-ux-design.md) |
| 11 | Measures and scaling are nonsense | Quantity engine with practical rounding | [04](04-measurement-and-scaling.md) |
| 12 | Volume to weight | Food master with densities | [04](04-measurement-and-scaling.md) |
| 13 | Scale by one ingredient | Anchor-ingredient scaling | [04](04-measurement-and-scaling.md) |

## Things the research turned up that change your assumptions

1. **Alexa and Google Home cannot be integrated the way they used to be.** Amazon removed its list API in July 2024 and Google ended third-party list providers in 2023. No app can be "the Alexa shopping list" any more. The realistic routes are MCP voice, a CalDAV feed (Siri and Apple Reminders), Home Assistant as a bridge, and possibly an Alexa custom skill. Detail in [06](06-shopping-pantry-collaboration.md).
2. **ReciMe and Skylight have no real export.** ReciMe gives a PDF per recipe; Skylight gives nothing. Their migration path is PDF or screenshot import, or re-import from the original URL.
3. **Instagram cannot be fetched server-side within its terms.** Import from social video starts as user-initiated capture: pasted caption, screenshots, share sheet. A post a member imports by its address is fetched all the same ([ADR 0162](../decisions/0162-an-import-ignores-robots-txt.md)).
4. **JSON-LD does not carry ingredient groups.** Sites publish a flat ingredient list. Groups have to be recovered from page HTML or by an LLM. This is one reason other apps lose your groupings.
5. **Nobody has a good open-source practical-measure scaler.** We found none in any language. Building it well is a real differentiator, not a reinvention.
6. **None of the big apps ships an official MCP server.** Small newcomers do (Meal Plan Vault, Ration). The field is open.

## Ideas taken from other apps

| Idea | From |
|---|---|
| Steps linked to the ingredients they use; shown beside the step in cook mode | Tandoor, Cooklang |
| Ingredient groups as first-class editor objects | ReciMe |
| Import with a review screen and undo | Mealie, Mela, Skylight |
| Shopping list that merges duplicates and learns aisle order per store | Plan to Eat, AnyList |
| Pantry as data with "can cook / missing 2" | Grocy, Samsung Food |
| Leftovers and batch prep as planner entries | Plan to Eat |
| Rescale from one ingredient | Paprika |
| Auto-detected timers in steps, large-type cook mode, screen stays on | Crouton, Pestle |
| Propose-then-commit tools in MCP | Meal Plan Vault |
| Portable exports | RecipeSage |

## Features I suggest adding

Recommended for the plan:

1. **Cook log.** Each time a recipe is cooked: date, scale used, per-eater verdict, a note ("less cumin next time"). This is the data the planner needs, and it replaces a bare star rating.
2. **Cook mode.** One step at a time, ingredients for that step, timers detected from the text, screen wake lock.
3. **Sub-recipes.** A recipe can use another recipe as an ingredient (the pizza dough, the taco seasoning); quantities flow into the shopping list.
4. **Recipe versions.** Every edit keeps history, so an AI-assisted or collaborator edit is always reversible, and a fork can show what changed.
5. **Calendar feed.** The meal plan as an iCal feed for the family calendar and wall displays.

Worth considering later: nutrition per serving, printable cookbook export, menus for holidays (a recipe-of-recipes with a timeline), email-in import, pointer entries for physical cookbooks (book and page).

## Non-goals for now

1. A native mobile app. The PWA comes first; revisit if iOS share-sheet import proves essential.
2. A public recipe social network or discovery feed.
3. Grocery price tracking or sale-aware planning.
4. An in-app chat interface.

## Assumptions to confirm

1. One hosted instance that you operate, supporting many households from day one, rather than a self-host-only project.
2. The operator supplies the AI API key with a per-household budget cap; a household can supply its own key instead.
3. US customary units are the default display, metric fully supported.
