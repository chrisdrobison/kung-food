# AI, MCP and meal planning

Status: draft for review, 2026-12-06. Evidence in [research/05-integrations-ai.md](../research/05-integrations-ai.md).

## Goal

Give you an AI meal planner, AI-assisted organisation and photo recognition without building a chatbot, and let anyone drive the app from their own Claude or ChatGPT account.

## Two AI surfaces

| Surface | Who pays | Used for |
|---|---|---|
| MCP server | The user's own Claude or ChatGPT plan | Conversation: "plan my week", "what can I make tonight", "add milk to the list", "import this recipe" |
| Server-side model gateway | Operator key with a per-household cap, or the household's own key | Bounded jobs that run without a chat: import parsing, pantry photos, density estimates, plan explanations, cookbook suggestions |

MCP sampling (the server borrowing the client's model) is deprecated in the spec and unsupported in claude.ai and ChatGPT, so the server-side gateway cannot be avoided for jobs that run outside a conversation.

One useful consequence of the MCP design: write tools accept structured JSON. When you paste a recipe into Claude and say "save this", Claude does the parsing on your plan and sends us structure. Server-side AI cost is only incurred for imports started inside the app.

## Server-side model gateway

1. One port, `IModelGateway`, built on `Microsoft.Extensions.AI`. Each job names a capability (extract-recipe, read-photo, explain-plan), not a model.
2. A routing table maps capability to model tier. Small, cheap models do extraction; a mid-tier model does plan explanation. Changing a model is configuration.
3. Every job uses structured output with a schema, and its result becomes a proposal.
4. Cost is small: about $0.0005 to $0.003 per import or photo on small models, and roughly $0.05 a month for a heavy household. Model choice is therefore made on reliability, measured by the evaluation set described in [01](01-architecture.md).
5. Per-household budget cap, usage visible in settings, graceful behaviour with no key: deterministic import still works, AI buttons explain what is missing.
6. Providers: Amazon Bedrock, Anthropic, OpenAI and any OpenAI-compatible endpoint (OpenRouter, Ollama), chosen by configuration. Bedrock is the development default because the owner has AWS access and no Anthropic key.

### Built so far

Issue 138, [ADR 0023](../decisions/0023-model-gateway.md): `IModelGateway` over `Microsoft.Extensions.AI` with all four providers, the capability routing table with prices, the monthly cap per household (dollars, calendar month in UTC, default $1.00), usage recorded per call in `ModelCalls`, and `ModelCaller`, which a handler takes to ask a model on a household's behalf. A household's own key, a usage screen and any feature that calls the model are still to come; nothing is saved from a model answer yet.

Issue 139, [ADR 0025](../decisions/0025-model-fallback-for-imports.md): the first features that call the model, both inside an import and both optional. `ExtractRecipe` fills only the title, ingredients or steps a page's data lacked, from the page's visible text, each quote checked to be on the page; the new `ReadIngredientLines` reads the lines the parser flagged unsure or doubtful (issue 151) in one batched call, and a line is kept only when every number, the unit and the food are in the source line, the Kitchen engine producing the quantity. The results are marks on the import draft, which the member must confirm (`aiReviewed`) before a recipe is saved, so nothing is saved from a model answer without a person (hard rule 3) and the model does no quantity arithmetic. The recipe's provenance records the model.

Issue 165, [ADR 0031](../decisions/0031-reading-scans-and-photos-with-a-model.md): a third capability, `ReadRecipeFromImage`, the first to take attachments (`IModelGateway.AskAsync` with `ModelAttachment`s: a PDF, JPEG or PNG). It reads a file code found no text in, in one call, to the same answer shape as `ExtractRecipe`. Every part of its draft is marked as AI's and needs the member's confirmation, and there is no text to check it against. Defaults: the small Claude model on Bedrock and Anthropic; none on OpenAI and OpenAI-compatible (which are never sent a PDF).

## MCP server

Built ([ADR 0061](../decisions/0061-mcp-server-with-access-tokens.md), issue 227): Streamable HTTP, stateless, at `/mcp`, with `search_recipes`, `get_recipe` (scale as an exact fraction, servings, units US, Metric or Weight), `get_week_plan` and `get_shopping_list`, all read-only with titles, descriptions, hints and output schemas, reached with a member-made access token in `Authorization: Bearer` (made on `/account`, shown once, only its hash kept). Also built ([ADR 0062](../decisions/0062-mcp-shopping-list-changes.md), issue 229): a token carries a permission, read only or read and change the shopping list, and a token with the second sees `update_shopping_list` (add by text, check, uncheck and remove by item id, up to 50 entries in order; removing is held unless the call says `confirm: true`). A read-only token is not shown the tool and is refused if it calls it. Also built ([ADR 0063](../decisions/0063-mcp-week-plan-tools.md), issue 231): permissions are a set, every token sees `propose_week_plan` (the app's own proposal by code, nothing saved) and a token with `ChangeWeekPlan` also sees `commit_week_plan` (add meals only, one change, all or nothing). Also built ([ADR 0064](../decisions/0064-mcp-save-recipe.md), issue 233): a token with `ChangeRecipes` also sees `save_recipe` (make a recipe from ingredient lines the server reads, or replace a whole recipe at the version `get_recipe` gave; the answer names the lines the parser could not read and any look-alike recipe; a made recipe records the token's name as its source; never deletes or touches the photo). Not built: OAuth (shape item 2 below), the other tools in the table, other tools that change data.

### Shape

1. Streamable HTTP, stateless, at `/mcp` on the main host.
2. OAuth 2.1 with our own authorization server: protected resource metadata, PKCE, resource indicators, refresh rotation, both Client ID Metadata Documents and dynamic client registration.
3. About 16 intent-level tools, not a mirror of the REST API. Community servers with 60 to 300 tools exist for other apps; research and client guidance both favour fewer, well-described tools.
4. Every tool has a title and read-only, destructive and open-world hints. Destructive tools require an explicit confirm argument. A tool that changes data is offered only to a token made with its permission.
5. Anything that changes a lot of data is two tools: propose, then commit.

### First tool set

| Area | Tools |
|---|---|
| Recipes | `search_recipes`, `get_recipe` (with scale and unit options), `save_recipe` (structured create or update), `import_recipe` (URL or text, returns a draft), `log_cook` |
| Planning | `get_planning_context` (eaters, verdicts, recency, pantry, calendar constraints), `propose_week_plan` (built, [ADR 0063](../decisions/0063-mcp-week-plan-tools.md)), `validate_plan`, `commit_week_plan` (built, add only), `get_week_plan` |
| Pantry | `get_pantry`, `update_pantry` (batch), `what_can_i_make` |
| Shopping | `get_shopping_list`, `update_shopping_list` (batch add, check, uncheck, remove; built, [ADR 0062](../decisions/0062-mcp-shopping-list-changes.md)) |
| Cookbooks | `list_cookbooks`, `propose_cookbook_changes` |

### Inline widgets

The MCP Apps extension lets a tool return an interactive view that Claude and ChatGPT both render inline. A week-plan grid, a recipe card and a pantry confirmation list are good candidates. This is Phase 4; every tool returns useful text and structured content without it.

### Risks

1. The authorization server is security-critical code against a specification that is still moving (dynamic registration is being replaced by Client ID Metadata Documents). OpenIddict does not provide the metadata-document flow, so we write and test it ourselves.
2. ChatGPT's write-tool access for consumer plans was unclear at research time. If it is read-only for some plans, those users get reading and planning advice but commit in the app.
3. Directory listing in Claude and ChatGPT needs one canonical hosted instance. Self-hosters would add it as a custom connector.

## Meal planner

Built ([ADR 0051](../decisions/0051-week-plan-by-hand.md), issue 207): a week plan by hand. One plan per household and week, named by its Monday, with meals (a recipe at an exact scale, or eating out) per day, who eats, a note, moved by mouse, touch and keyboard, online only. Also built ([ADR 0052](../decisions/0052-shopping-list-from-a-week.md), issue 209): the recipes of a week go on the shopping list in one step, a recipe planned more than once at the sum of its scales, and the week remembers when it was added. Also built ([ADR 0053](../decisions/0053-leftovers-in-the-week-plan.md), issue 211): leftovers of an earlier recipe meal of the same week, planned by hand, after their source, with the source's scale offered (twice, or as it is), removed with the source. Also built ([ADR 0055](../decisions/0055-suggest-meals-by-code.md), issue 215): "Suggest meals", the filter, score and pick of the approach below by code only (verdicts, time since cooked, last week), shown as a proposal with reasons and two alternates per day, with a swap, a way to leave a day out, "Suggest others" and an accept that adds the picks as ordinary meals in one change; nothing is saved before the accept. Also built ([ADR 0057](../decisions/0057-foods-an-eater-does-not-eat.md), issue 219): foods an eater does not eat, kept per eater as allergy or avoided by catalogue food, named on a recipe, and Suggest meals leaves out a recipe with a line matched to any of them and says how many it left out (the first part of the Filter below). Also built ([ADR 0059](../decisions/0059-food-warnings-on-the-week-plan.md), issue 223): each planned meal on `/plan` names the foods its own eaters do not eat (leftovers by their own eaters, from their source's recipe), with the limits text once; nothing is blocked. Also built ([ADR 0060](../decisions/0060-calendar-feed.md), issue 225): the calendar feed, the plan as an iCalendar address a household subscribes to, secret and replaceable, read without signing in. Not built: dietary flags and diet labels, "may contain", time per night, variety, ingredient overlap, the solver, a model's explanations, lock and regenerate, leftovers proposed by the solver and checked against yields, leftovers across weeks, pantry subtraction and keeping the list in step with the plan, the "How did it go?" prompt, live updates and the MCP tools.

### Approach: generate, solve, explain

An LLM asked to plan a week from 400 recipes forgets constraints and repeats itself. A solver alone cannot explain itself or handle "something cosy". We use each for what it is good at.

1. **Filter.** Hard constraints remove recipes: dietary flags and allergens per eater, time available that night, equipment, excluded foods. Built: excluded foods and allergens per eater, matched by code to a recipe's ingredient lines ([ADR 0057](../decisions/0057-foods-an-eater-does-not-eat.md)); the rest is not.
2. **Score.** Each remaining recipe gets a score per slot from: eater verdicts (a kid refusal weighs heavily), time since last cooked, pantry fit including substitutes, use of items nearing use-by, season, effort against the night's time budget.
3. **Solve.** A constraint solver (OR-Tools CP-SAT, with beam search as a fallback) picks the week: the right number of dinners, variety across cuisine and protein, ingredient overlap so a bunch of cilantro gets used up, and leftovers as paired slots ("cook double on Tuesday, eat Thursday").
4. **Explain.** A model writes one line per meal on why it was chosen and offers two alternates per slot. It may suggest swaps; every suggestion is passed through `validate_plan`.
5. **Approve.** The plan is a proposal. You swap, lock, regenerate the unlocked slots, then accept. Accepting produces the shopping list, less what the pantry holds.

### Inputs you set each week

1. Which nights need a dinner, and which are out or busy.
2. Who is eating each night.
3. How many leftover nights, and whether leftovers are lunch or dinner.
4. Free-text wishes ("one soup, use the pork shoulder").
5. Pantry-first strength: a dial from "shop freely" to "avoid the store".

### Driven from Claude or ChatGPT

The same engine sits behind the MCP tools. The user's model calls `get_planning_context`, then `propose_week_plan` with constraints, discusses the result, and calls `commit_week_plan`. Today `propose_week_plan` takes only a week and days and `commit_week_plan` only adds. Its own suggestions go through `validate_plan`, so a plan made in chat obeys the same rules as one made in the app.

### What makes it improve

The cook log. Each cooked meal records a verdict per eater and a note. After a planned meal's date passes, the app asks one question: "How did it go?"

Built (issue 194, [ADR 0045](../decisions/0045-cook-log.md)): recording a cook by hand, with a date, a scale, a note and a verdict per eater (Loved, Liked, Tolerated, Refused), shown on the recipe with each eater's latest verdict. "How did it go?" is built on `/plan` ([ADR 0054](../decisions/0054-how-did-it-go.md), issue 213): after a planned recipe meal's day it asks, and Record it makes a cook log entry that remembers the meal while Did not cook it marks the meal not cooked, with an Undo; the plan says how many meals wait in this week and the last. Not built: a prompt outside `/plan`, linking from cook mode, verdicts for leftovers and eating out, and using verdicts to plan.

## AI cookbook organisation

1. On request, or when a cookbook passes a size threshold, the app proposes: sections, tags, recipes that look like duplicates or near-duplicates, recipes that belong in another cookbook, and recipes nobody has cooked or everybody refused.
2. Suggestions come from embeddings and clustering first, with a model naming the clusters and writing the rationale.
3. The result is a proposal shown as a before and after tree. Accept all, accept some, or dismiss. Nothing moves on its own.

## Behaviour

1. Given a week with five dinners and one leftovers night, when I ask for a plan, then I get five recipes and one leftovers meal that follows the recipe it comes from, and that recipe is scaled to cover both.
2. Given an eater who refused a recipe twice, when a plan is proposed for a night that eater is present, then that recipe is not in it.
3. Given chicken thighs marked use-by Thursday, when a plan is proposed with pantry-first set high, then a recipe using them is scheduled on or before Thursday.
4. Given a proposed plan, when I lock two meals and regenerate, then the locked meals stay and the others change.
5. Given I accept a plan, when I open the shopping list, then it holds the merged ingredients for the week less what my pantry has.
6. Given I have connected Claude to Kung Food, when I say "add eggs and milk to the list", then both appear on the household list within seconds.
7. Given my model suggests a plan containing a recipe an eater is allergic to, when it commits the plan, then the commit is rejected with the reason.
8. Given no AI key is configured, when I import a recipe from a site with structured data, then the import still succeeds.
9. Given a cookbook organisation proposal, when I accept only the suggested sections, then recipes are grouped and no recipe is removed or merged.

## Phasing

1. Phase 1: model gateway with import parsing only.
2. Phase 2: cook log and verdicts, planner (filter, score, solve, explain), MCP server with the first tool set.
3. Phase 3: pantry-aware planning, cookbook organisation, photo capture.
4. Phase 4: inline widgets, directory listing.

## Open questions

1. Whether small models' vision is good enough for pantry photos was not verified; test on real shelf photos before choosing.
2. ChatGPT consumer write access needs a direct check when we build the connector.
3. Alexa+ accepting MCP servers is in preview with no date. If it ships, our server may be the Alexa integration.
4. Whether the planner should cover breakfasts and lunches, or dinners only at first. I assume dinners plus leftover lunches.
