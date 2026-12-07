# Frontend spike

Status: closed 2026-12-06. The owner chose Vue before the shared measurement run was completed for all three. The throwaway code was deleted after the decision (last commit `1fb0ee0`, never pushed); paths under `spikes/` below describe how it was laid out. Findings are in [../research/09-frontend-spike-results.md](../research/09-frontend-spike-results.md).

## Question

Which frontend should Kung Food use: Blazor WebAssembly, Angular or Vue? The same three screens are built in each, to one contract, and measured by one script.

Widget libraries: the "no widget library" preference applies to Blazor only. Angular and Vue may use a good existing library. Each contender uses the top pick from its UI-library research ([06](../research/06-ui-libraries-blazor.md), [07](../research/07-ui-libraries-angular.md), [08](../research/08-ui-libraries-vue.md)).

## Shape

```
spikes/
  host/      ASP.NET minimal API + static file host. One instance per contender.
  fixtures/  Recipe JSON, golden tables, paste sample. Shared by all.
  blazor/    Standalone Blazor WebAssembly app      -> port 5101
  angular/   Angular app                            -> port 5102
  vue/       Vue app                                -> port 5103
  measure/   Playwright script that tests and measures all three
```

Each contender ships a `build.sh` that writes a production build to `dist/`. The host serves that folder and the API from one origin:

`dotnet run --project spikes/host -- --dist spikes/<name>/dist --port <port>`

Not under Aspire: this is throwaway code and the AppHost does not exist yet.

## The three screens

Visual style: pale sage ground `#F5F6F1`, white surfaces, forest green `#173F30` primary, saffron `#F2B632` highlight, ink `#16211C`, Inter body, Space Grotesk headings. Rough is fine; unusable is not. Must work at 390 px and 1360 px wide.

### `/editor`: grouped ingredient editor

1. Loads `GET /api/recipe`. Shows ingredient groups, each with a title and lines.
2. A line is one text input. As the user types, the text is parsed into chips shown beside or under the input: quantity, unit, food, note. Parsing, paste and scaling behaviour is defined by `fixtures/reference.mjs`, which each contender ports to its own language. It is a spike reference, not the production algorithm in [04](04-measurement-and-scaling.md).
3. Lines reorder by dragging a handle, within a group and across groups, with mouse and with touch.
4. Keyboard: with a handle focused, Alt+ArrowUp and Alt+ArrowDown move the line, crossing into the neighbouring group at the ends.
5. "Add line" per group, "Add group", and delete on a line.
6. A paste box: pasting `fixtures/paste-sample.txt` and pressing Apply replaces the recipe's ingredients with the parsed groups and lines.

### `/cook`: cook mode

1. Loads the recipe. Shows one step at a time with Back and Next, and the full ingredient list with quantities.
2. Scale buttons ½×, 1×, 2× and a US / Metric toggle. Quantities come from a real scaling and rounding implementation, not a lookup, and must match `fixtures/golden.json` exactly.
3. A timer for steps that have one: start, pause, shows mm:ss.
4. Requests a screen wake lock and shows whether it was granted.
5. Works offline after one online visit, from a cold start.

### `/list`: shopping list

1. Loads `GET /api/list`. Tapping an item toggles it via `POST /api/list/{id}`.
2. Offline, toggles apply at once, are queued locally and survive a reload. A status shows "pending N".
3. Back online, the queue is sent and the status shows "synced".

## Test hooks

Every contender uses these `data-testid` values so one script drives all three.

| Screen | Hooks |
|---|---|
| Navigation | `nav-editor`, `nav-cook`, `nav-list` |
| Editor | `group` (with `data-group-name`), `group-title`, `line` (with `data-line-id`), `line-handle`, `line-input`, `chip-qty`, `chip-unit`, `chip-food`, `chip-note`, `line-delete`, `add-line`, `add-group`, `paste-area`, `paste-apply` |
| Cook | `scale-0.5`, `scale-1`, `scale-2`, `unit-us`, `unit-metric`, `ing` (with `data-ing-id`), `ing-qty`, `ing-name`, `step-text`, `step-prev`, `step-next`, `timer-start`, `timer-display`, `wakelock-status` |
| List | `item` (with `data-item-id`), `item-check`, `sync-status` |
| All | `app-ready` on the root element once the screen is interactive |

## What is measured

| # | Measure | How |
|---|---|---|
| 1 | First-load transfer size, compressed, for `/cook` and `/editor` | Chromium network totals, cold cache |
| 2 | Time until a scale button works | Phone emulation, 4× CPU slowdown, slow 4G, cold cache |
| 3 | Repeat-visit time to interactive | Same, warm cache with service worker |
| 4 | Offline cold start of `/cook`, scaling offline | Network off, new page |
| 5 | Offline list toggle, reload, reconnect, server state | Network off then on |
| 6 | Mouse drag within and across groups | Scripted pointer |
| 7 | Touch drag within and across groups | Scripted touch events, phone emulation |
| 8 | Keyboard reorder | Alt+Arrow |
| 9 | Typing responsiveness | Long tasks and worst frame while typing a line under 4× CPU slowdown |
| 10 | Golden scaling table | Every row of `golden.json` |
| 11 | Paste sample | Groups and lines match the expected result |
| 12 | Code size and split | Lines by language; for Blazor, share that is JavaScript |
| 13 | Build time and dependency count | Clean build, production |
| 14 | Real iOS Safari check of offline cook mode | Simulator, by hand, for the leading contender |

## Kill criteria for Blazor

Set before any code was written. Blazor is rejected if any one holds:

1. Touch drag across groups fails or is unreliable in the scripted test.
2. Typing produces long tasks over 100 ms per keystroke under 4× CPU slowdown.
3. More than half of the editor's hand-written code is JavaScript.
4. Offline cold start fails, or queued list changes are lost on reload.
5. First-load transfer for `/cook` exceeds 3 MB compressed.
6. Time until a scale button works exceeds 4 seconds on the emulated phone, cold.

If Blazor passes, it still has to be judged against the other two on effort and feel, not only on thresholds.

## Limits of this spike

1. Phone results are Chromium emulation, apart from the one simulator check. No physical iPhone.
2. The apps were written by coding agents in one pass. Code volume and polish reflect that, equally for all three.
3. Blazor size depends heavily on build settings. Per Microsoft's .NET 11 documentation:
   - .NET 11 trims more by default (metrics, tracing and hot-reload paths are dropped from published output).
   - Runtime relinking removes unused parts of the .NET runtime itself and is "particularly dramatic" with invariant globalization. It needs the `wasm-tools` workload, which requires `sudo dotnet workload install wasm-tools` on this machine.
   - `InvariantGlobalization` and `InvariantTimezone` drop culture and timezone data.
   - The Blazor Web Worker template moves heavy C# work off the UI thread. It helps responsiveness, not download size.
   - Ahead-of-time compilation makes code faster but roughly doubles size, so it is not used here.

   Blazor is measured twice: default publish, and tuned (relinking plus invariant globalization) once the workload is installed. The tuned figure is the one judged against the kill criteria.
