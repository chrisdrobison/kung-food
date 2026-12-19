# 0126: MCP import_recipe

Date: 2026-12-18. Status: accepted.

## Context

Issue 435, part of epic 21 and Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). [ADR 0064](0064-mcp-save-recipe.md) let a member's assistant save a recipe it had written out, and left `import_recipe` out of scope because it would fetch a page. The next thing people ask is "get this recipe into Kung Food" with a link or a pasted recipe, where the member wants the app's own import (the page reader, the several-recipes split, the duplicate check) and a review before anything is saved. Out of scope: saving the draft from the assistant, `get_import` and `list_imports` tools, discarding an import from the assistant, file and Google Drive imports, a permission of its own, and any change to the import screens.

## Decision

1. **`import_recipe`** is listed only for a token or OAuth connection with `ChangeRecipes` ("Add and change recipes") and requires it by `McpAccessPolicy.ChangeRecipes`, as `save_recipe` does; a call without it is the protocol error of [0062](0062-mcp-shopping-list-changes.md). No new permission and no migration. Hints: not read-only, not destructive, not idempotent, open world (the server fetches the page).
2. **Input** is `url` (http or https) or `text` (the recipe as pasted text): exactly one. Both or neither is a tool error, sent before anything is recorded.
3. **Start** is the existing `StartImport(caller, url, text)`, so the address rules, the text limits, the several-recipes split, the page fetch, the reading by code, the model gaps of [ADR 0025](0025-model-fallback-for-imports.md) (under the household's monthly cap) and the duplicate check are the app's, unchanged. A refusal (`ImportUrlInvalid`, `ImportTextInvalid`, `ImportSourceAmbiguous`) is a tool error that says nothing was imported.
4. **Wait** is a new query, `AwaitImport(Caller, ImportId, MaxWait)`, in `KungFood.Application/Imports` and handled in `ImportsHandlers`. It reads the import every 500 ms until it is no longer `Queued` or `Fetched`, or `MaxWait` ends, then answers as `GetImport` does, using `TimeProvider` for the delay and the elapsed time. The tool waits at most 20 seconds and holds no loop and no rule.
5. **The answer** carries `importId`, `state`, `reviewUrl` (`{PublicOrigin}/recipes/import/{id}`) and `next`, a sentence for the assistant to relay. `drafted` adds the draft's title, yield, ingredient groups and step groups as text, `unsureLines` (the same notion and shape as `save_recipe`'s), `modelFilled` and `resembles` (the strongest duplicate). `needsChoice` adds `found`, the titles. `failed` adds `failure`, the sentence the import screen gives. `reading` is an import still `Queued` or `Fetched` after 20 seconds, which will appear in the app's imports. Only an invalid input is a tool error: a failed import exists and the app shows it.

## How "AI proposes, people approve" and "no quantity arithmetic" are met

The tool saves no recipe. It records an import, which is a draft the member reviews and saves on the import screen, exactly as for an import they started themselves; the assistant has no way to save it. This is a stronger form of the rule than [0064](0064-mcp-save-recipe.md) meets, since the member's approval inside the app is real. Quantities are read by code (the page reader and the Kitchen parser) from the text as sent, and the draft shows the page's lines as written; neither the tool nor the assistant works out an amount. The description tells the assistant to send the address or text as it has it and not to rewrite, convert or scale amounts. A line the parser could not read is named in `unsureLines`.

## Costs accepted and limits

1. A model may fill gaps in the draft (ADR 0025), as for any import, and spends the household's monthly allowance. `modelFilled` says so, and the member must confirm those parts in the app.
2. The tool reuses `ChangeRecipes` rather than adding a permission: a token that may save recipes may also start imports, and each import is an unsaved draft that can be discarded on the import screen. Importing can fetch a page the assistant names, under the fetcher's own guards ([ADR 0020](0020-guarded-page-fetch.md)).
3. Nothing marks the import, or the recipe saved from it, as started by an assistant: the import shows as the member's own, and the token's name is not kept or shown.
4. The wait is 20 seconds. A slow page or a model call that takes longer is answered `reading`, and the member finds the import in the app.
5. An import started through the tool that the member never opens stays in the import queue until they discard it.
