# 06 - Blazor UI libraries (research as of 2026-12-06)

Legend: [V] verified on a primary page (GitHub API/README/release page, NuGet API, vendor docs) fetched during this research. [U] unverified (search-snippet, memory, or inference). "Look" opinions are mine and were NOT formed from viewing live demos (docs sites of Blazor-WASM libraries did not render through the fetch tool), so they are [U] by definition.

Method limits: GitHub stats/dates come from `gh api` on 2026-12-06. NuGet dates from the NuGet v3 registration API. No r/Blazor threads were retrievable by the search tool; "pain points" lean on GitHub issues, release notes and a handful of 2025-26 blog/forum hits.

## 0. Context facts

- .NET 11 shipped (announcement dated 2026-11-10, STS) [U: InfoQ/Syncfusion blog snippets; https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11]. New in Blazor 11 includes BasePath component, TempData in static SSR, QuickGrid OnRowClick, Blazor AI components [U].
- "Supports .NET 11" in practice means: package targets net8/10 and runs on 11 (nothing in Blazor component libs is tied to a TFM beyond the Microsoft.AspNetCore.Components dependency), or ships an explicit net11.0 target. Only some libs state it explicitly (marked below).

## 1. Category A - full styled libraries

| Library | Latest (date) | Cadence | Stars / open issues | .NET 11 | Licence / cost |
|---|---|---|---|---|---|
| MudBlazor | 9.14.0 (2026-11-16) [V] | 9.11 (09-27), 9.12 (10-30), 9.13 (11-13), 9.14 (11-16): roughly monthly, sometimes weekly [V] | 10.7k / 552 [V] | README table: 9.x "Full Support" for .NET 8/9/10/11 [V] | MIT, free [V] |
| Radzen Blazor | 13.4.2 (2026-12-02) [V] | 13.3.0 (11-24), 13.4.0 (11-27), 13.4.1 (11-30), 13.4.2 (12-02): near-weekly [V] | 4.4k / 23 [V] | README: .NET 9, 10, 11 [V] | MIT, free for commercial, no revenue limit [V]. Premium themes (Material 3, Fluent...) and tools need paid Radzen Blazor Pro [V] |
| Microsoft Fluent UI Blazor | 5.1.0 (2026-11-16); v5.0.0 GA 2026-09-28; v4 line still patched (4.14.5) [V] | monthly-ish [V] | 4.9k / 48 [V] | nuspec has net8/net10/net11 groups [V] | MIT [V]. Microsoft-org repo, community maintained (Vincent Baaij, Denis Voituron) [U] |
| Blazorise | 2.4.4 (2026-11-30) [V] | frequent | 3.5k / 20 [V] | [U] | Commercial: Community licence CLOSED to new applicants; Indie EUR149/yr (org revenue < EUR25k, one project), Pro EUR590/dev/yr, Enterprise EUR990/dev/yr [V pricing page]. Revenue-threshold licence - flag |
| Ant Design Blazor | stable 1.6.2 (2026-06-16); 1.6.3-dotnet11.rc3 prerelease (2026-10-29) [V]. NuGet "latest" is a 2.0 nightly from 2025-05 [V] | ~every 2-4 months | 6.2k / 335 [V] | .NET 11 only as RC [V]; README still lists up to .NET 9 [V] | MIT [V] |
| Syncfusion Blazor | 35.2.15 (2026-11-30) [V] | very frequent | n/a (closed source) | [U] | Commercial. Community licence only if < USD 1M revenue, <= 5 developers, <= 10 employees, < USD 3M outside funding [V]. Household app likely eligible but licence key + terms apply |
| Telerik UI for Blazor | 16.1.0 (2026-12-03) [V] | quarterly + patches | n/a | [U] | Commercial subscription USD 749-1,249/dev/yr (Lite/Priority/Ultimate) [V] |
| DevExpress Blazor | 26.2.2-beta (2026-11-23) [V] | 2-3 majors/yr | n/a | [U] | Commercial, ~USD 1,100 first year ASP.NET+Blazor sub; renewals ~half [U: third-party prices; official page 404'd] |
| Blazor Bootstrap | 4.1.0 (2026-11-26); 4.0.0 2026-08-30 [V] | v3.5.0 11-2025 then v4 8-2026 | 1.25k / 199 [V] | README: .NET 8-11 [V] | Apache-2.0 [V] |
| HAVIT Blazor (Hx*) | 4.32.1 (2026-12-03) [V] | weekly | 605 / 261 [V] | [U] | MIT [V] |
| LumexUI | 2.4.0 (2026-06-21) - REPO ARCHIVED, "no longer actively maintained" [V] | dead | 525 [V] | n/a | MIT. Do not adopt |

Download scale (NuGet total, [V]): MudBlazor 44.3M, Radzen 23.9M, Syncfusion.Core 10.3M, Blazorise 7.5M, Fluent 5.0M, AntDesign 2.95M, Blazor.Bootstrap 2.9M, Havit 0.8M.

### Per-library notes (Look, theming, modes, a11y)

**MudBlazor** - Material Design look out of the box. Theming via `MudTheme` with `PaletteLight`/`PaletteDark` objects, typography and layout props, emitted as CSS variables (`--mud-palette-primary`), so brand colours, Space Grotesk/Inter and dark mode are straightforward [U on exact API; consistent with long-standing design]. Getting rid of the "Material" feel (elevation, ripple, rounded density, label animations) means heavy CSS overrides - doable, not pleasant. Render modes: README says "Static rendering is not supported" [V]; needs interactive Server/WASM/Auto; a recent open-to-closed issue "MudPopoverProvider conflicts across interactive render modes" (#14250, closed 2026-11-20) [V]. Needs its JS file. A11y: no WCAG claim [U]; open issues for focus indicators (#11735), sort label not keyboard-accessible (#13408), contrast of default theme (#9005) [V]. Components: Autocomplete (async `SearchFunc`, free text via `CoerceValue`) [U], Dialog/Drawer/Snackbar/Tooltip/Menu/Popover [U], Tabs, ToggleGroup (segmented) [U], DatePicker/TimePicker, no week-grid scheduler [U], FileUpload (no camera/crop) [U], Virtualize in Table/DataGrid [U], no command palette [U]. DropZone: see section 3.

**Radzen Blazor** - 155+ components, MIT, near-weekly releases, only 23 open issues [V], strongest free-component breadth (DataGrid, Scheduler (week/day grid), Gantt, Spreadsheet, DropZone, 30+ charts) [V README]. 9 themes with light/dark variants; free: Material, Standard, Default, Humanistic, Software; Material 3 and Fluent are Pro [V]. Theming is Sass-based, with CSS variables, and a theme-customisation tool that is a Pro feature [V partially]. Look: generic business-app; custom branding possible but you are fighting a house style [U]. Server/WASM/MAUI Hybrid listed [V]; static SSR not claimed [U]. A11y: publishes VPAT-format report, AA-compliant colour sets per theme, high-contrast option, disclaims end-product compliance [V search snippet of blazor.radzen.com/accessibility].

**Fluent UI Blazor v5** - wraps Microsoft Fluent UI Web Components (v3 generation) and has Blazor-native components [V]. v5 GA 2026-09-28, 5.1.0 in November [V]; v4 -> v5 is a breaking migration [V blog]. Look: unmistakably Microsoft/Office. Strong design-token system (CSS custom properties) so brand recolour is real, but typography/shape language stays Fluent [U]. Web-component foundation gives solid a11y primitives [U]. No sortable/command-palette/scheduler [U]. Not suited to "custom-branded, not looks like a library".

**Blazorise** - provider-agnostic (Bootstrap/Tailwind/Material/Fluent CSS frameworks). Commercial licence is the blocker: community licence closed, Indie only < EUR25k revenue, one project [V]. Skip.

**Ant Design Blazor** - Ant look (very recognisable), no stable .NET 11 build, 335 open issues, releases slowed to every 2-4 months [V]. Has Tree drag/drop. Skip.

**Syncfusion / Telerik / DevExpress** - best-in-class enterprise components with vendor WCAG 2.2/508 documentation (Syncfusion: WCAG 2.2, 508; Telerik: targets WCAG 2.2, VPAT; per-component tables) [V as self-reported claims]. Heavy, branded themes (Telerik ThemeBuilder, Syncfusion Theme Studio), but proprietary CSS you must re-skin; cost/licence overhead for a household app; Syncfusion Community licence is the only realistic route. Their DnD (Syncfusion Kanban/Sortable, Telerik) is HTML5/pointer-based [U]. Not recommended for a bespoke look.

**Blazor Bootstrap / HAVIT Hx** - thin wrappers around Bootstrap 5.3. If you want your own look you could theme via Bootstrap Sass variables, and Bootstrap is the most customisable mainstream CSS base; but component depth is thin (HAVIT: no DnD, no combobox with async+free-text beyond `HxAutosuggest` [U]), and 199/261 open issues [V].

## 2. Category B - headless / copy-in / shadcn-style

| Option | Latest (date) | Stars / issues | Licence | Notes |
|---|---|---|---|---|
| BlazorBlueprint (Components + Primitives) | 4.2.0 (2026-11-07) [V]; v4 released 2026-09-19 [V changelog]; repo created 2025-11-14 [V] | 711 / 15 [V]; NuGet downloads 222k [V] | Apache-2.0, "free offering includes the enterprise components" [V] | Styled + headless; .NET 10 minimum (v4 dropped 8/9) [V]; targets net10.0, so runs on net11 apps [U for runtime testing]. Maintained by org "blazorblueprintui", 19 contributors [V]. 149 components, 65 blueprints, 38 primitives per site [V] |
| NeoUI.Blazor (jimmyps/blazor-shadcn-ui) | 4.5.5 (2026-11-21) [V] | 70 stars [V]; 22.5k downloads [V] | MIT [V] | 75+ Tailwind shadcn-style components, .NET 10 [V] |
| Blazix (HGCollier) | active (push 2026-12-06) [V] | 13 stars [V] | MIT [V] | Headless primitives on NuGet + CLI copying styled Tailwind components into your repo as source; Server/WASM/Auto [V]. Tiny community - risk |
| LumexUI | archived | 525 | MIT | Dead [V] |
| Flowbite Blazor (themesberg) | pushed 2026-10-05 [V] | 115 [V] | NOASSERTION [V] | Tailwind/Flowbite port; small |
| daisyUI with Blazor | no dedicated library found in search [U] | - | - | Possible DIY: daisyUI CSS classes in your own components; no a11y behaviour supplied |
| Tailwind + own components | - | - | - | You own everything, incl. focus management for dialogs/popovers |

### BlazorBlueprint deep-dive (the only serious headless contender)

- Theming [V]: CSS variables in shadcn structure; shadcn/tweakcn themes drop in; light/dark built in with `theme-init.js` to avoid flash; `BbThemeScope` for scoped density/font/surface; prebuilt CSS needs no Tailwind, utilities prefixed `bb:` in own cascade layer so your Tailwind coexists. Mapping #F5F6F1 (background), #173F30 (primary), #F2B632 (accent) onto `--background/--primary/--accent` is exactly the intended path. Space Grotesk + Inter: "named fonts require application-provided font assets" [V].
- Render modes [V]: requires an interactive mode (Server, WASM, Auto); NOT usable in static SSR. Per-page interactivity gotcha: layout inherits page mode, so chrome/theme toggle go dead; must make layout chrome interactive [V README]. Needs `BbPortalHost` and silent failure if `@using BlazorBlueprint.Primitives` missing [V]. Playwright suite covers Server/WASM/Auto on Chromium and WebKit [V].
- Needs JS: yes (portal, focus trapping, positioning, sortable via SortableJS interop, charts via ECharts, rich text via Quill, PDF.js separate package) [V].
- Components [V from README/changelog]: Dialog (+DialogService, optional native `<dialog>`), AlertDialog, Sheet (4 sides), Drawer with snap points + drag dismissal, Popover, Toast (ToastService), Tooltip, DropdownMenu/ContextMenu/Menubar, Tabs (add/close/rename/reorder), ToggleGroup, Command palette (keyboard nav, dialog mode), Combobox + MultiSelect + TagInput, Select that can present as bottom sheet, DatePicker/DateInput/DateRange/DateTimePicker, Calendar, Scheduler (day/week/workweek/month, drag to move/resize), Event Calendar (month/week/agenda), DataGrid/DataView with virtualisation, Sortable (see section 3), FileUpload (drag-drop, progress/cancel/retry), mobile set (AppBar, BottomNav, QuantityStepper, Fab, SectionHeader), motion helpers, EditForm-integrated FormField wrappers, Dynamic Form, Form Wizard, 14 chart types, QR/Barcode. NOT present: image crop, camera capture UI (FileUpload is a file picker; `capture` attribute not documented) [U].
- A11y [V]: no formal WCAG claim; "ARIA, keyboard support, semantic HTML"; changelog shows ongoing keyboard fixes (e.g. Resizable handles were pointer-only until recently), so treat as young. Localisable announcements [V].
- Risks: young (repo Nov 2025; four majors in ~13 months: v2 -> v3 -> v4), breaking-change churn, effectively one dominant maintainer [U], .NET 10+ only, big surface area to trust. 15 open issues is a good sign [V].
- Last commit to main in the sample I pulled: 2026-11-07 [V]; repo pushes continue to 2026-12-06 [V].

## 3. Drag and drop for nested sortable lists with touch and keyboard

Requirement recap: nested groups, cross-list moves, touch, keyboard.

| Option | State | Nested | Cross-list | Touch | Keyboard / a11y | JS you write |
|---|---|---|---|---|---|---|
| MudBlazor `MudDropContainer/MudDropZone` | in 9.x [V] | no true nesting [U] | yes | Uses HTML5 drag events (`@ondragstart/enter/over`) [V source]; touch is flaky: #7182 open (placeholder stuck after touch drag, visible on their own docs) [V] | none in source [V partial] | 0 |
| Radzen `RadzenDropZone` | in 13.x [V] | no [U] | yes | HTML5 events [U] | none [U] | 0 |
| Microsoft "Blazor Sortable" (the-urlist/BlazorSortable) | 191 stars, last push 2024-03-09 [V]; MS dev blog announced it in 2024-01 [V] | via SortableJS group [U] | yes | SortableJS fallback [U] | none | 0, but stale |
| andhxl/BlazorSortable 8.1.0 (2026-05-18) | MIT [V]; "improved/extended" successor to the MS sample [V]; bundles SortableJS 1.15.7 [V]; 62k downloads [V] | shared `Group` names; multi-drag, swap, handle, touch-delay options [V]; nested not demonstrated in README [U] | yes (PullGroups/PutGroups) [V] | `DelayOnTouchOnly`, `TouchStartThreshold` [V] | no keyboard [U] | 0 |
| Kebechet.Blazor.SortableJS 1.15.7.1 (2026-10-28) | MIT; only ~713 NuGet downloads [V]; repo pushed 2026-12-02 [V] | README: "Connected and nested lists only need the same group name; each component registers itself regardless of nesting depth" [V] | yes | Notes on touch drags (fallback drag, stale-DOM fix) [V] | none seen [U] | 0; `MoveDecision` is WASM-only (throws on Server) [V] |
| Bit.Bortable (bitplatform) 10.7.0 stable / 11.0.0-pre-25 (2026-11-26) | MIT [V]; 5.8k downloads [V] | NuGet blurb: vertical, horizontal, grids, nested lists, handles, cross-list [U search snippet] | yes | SortableJS-based [U] | none [U] | 0 |
| BlazorBlueprint `BbSortable` | part of 4.2.0 [V] | not demonstrated; demos: basic, handle, grid, kanban, multiple lists, drop-permission, keyboard [V file list] | connected-list transfer [V] | SortableJS interop [V] | YES: Tab to item, Space pick up, arrows move, Space drop, Esc cancel; Ctrl+Left/Right moves between lists; ARIA live announcements (localised) [V] | 0 |
| Own wrapper: SortableJS (31.2k stars, last push 2026-03-24 [V]) | mature, slow-moving | native `group` + nested lists | yes | yes (fallback mode, `delay`) | none (you add) | ~50-150 lines [U] |
| Own wrapper: Atlassian Pragmatic DnD (12.8k stars, pushed 2026-12-03 [V]) | active, framework-agnostic core, ships a11y guidance and hitbox for trees [U] | designed for trees/boards [U] | yes | uses native HTML5 DnD under the hood, so touch rides on browser support (iOS long-press) [U] | you build it with their a11y helpers | ~200+ lines, no Blazor wrapper found in GitHub search [V: none] |
| dnd-kit (17.9k stars [V]) | React-specific (+ new framework-agnostic "dom" package [U]) | yes | yes | yes, with sensors | best-in-class keyboard sensor | requires React islands - not sensible in Blazor |

**Verdict (late 2026):** there is no Blazor-native drag-and-drop component that is simultaneously nested + touch + keyboard + screen-reader-announced. Everything usable is a SortableJS wrapper, and SortableJS itself has no keyboard story. Best available:

1. For nested + touch: a SortableJS wrapper (Kebechet is the one that explicitly documents nesting and touch-fallback bugs; andhxl BlazorSortable and Bit.Bortable are alternates). Library-supplied JS is bundled; you write zero JS.
2. For keyboard + ARIA: BlazorBlueprint `BbSortable` is the only one with an implemented keyboard pick-up/move/drop protocol and live announcements. Whether it nests is unverified; test before committing.
3. Whatever you pick, ship a non-drag alternative: "Move to..." menu / up-down buttons / long-press action sheet. This is also the most reliable touch UX and is WCAG 2.5.7 (dragging movements) compliant [U on spec text; well known WCAG 2.2 criterion].
4. Interop volume: using a library = 0 lines of your JS (library lazily loads SortableJS ~40-45 KB min [U]). Rolling your own SortableJS module = one ES module (init/destroy + `onEnd` callback to `DotNetObjectReference`) ~100 lines. Pragmatic DnD or dnd-kit = a bigger bespoke module, and no Blazor precedent. Server mode adds a round trip between drop and re-render (library notes document the visual race) [V Kebechet README].

## 4. Remaining feature checks (all libraries)

- **(b) Combobox with async + free text:** BlazorBlueprint Combobox ("searchable autocomplete dropdown") [V]; free-text entry not stated [U]. MudBlazor `MudAutocomplete` async `SearchFunc` + coerce options [U]. Radzen `RadzenAutoComplete`/DropDown with `LoadData` [U]. Expect to test free-text behaviour yourself.
- **(f) Upload with camera capture and crop:** nothing in any library ships both. `InputFile` can take `capture`/`accept="image/*"` through attribute splatting [U; Blazor docs not fetched; search found no confirmation]. Crop: wrappers around Cropper.js exist - `Cropper.Blazor 1.5.1` (Cropper.js 1.6.2) and `Chronos.Blazor.Cropper 1.2.16` (pairs a `<Cropper>` with an `InputFile` id) [V NuGet via search]. Quality/touch behaviour [U]. This is a build-it-yourself gap.
- **(g) Virtualisation:** built-in `<Virtualize>` in the framework [U, long-standing]; BlazorBlueprint DataGrid/DataView virtualise [V]; QuickGrid/MudBlazor/Radzen also [U].
- **(h) Validation:** all integrate with `EditForm`/`DataAnnotations`. Blueprint FormField wrappers expose label, error, EditContext wiring [V]. .NET 11 adds `[Display]` driven labels [U].
- **(i) Command palette:** only BlazorBlueprint ships one among surveyed libs [V]; others none found [U].
- **(e) Week grid:** Radzen Scheduler [V README list], Blueprint Scheduler/Event Calendar [V], Syncfusion/Telerik/DevExpress Scheduler [U]. MudBlazor has none [U] and a meal-plan grid is simpler built by hand (CSS grid + Sortable).

## 5. Rendering-mode and payload

- Almost every library listed requires an interactive mode. Explicit statements: MudBlazor "static rendering is not supported" [V]; BlazorBlueprint "require an interactive render mode" [V]. Radzen Server/WASM/MAUI [V]. Static SSR with progressive enhancement (the best mobile first-paint) is effectively unavailable for the interactive widgets; plan for Interactive Server or Auto, with plain SSR only for read-only pages (recipe view) you author yourself.
- Server mode: SignalR dependency, input round-trips (e.g. Blueprint numeric wheel step = invokeMethodAsync per event, they batch) [V]. WASM: heavy first download; known complaint class (GitHub aspnetcore #41909, Microsoft forum, 2026 blogs) [U from search snippets]. Library payloads: MudBlazor DLL is large (~1 MB+ compressed, trimmable) [U]; Blueprint prebuilt CSS plus optional ECharts/Quill/PDF.js loaded lazily or as separate package (PDF.js "over 2 MB" -> separate package [V]). No library publishes a measured WASM payload table [U]; measure with `dotnet publish` + brotli sizes before deciding.
- Blazor 11: `Microsoft.AspNetCore.Components.Gateway` replaces WASM DevServer; ICU/Intl payload reductions reported [U].

## 6. Pain points found

- MudBlazor: touch DnD bug open since 2023 (#7182, still open 2026-05) [V]; popover provider vs mixed render modes [V]; MudSelect not closing on mobile (#12661) [V]; slider on iOS Safari (#11149) [V]; MudSwipeArea blocks scroll (#10905) [V]; open proposal to drop .NET 8/9 (#14186) [V].
- Fluent v5: breaking migration from v4 [V]; docs for GA behaviour still maturing [U].
- Blazorise: closing the free Community tier [V].
- LumexUI: archived [V], the cautionary tale for tiny Tailwind-native libs; same risk for Blazix (13 stars), NeoUI (70), Flowbite Blazor (115).
- BlazorBlueprint: silent failures without `@using`/`BbPortalHost` [V]; per-page interactive layout trap [V]; .NET 10+ only; major-version churn [V].
- Ecosystem: React/Vue have far larger component and design-system ecosystems; commentary from 2026 guides [U via search snippets]. Blazor-specific: JS interop dilutes WASM benefits; Server latency; render-mode complexity [U].
- No r/Blazor threads were retrievable; do not treat community sentiment as measured.

## 7. Ranked top 3 for THIS app

1. **BlazorBlueprint (styled Components, drop to Primitives where needed).** Only option designed for "bring your own brand" via CSS variables (shadcn token model maps to the palette), built-in dark mode and density scope, mobile primitives (BottomNav, AppBar, Select-as-sheet, Drawer snap points), Command palette, Combobox, Scheduler/Event Calendar, keyboard+ARIA Sortable. Cons: young, fast-moving majors, interactive-only, .NET 10+ target, nested DnD unproven, no crop/camera. Mitigate by pinning versions and wrapping each Bb component behind your own thin components.
2. **MudBlazor 9.14.** Biggest community (10.7k stars, 44M downloads), explicit .NET 11 support, MIT, monthly releases, solid forms/dialog/drawer/autocomplete set. Cons: Material look needs real effort to escape, DropZone is HTML5-drag only with open touch bugs, a11y gaps, no command palette/scheduler. Use only if you accept a Material-derived brand, with Sortable wrapper for DnD.
3. **Radzen Blazor 13.4.** MIT, near-weekly releases, 23 open issues, huge free feature set (Scheduler, DropZone, DataGrid), explicit .NET 11 support. Cons: house style, nicer themes paid, DnD basic. Pick this over Fluent for breadth; pick Fluent v5 only if you want Microsoft's token system and look.
Honorable: own components on Blueprint Primitives or Blazix (copy-in) if you want zero library look - highest control, highest cost.

## 8. Honest grades for the Blazor UI ecosystem (for cross-framework comparison)

| Rubric item | Grade | Reason |
|---|---|---|
| 1 Maintenance / licence / .NET 11 | B+ | MudBlazor, Radzen, Fluent healthy and MIT with .NET 11 statements; strong free options. Minus: commercial churn (Blazorise closed free tier), LumexUI dead, tiny shadcn ports |
| 2 Look and custom-brand theming | C+ | One credible shadcn-style option (young); mainstream libs have strong house styles; no mature design-token ecosystem comparable to Radix/shadcn |
| 3 Rendering-mode fit | C | Interactive-only widgets everywhere; static SSR support essentially absent |
| 4a Nested DnD + touch + keyboard | C- | SortableJS wrappers only; nesting documented in one small package; keyboard in one library; no turnkey nested+a11y |
| 4b Combobox async + free text | B- | Present in major libs; behaviour details need testing |
| 4c Overlays (dialog, sheet, popover, toast, tooltip, menu) | B+ | Complete in MudBlazor/Radzen/Blueprint; Blueprint has bottom-sheet patterns |
| 4d Tabs / segmented | B+ | Everywhere |
| 4e Date picker + week grid | B | Radzen/Blueprint have scheduler grids; MudBlazor none |
| 4f Upload + camera + crop | D | Nothing integrated; Cropper.js wrappers small-community |
| 4g Virtualisation | B+ | Framework `Virtualize` plus grids |
| 4h Form validation | A- | EditForm/DataAnnotations native, wrappers reduce boilerplate |
| 4i Command palette | C | One library only |
| 5 Accessibility | C+ | Commercial vendors publish WCAG 2.2/VPAT; free libs have open keyboard/focus/contrast issues; none independently audited [U] |
| 6 Mobile / touch | C+ | Blueprint has mobile primitives; MudBlazor has several open mobile bugs; HTML5 DnD touch weak |
| 7 WASM bundle / payload | C | Trimmed WASM still much larger than JS-framework equivalents [U]; no vendor publishes numbers |
| 8 Pain-point burden | C+ | Render-mode complexity, interop dilution, major-version churn, small ecosystem |
| Overall | C+/B- | Solid for line-of-business; thin for bespoke mobile-first, touch DnD, polished branded UI |

## 9. Gaps we would build ourselves

1. Nested + touch + keyboard sortable (choose SortableJS wrapper; add keyboard "move" mode, live-region announcements and a "Move to..." menu; prove nested behaviour in a spike before committing).
2. Photo capture + crop flow: `InputFile accept="image/*" capture` (verify), Cropper.js wrapper or own canvas, client-side resize before upload, orientation (EXIF) handling.
3. Meal-plan week grid with mobile (day-pager) and desktop (7-column) layouts - likely custom CSS grid even if using Blueprint Scheduler.
4. Brand layer: token mapping, Space Grotesk/Inter font files, dark-theme QA, density; a thin wrapper component set so the library can be swapped.
5. Static SSR/progressive enhancement for read-only recipe pages (fast first paint, offline/PWA) - libraries don't help.
6. Accessibility audit (axe + manual screen reader) - none of the free libraries come with conformance evidence.
7. WASM payload budget: measure (Brotli), consider Interactive Server for the household LAN/hosted case.
8. Free-text combobox behaviours (ingredient entry, "create new") - verify per library.

## Sources

- https://github.com/MudBlazor/MudBlazor , https://www.nuget.org/packages/MudBlazor , releases https://github.com/MudBlazor/MudBlazor/releases
- https://github.com/radzenhq/radzen-blazor
- https://github.com/microsoft/fluentui-blazor , https://www.nuget.org/packages/Microsoft.FluentUI.AspNetCore.Components
- https://github.com/blazorblueprintui/ui , https://blazorblueprintui.com/ , https://www.nuget.org/packages/BlazorBlueprint.Components
- https://github.com/LumexUI/lumexui (archived)
- https://github.com/ant-design-blazor/ant-design-blazor
- https://github.com/vikramlearning/blazorbootstrap , https://github.com/havit/Havit.Blazor
- https://blazorise.com/pricing
- https://www.syncfusion.com/products/communitylicense , https://blazor.syncfusion.com/documentation/common/accessibility
- https://www.telerik.com/purchase/blazor-ui , https://www.telerik.com/blazor-ui/documentation/accessibility/overview
- https://www.devexpress.com/buy , https://pricingsaas.com/companies/devexpress
- https://blazor.radzen.com/accessibility
- https://github.com/Kebechet/Blazor.SortableJS , https://github.com/andhxl/blazor-sortable , https://github.com/the-urlist/BlazorSortable , https://devblogs.microsoft.com/dotnet/introducing-blazor-sortable/ , https://www.nuget.org/packages/Bit.Bortable
- https://github.com/SortableJS/Sortable , https://github.com/atlassian/pragmatic-drag-and-drop , https://github.com/clauderic/dnd-kit
- https://github.com/MudBlazor/MudBlazor/issues/7182
- https://github.com/HGCollier/Blazix , https://blazix-ui.com , https://github.com/jimmyps/blazor-shadcn-ui , https://github.com/themesberg/flowbite-blazor
- https://www.nuget.org/packages/Cropper.Blazor , https://www.nuget.org/packages/Chronos.Blazor.Cropper
- https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11
- https://github.com/dotnet/aspnetcore/issues/41909 (WASM load time)
