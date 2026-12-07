# Angular UI ecosystem, late 2026 (research for Blazor vs Angular vs Vue decision)

Researched 2026-12-06. Legend: **[V]** verified on a primary page (official docs, npm registry, GitHub API/repo); **[U]** unverified / secondary source / from general knowledge. npm and GitHub numbers were pulled live from registry.npmjs.org and api.github.com on this date.

## 1. Angular current status

| Item | Finding |
|---|---|
| Latest stable | **22.3.2**, published 2026-12-01 (npm `@angular/core`; GitHub release marked Latest 01 Dec). 22.4.0-next.x in progress. [V] https://registry.npmjs.org/@angular/core , https://github.com/angular/angular/releases |
| Major release | **v22.0.0 released 2026-06-03** [V] https://angular.dev/reference/releases . v21 released 2025-11-19. |
| Cadence | Changed: **one major per ~12 months** (was 6 months before v22), 4-6 minors per major, weekly patch/next. v22.3 Nov 2026, v22.4 ~Jan 2027, v22.5 ~Mar 2027, **v23.0 ~Jun 2027**. [V] |
| Support / LTS | v22: active until 2027-06, LTS until 2028-06. v21 now LTS until 2027-06. v20 and older unsupported. [V] same page |
| Zoneless | Default since v21: "Zoneless is the default in Angular v21+" [V] https://angular.dev/guide/zoneless . Zone.js still used for some test paths (Vitest patch plugin) [V ninja-squad]. The docs page does not label zoneless "stable" explicitly; practical status: default for new apps. |
| Signals | Core model. **Signal Forms stable in v22** [V] https://blog.ninja-squad.com/2026/06/03/what-is-new-angular-22.0 . **OnPush is now the default** change detection for components (migration adds `Eager` to existing ones) [V same]. Standalone components are the norm (NgModules legacy) [U]. |
| SSR / hydration | `@angular/ssr` 22.3.0 [V npm]. **Incremental hydration is default in v22** (`withIncrementalHydration()` deprecated, `withNoIncrementalHydration()` opt-out), `provideServerRendering()` options incl. `maxResponseBodySize` 1 MB [V ninja-squad]. Event replay / hybrid rendering [U]. |
| Build tooling | `@angular/build` 22.3.0 (esbuild + Vite dev server) [V npm]; production chunk optimisation on by default, Rollup default optimiser, Rolldown experimental; SRI import map for lazy chunks [V ninja-squad]. Test runner moving Karma -> **Vitest** with `migrate-karma-to-vitest` [V]. **TypeScript 6 required; Node 20 dropped; Node 26 supported** [V]. |
| Service worker / PWA | `@angular/pwa` 22.3.0 and `@angular/service-worker` 22.3.2 exist [V npm]. Official docs: service worker is "a basic caching utility for simple offline support with a limited featureset", **security fixes only, no new features**; recommends native browser APIs for advanced needs [V] https://angular.dev/ecosystem/service-workers . Gives: app-shell/asset caching, atomic version updates, `SwUpdate`, push. Does not give: background sync (not mentioned), offline write queues (build with IndexedDB, or Workbox [U]). |
| Angular Aria | `@angular/aria` 22.3.2, peer `^22 || ^23`, MIT [V npm]. Preview in 21.0 (2025-11-19), **GA in v22** [V ninja-squad]; angular.dev overview does not itself show a stability label ("New"). Components: Autocomplete, Listbox, Select, Multiselect, Combobox, Menu, Menubar, Toolbar, Accordion, Tabs, Tree, Grid [V] https://angular.dev/guide/aria/overview . |

Takeaway: Angular is in a very healthy, fast-moving state (GitHub 101.7k stars, last push today [V]). Two caveats for this app: the service worker is deliberately minimal, and the move to annual majors plus TS 6 means one big migration a year.

## 2. Survey of UI options

Live numbers [V]: npm version/date, GitHub stars (as of 2026-12-06).

| Library | Latest (npm) | Published | Stars | Licence | Peer Angular | Notes |
|---|---|---|---|---|---|---|
| Angular Material + CDK | 22.3.2 | 2026-12-02 | 25.0k (angular/components) | MIT | ^22 \|\| ^23 | Google/Angular team; ships with each Angular release |
| @angular/aria | 22.3.2 | 2026-12-02 | (same repo) | MIT | ^22 \|\| ^23 | headless a11y directives |
| PrimeNG | 22.1.6 | 2026-11-27 | 12.5k | MIT (community); `-lts` builds under paid licence [V LICENSE.md] | ^22.1 | PrimeTek (company); 1,185 open issues |
| NG-ZORRO | 22.2.1 | 2026-11-20 | 9.2k | MIT | ^22 | Ant Design; community/Alibaba-derived design |
| Taiga UI | 5.35.0 | 2026-11-30 | 4.1k | Apache-2.0 | >=19 | 130+ components, CSS variables; 4.x LTS to 2027-01-01 [V] |
| Ionic (Angular) | 9.0.15 | 2026-12-02 | 52.8k | MIT | >=18 | Ionic 9 (Aug 2026) zoneless default, Angular 18-22 [V ionic.io blog] |
| Nebular | 17.0.0 | 2026-01-15 | 8.1k | MIT | ^21 | **Effectively stale**; no v22 build, last push Jan 2026 |
| Clarity | 18.5.1 | 2026-11-13 | 0.4k (ng-clarity mirror) | MIT | ^21.1 \|\| 22 | VMware/Broadcom enterprise look |
| ng-bootstrap | 21.0.0 | 2026-06-22 | 8.2k | MIT | ^22 | Bootstrap behaviours only; slow release cadence |
| Kendo UI Angular | 27.0.0 | 2026-12-01 | n/a | Commercial: $799-$1,299 /dev/yr (Kendo UI bundle) [V telerik.com/purchase] | 21-22 | Includes Sortable/Scheduler/Grid etc. |
| Syncfusion EJ2 | 35.2.15 | 2026-12-01 | n/a | Commercial; free community licence only if <$1M revenue, <=5 devs, <=10 employees, <$3M outside capital [V] | n/a | Heavy; internal-use limits |
| DevExtreme | 26.1.7 | 2026-12-03 | n/a (wrapper repo archived Mar 2026) | npm wrapper MIT, DevExtreme itself commercial [U] | >=20 | Not checked in depth |
| **spartan/ui** (brain+helm) | brain 1.11.2 | 2026-12-02 | 3.0k | MIT | >=21 <23 | shadcn-style; beta channel exists (1.11.3-beta.x) |
| **ng-primitives** | 0.132.0 | 2026-11-19 | 0.6k | Apache-2.0 | ^21 \|\| ^22 | Headless; **pre-1.0, breaking changes possible in minors** [V] |
| Flowbite Angular | 21.0.0 | 2026-01-13 | (flowbite core 9.4k) | MIT | >=21 <22 | **No v22 build yet** [V npm] |
| daisyUI | 5.8.3 | 2026-11-26 | 43.1k | MIT | n/a | CSS-only Tailwind plugin; no behaviours/a11y logic |
| TanStack Table (angular) | 9.3.2 | 2026-11-14 | 28.7k (core repo) | MIT | >=19 | Headless tables |

Newcomers: Spartan is the notable one (shadcn port); `@rrstudioapps/ngx-command-palette` 1.5.0 (published 2026-12-05) appeared on npm search [V exists; quality [U]].

### 2A. Styled libraries, per rubric

**Angular Material (M3) + CDK**
1. Maintenance: best in class (see table). [V]
2. Look: clean M3, "looks like Google" by default but the v19+ theming is `mat.theme()` emitting CSS variables (`--mat-sys-*`) with `light-dark()` colours, `color-scheme` switch for dark, density, typography as font family or map [V] https://github.com/angular/components/blob/main/guides/theming.md . Palette input is a Sass M3 palette (tonal), so mapping #173F30 primary and #F2B632 as tertiary is feasible via a custom palette; the sage ground needs surface-token overrides [U effort]. Overlay components (dialog, menu) render outside the host, requiring `panelClass` or global token overrides [V docs]. Reviewers say deep overrides are painful [U, G2 reviews, thin evidence].
3. SSR/zoneless: first-class, tested with each Angular release [U general; docs mention zoneless default].
4. Components [V from repo dir listing]: autocomplete, bottom-sheet, button-toggle (segmented), chips, datepicker (month/year/multi-year + range), timepicker, dialog, menu, select, snack-bar (toast), tabs, tooltip, tree, sidenav, stepper, table/sort/paginator, slider. CDK: overlay, dialog, drag-drop, scrolling (virtual scroll), a11y, listbox, menu, tree, text-field, layout (breakpoints), table, clipboard. **Missing:** popover primitive (use CDK overlay), command palette, file upload / camera / crop, week or planner grid, segmented control beyond button-toggle styling, combobox with custom values (autocomplete works for free text since the input is a plain text field [U]). Virtual-scroll integration with Material components request open since 2018 (#10122, 178 comments) [V].
5. A11y: strongest of the styled libraries; Deque's review ranked Material well [U, secondary]. 
6. Mobile: responsive via CDK `BreakpointObserver`; Material M3 touch targets OK; bottom sheet exists [V]. Not "native-feeling".
7. Bundle: standalone + tree-shaking; one Material demo reported 54 kB gz JS total under non-CLI Vite build [V as reported, weak]; expect roughly 120-200 kB gz initial incl. Angular core for a small app [U, must measure].
8. Pain: theming overrides, "every minor is a risk" [U], limited advanced components (data grid, scheduler) [U].

**PrimeNG 22**
1. Maintenance: very active; PrimeTek company; MIT community; paid LTS for old majors [V]. 1,185 open issues.
2. Look: Aura (default modern), Material, Lara, Nora presets [V]. Three-tier tokens (primitive/semantic/component), `definePreset`, runtime `updatePrimaryPalette`/`updateSurfacePalette`, dark via `darkModeSelector` (system or `.app-dark`), optional CSS layer `cssLayer` to beat specificity [V] https://primeng.dev/theming . This is the most direct route to brand colours without Sass: define sage/forest/saffron palettes, set Space Grotesk/Inter in CSS. Honest look: polished but recognisably PrimeNG; "components sometimes lack Material's polish" [U].
3. SSR/zoneless: **weak spots**. July 2026 third-party audit: zoneless issue #19401 still open; only 13 of 94 inputs migrated to signal `input()`, 0 `output()` [V dev.to, author sells audits, bias]. 
4. Components (from general knowledge [U]): AutoComplete (free text supported), DatePicker, Drawer, Dialog, Toast, Tooltip, Popover, TabView/Tabs, SelectButton (segmented), FileUpload, VirtualScroller/Table virtual, OrderList, PickList, Tree with drag-drop, DragDrop directive (pDraggable/pDroppable, **not** a sortable). No week planner/Scheduler, no command palette, no image crop (Galleria/Image only).
5. A11y: states WCAG; **35 open `Component: Accessibility` issues and 57 mentioning aria** (July 2026): Menu/Menubar focus defects, Tree context menu not keyboard-reachable, DatePicker screen reader defects [V dev.to]. Deque: "most pretty accessible but lacking in some major components" [U].
6. Mobile: responsive utilities and touch ok; not mobile-first [U].
7. Bundle: larger than Material per vendor-biased sources [U].
8. Pain: version-to-version churn, migration guides, regressions admitted by founder (2024 Reddit) [U].

**NG-ZORRO 22.2.1**: very broad (dates, upload, tree, transfer, calendar, virtual scroll), stable and current [V]. Theming still **Less variables and prebuilt Dark/Compact/Aliyun theme bundles; docs do not mention CSS custom properties** [V https://ng.ant.design/docs/customize-theme/en ]. Dark mode switching = swapping stylesheets. Ant look is very recognisable and dense; hard to make "warm, consumer-food" brand. Mobile weak (desktop-first) [U]. Grade for this app: poor fit.

**Taiga UI 5.35**: Apache-2.0, 4.1k stars, CSS custom properties and built-in dark theme, 130+ components, strict TS, OnPush, tree-shakable [V README]. Honest look: distinctive, refined, somewhat fashion-forward; known for mobile-friendly design and rich date/calendar/input-files components [U]. Smaller community (4.1k stars) and "promising but maturing" [U]. SSR/a11y statements not verified [U]. Strong dark horse.

**Ionic 9 Angular**: Ionic 9 released Aug 2026, zoneless default, standalone default, Angular 18-22 [V]. 52.8k stars. Gives iOS/MD "native-feeling" components (action sheet, modal sheet with breakpoints, gestures, pull to refresh, segment, reorder group) [U]. Desktop width is its weak point (split-pane exists) and look is platform-native, not custom-brand-first (though CSS variables and shadow parts allow it) [U]. Good if the phone experience is primary; heavier for desktop-first.

**Nebular**: stale (no v22). **Clarity**: enterprise/Broadcom look, wrong fit. **ng-bootstrap**: only behaviours, Bootstrap styles, slow cadence; fine but not a differentiator. **Kendo ($799-1,299/dev/yr)** and **Syncfusion** (free only for tiny orgs, internal use only) are heavy, grid/scheduler-oriented, and their default looks are corporate; they do offer Sortable, Scheduler and good a11y claims (vendor claim WCAG 2.2 AA [U]).

### 2B. Headless / copy-in

**Angular CDK**: dialog, overlay, listbox, menu, virtual scroll, a11y (FocusTrap, LiveAnnouncer), drag-drop. Unstyled, stable, ships with Angular. [V repo dirs]

**Angular Aria** (GA v22 [V]): headless directives for combobox, listbox, select, multiselect, autocomplete, menu, menubar, toolbar, tabs, tree, accordion, grid. Combobox docs: popup coordinated via `cdkConnectedOverlay`; **filtering is "managed in user space"**; free-text/custom value and async search not documented on the page [V]. **No dialog, tooltip, popover, toast, date picker, drag-drop** (use CDK). Material will not be rewritten on top of it [U secondary].

**spartan/ui**: brain (unstyled primitives, npm) + helm (shadcn-style, Tailwind, copied into project) [V https://www.spartan.ng/documentation/introduction]. Components listed [V]: Autocomplete, Calendar, Combobox, Command, Date Picker, Dialog, Drawer, Dropdown/Context Menu, Popover, Sheet, Sonner toast, Tabs, Toggle Group, Tooltip, Data Table, Carousel, Resizable, Scroll Area, Sidebar, etc. Stars 3.0k, v1.11.2, still shipping beta tags, 69 open issues. Open issues [V]: overlay positioning, tooltip ARIA removed, menu focus loss, autocomplete blocks Enter-submit, calendar hard-coded English names/Sunday first day (#1809/#1808), **iOS sticky-header flicker when modals open (#1896)**, SSR class leftovers. No drag-drop, no file upload/crop, no week planner. Look: the shadcn aesthetic, trivially re-skinned via CSS variables/Tailwind tokens, ideal for custom brand and dark theme. Peer range `>=21 <23` means a v23 bump will need a new release.

**ng-primitives** 0.132 (Apache-2.0, 622 stars): headless, a11y focus, pre-1.0 with possible breaking changes [V]. Good complement for gaps (e.g. toast, popover, tooltip).

**Tailwind kits**: **daisyUI** is CSS only (no a11y logic, no overlay logic) so you still need CDK/Aria. **Flowbite Angular** 21.0.0 hasn't shipped for Angular 22 [V npm]; small ecosystem. Not recommended.

**Gaps in all headless options**: no ready sortable tree, no week/planner grid, no image crop, no camera upload.

## 3. Feature requirement matrix (best Angular answer per need)

| Need | Best option | Quality |
|---|---|---|
| (a) Nested DnD sortable, touch + keyboard | CDK drag-drop (touch yes, keyboard NO, nesting rough), or build on dnd-kit dom / Pragmatic DnD | see section 4 |
| (b) Combobox, async search, free text | Material autocomplete (free text), PrimeNG AutoComplete, Aria combobox/autocomplete + own async logic, Spartan combobox | good, with work |
| (c) Dialog / bottom sheet / drawer / popover / toast / tooltip / menu | Material has dialog, bottom-sheet, snack-bar, tooltip, menu; popover via CDK overlay. Spartan has all incl. Sheet/Drawer/Sonner. PrimeNG has all. Ionic has sheet modals. | good |
| (d) Tabs, segmented | Material tabs + button-toggle; Aria tabs; PrimeNG SelectButton; Spartan Tabs/Toggle Group | good |
| (e) Date picker + week grid | Material datepicker (+range, timepicker new) [V]; PrimeNG DatePicker (a11y bugs) [V]; Spartan Calendar (i18n bugs) [V]; **week planner grid: build yourself** (CSS grid + CDK drag) or Kendo/Syncfusion Scheduler (paid) | date good, grid DIY |
| (f) Upload + camera + crop | Native `<input type=file accept=image/* capture>` [U]; **ngx-image-cropper 9.1.7 (2026-08-28), MIT** [V npm]; PrimeNG FileUpload (no camera/crop) | DIY glue |
| (g) Virtualised lists/grids | CDK scrolling (`cdk-virtual-scroll-viewport`); PrimeNG virtual scroller; TanStack table + CDK | good for lists, grids DIY |
| (h) Form validation | Reactive Forms (mature) and **Signal Forms stable in v22**, which now interops with Aria [V ninja-squad]; Material form-field, PrimeNG, Spartan Field | strong |
| (i) Command palette | Spartan Command (cmdk port) [V listed]; `@rrstudioapps/ngx-command-palette` 1.5.0 [V exists]; or Aria combobox + CDK dialog | OK/DIY |

## 4. Drag and drop in Angular, late 2026

Question: nested sortable lists (recipe sections/steps/ingredients, meal slots) with cross-list moves, touch and keyboard.

| Option | Version / status | Touch | Keyboard | Nested + cross-list | Verdict |
|---|---|---|---|---|---|
| **CDK drag-drop** | ships with 22.3.2; `drag-drop` area open issues | Yes, `cdkDragStartDelay` (touch/mouse values) [V docs per search result] | **No built-in keyboard reordering.** Proposal #25468 open since 2022-08, P3, last update 2026-10-07 [V] | Cross-list via `cdkDropListGroup`/`connectedTo` works. **Nested lists: #16671 "CDK Drag Drop issues with nested lists" open since 2019 (63 comments, updated 2026-11)** [V]; "nested lists not sorting at same level", cached positions with dynamic heights, drop-list registration order workarounds [U secondary: keyholesoftware.com]. No tree drag (#13796 open) [V]. No multi-select drag (#13807) [V] | Fine for flat or one-level cross-list; weak for nested/tree |
| **Pragmatic drag and drop** (Atlassian) | 4.0.0, 2026-09-24, Apache-2.0, 12.8k stars, push 2026-12-03 [V] | Built on native HTML5 DnD: works on iOS Safari/Android via long-press but with platform-specific quirks and no custom touch gestures [U] | Not built in; Atlassian ships a separate `live-region` package (2.1.0) for screen-reader messages; you build keyboard "move" UX [V package exists] | Excellent: hitbox package for tree/list "instruction" (reorder-above/below/make-child), auto-scroll package [V packages] | Framework-agnostic core; **no Angular adapter** (only React-specific add-ons), so wrap with directives yourself (~small). Best primitive for nested trees if you accept DIY a11y |
| **dnd-kit new `@dnd-kit/dom`** | 0.5.3, 2026-10-31; repo 17.9k stars [V] | Pointer, mouse, **touch** sensors [V dndkit.com] | **Keyboard sensor** + a11y announcements [V] | Multiple containers and nested contexts claimed [V] | Adapters for React, Vue, Svelte, Solid, vanilla; **no Angular adapter** [V]; 0.x API. Use via vanilla API in an Angular directive: highest feature coverage but pre-1.0 and no Angular community |
| **SortableJS** | `sortablejs` 1.15.7, 2026-02-11 [V]; `ngx-sortablejs` 11.1.0 last published **2020**, repo last push 2024 [V] | Good (own touch handling, fallback mode) [U] | None | Nested sortables supported (nested groups) [U] | Use raw SortableJS in a small directive, not the dead wrapper. Reliable on touch, no keyboard |
| `ngx-drag-drop` 22.1.0 (2026-08-21) | native HTML5 DnD directives [V npm] | Poor on touch [U] | No | Basic | Skip |
| Kendo Sortable | commercial | yes | yes (claimed) [U] | limited | Paid |

**Recommendation**: whichever engine is chosen, **do not rely on drag as the only reorder path**. Provide explicit "Move up / Move down / Move to..." buttons and a keyboard "grab, arrows, drop" mode with `LiveAnnouncer` (GitHub's and Primer's guidance, https://primer.style/accessibility/patterns/drag-and-drop , https://github.blog/engineering/user-experience/exploring-the-challenges-in-creating-an-accessible-sortable-list-drag-and-drop/). Practical pick: **CDK drag-drop for flat and one-level cross-list moves (meal plan slots), plus your own move buttons for keyboard; Pragmatic DnD (or dnd-kit dom) for the true nested recipe tree.** Expect ~1-2 weeks to build the nested sortable properly in Angular; no turnkey library exists.

CDK limitations summarised: no keyboard DnD (open proposal 4+ years), nested lists issue open since 2019, no tree-drag, no multi-drag, drop-list measurement problems with dynamic height, sticky/scroll container quirks, drag preview rendered via clone (styling inheritance pain) [mix V/U].

## 5. Known pain points 2025-2026 (sources)

- PrimeNG: 35 open a11y issues, zoneless issue, low signal-API adoption, upgrade churn [V dev.to teardown dated 2026-07-15 by an auditor with commercial interest; G2/Reddit anecdotes [U]].
- Angular Material: override difficulty for overlays; relatively thin component set; theming moved to tokens in v19 (easier now) [V docs / U reviews].
- Spartan: still beta-tagged, overlay/focus bugs, iOS modal flicker, Sunday-first calendar [V GitHub issues].
- Service worker in maintenance mode [V].
- Annual major with TS 6 / Node 20 drop / OnPush default migrations [V].
- Vendor-written comparison blogs dominate search results (Syncfusion, Infragistics, Telerik); Reddit evidence was not retrievable via search, so community sentiment is [U].
- Bundle sizes: no reliable like-for-like 2026 measurement found; must be measured in a spike [U].

## 6. Ranked top 3 for this app

1. **Angular Material (M3 tokens) + CDK + Aria, with custom theme**. Safest maintenance and a11y; `mat.theme` tokens + `color-scheme` handle the brand palette, dark theme, Space Grotesk/Inter and density; datepicker + timepicker, bottom-sheet, dialog, snack-bar, tabs, button-toggle, virtual scroll, autocomplete all present. Costs: palette/surface mapping, overlay overrides, and DIY week grid, nested DnD, command palette, upload/crop.
2. **spartan/ui (brain + helm, Tailwind) with CDK for DnD/virtual scroll**. Best look-control (it is your code), pairs naturally with sage/forest/saffron CSS variables and a dark theme; has Sheet/Drawer/Sonner/Command/Combobox/Calendar. Risks: beta-tagged, small team, iOS modal and i18n calendar bugs, Tailwind dependency, v23 compatibility lag risk.
3. **PrimeNG 22 (Aura preset via `definePreset`)**. Fastest to broad coverage (AutoComplete, DatePicker, Drawer, FileUpload, Toast, OrderList, Tree DnD) and good token theming, but weaker a11y, zoneless/signal gaps, and it still looks like PrimeNG at the edges.
   Honourable mentions: Taiga UI (strong mobile-ish design, CSS vars) and Ionic 9 (if phone-native feel outweighs desktop width).

## 7. Grades for the Angular UI ecosystem (A-F)

| Rubric item | Grade | Why |
|---|---|---|
| 1 Maintenance | A | Material/CDK/Aria, PrimeNG, Spartan all shipped within the past 2 weeks; all on v22 [V] |
| 2 Look and theming | B+ | Material tokens, PrimeNG presets, Spartan/Tailwind all brandable; good dark mode; non-trivial effort to not look like the library |
| 3 SSR / zoneless fit | B+ | Core is excellent (zoneless default, incremental hydration); PrimeNG lags |
| 4a Nested DnD (touch + keyboard) | D+ | No keyboard in CDK, nesting weak, no Angular adapters for better engines |
| 4b Combobox async + free text | B | Aria/Material/PrimeNG cover, async is user-space |
| 4c Overlays (dialog, sheet, popover, toast, tooltip, menu) | A- | Complete in Material, Spartan, PrimeNG |
| 4d Tabs / segmented | A | |
| 4e Date picker / week grid | B- | Date picker good; week/planner grid DIY or paid |
| 4f Upload + camera + crop | C | Only crop lib plus native input; no integrated component |
| 4g Virtualisation | B+ | CDK virtual scroll solid; grids DIY/TanStack |
| 4h Forms | A | Signal Forms stable + Reactive Forms |
| 4i Command palette | C+ | Spartan/new community libs only |
| 5 Accessibility | B | Material/CDK/Aria strong; PrimeNG and Spartan have known gaps |
| 6 Mobile/touch | B- | Material/Spartan adequate; Ionic/Taiga better but trade-offs; no first-class bottom-sheet gesture polish in Material |
| 7 Bundle size | B- [U] | Tree-shakeable standalone; Angular baseline heavier than Vue/Svelte; not measured |
| 8 PWA / offline (extra) | C+ | SW maintenance-only, basic caching; offline writes DIY |
| Overall | B | |

## 8. Gaps we would build ourselves

1. Nested sortable recipe/meal-plan tree with touch + keyboard + screen-reader announcements (wrap Pragmatic DnD or dnd-kit dom, plus move buttons).
2. Week/planner grid (CSS grid + day columns + drag between slots).
3. Combobox wrapper: async search + "create new ingredient" free text on top of Aria/Material autocomplete.
4. Camera capture + crop + upload pipeline with offline queue (ngx-image-cropper + native input + IndexedDB).
5. Command palette (Spartan Command or custom Aria+CDK dialog).
6. Offline strategy beyond `ngsw` (write queue, background sync fallback, conflict handling, Workbox optional).
7. Brand theme layer: sage/forest/saffron tokens, Space Grotesk + Inter, dark theme, desktop multi-pane layout.
8. Bundle-size and a11y verification spike (not measurable from docs).

## Sources

- Angular releases/LTS: https://angular.dev/reference/releases ; https://github.com/angular/angular/releases
- Angular 22: https://blog.ninja-squad.com/2026/06/03/what-is-new-angular-22.0 ; zoneless https://angular.dev/guide/zoneless ; service workers https://angular.dev/ecosystem/service-workers ; Aria https://angular.dev/guide/aria/overview , https://angular.dev/guide/aria/combobox
- Material theming: https://github.com/angular/components/blob/main/guides/theming.md ; issues https://github.com/angular/components/issues/25468 , /16671 , /10122 , /13796 , /13807
- PrimeNG: https://primeng.dev/theming ; https://github.com/primefaces/primeng/blob/master/LICENSE.md ; https://dev.to/filip_luca_artificial_sense/the-most-complete-angular-ui-library-has-35-open-accessibility-bugs-a-fair-teardown-of-primeng-on-3c44
- NG-ZORRO theme: https://ng.ant.design/docs/customize-theme/en
- Taiga: https://github.com/taiga-family/taiga-ui
- Ionic 9: https://ionicframework.com/docs/angular/zoneless ; https://ionic.io/blog/?p=6843
- Spartan: https://www.spartan.ng/documentation/introduction ; https://github.com/spartan-ng/spartan/issues
- ng-primitives: https://github.com/ng-primitives/ng-primitives
- DnD: https://github.com/atlassian/pragmatic-drag-and-drop ; https://dndkit.com/ ; https://github.com/clauderic/dnd-kit ; https://primer.style/accessibility/patterns/drag-and-drop ; https://github.blog/engineering/user-experience/exploring-the-challenges-in-creating-an-accessible-sortable-list-drag-and-drop/ ; https://keyholesoftware.com/angular-material-drag-and-drop-strengths-and-limitations
- Pricing: https://www.telerik.com/purchase/kendo-ui ; https://www.syncfusion.com/products/communitylicense
- Registry data: https://registry.npmjs.org/<package> ; GitHub API repos/<owner>/<repo>
