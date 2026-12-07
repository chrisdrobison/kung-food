# Vue UI ecosystem for the household recipe + meal-planning PWA (research as of 2026-12-06)

Legend: **[V]** = verified on a primary page/registry/API (GitHub API, npm registry, unpkg package contents, official docs/blog) fetched today. **[U]** = unverified (secondary source, prior knowledge, or inference). Star counts and "last push" come from the GitHub REST API on 2026-12-06; versions/dates from the npm registry.
Caveat: several docs sites render client-side, so the fetch tool could not read them. Component inventories were therefore verified from published npm package contents (unpkg), not from rendered doc pages. Visual-quality opinions are my judgement from knowledge of the libraries' demos, not a measured test, and are marked [U]. Reddit/blog sentiment was only thinly searchable; pain points below are mostly from structural evidence (licences, deps, issue counts) and are mostly [U].

---

## 1. Vue core status

| Item | Finding |
|---|---|
| Latest stable | **Vue 3.5.47, 2026-12-03** [V npm: `vue@latest`]. 3.5.x patch every ~1-2 weeks (3.5.46 on 2026-11-20) [V GitHub releases API]. |
| Vue 3.6 / Vapor | **3.6.0-rc.18 (2026-12-04) is still a release candidate** (dist-tag `rc`) [V]. RC phase began with rc.1 on 2026-07-18: "completed the intended feature set for Vapor Mode"; reactivity rewritten on alien-signals. Vapor is "100% opt-in", supports a subset of APIs, and features depending on VNodes/the instance proxy are unavailable in Vapor components [V rc.1 release notes]. Five months of RCs (18 so far) with Vapor fixes still landing weekly means **do not build on Vapor for this app**; it is irrelevant to the UI decision. A Chinese article claims 3.6 "released" in July 2026 and "Vue 4.0 started"; that conflicts with npm/GitHub and is [U]/likely wrong. Reka UI already has a `vapor` source folder [V unpkg], so libraries are preparing. |
| Vite | **Vite 8.4.1 (2026-12-02)**, Rolldown-powered single bundler; stable announced 2026-03-12 [V vite.dev blog via search + npm]. |
| Nuxt vs plain SPA | Nuxt 4.7.1 (2026-11-30) [V npm]. With our own ASP.NET API and an offline PWA, **a plain Vue 3 + Vite SPA is the better fit**; Nuxt adds Nitro/SSR we do not need. The leading library (Nuxt UI) has an official plain-Vue/Vite installation path [V ui.nuxt.com Vue install page]. SSR is optional. |
| Router | vue-router 5.6.1 (2026-12-02) [V npm]. |
| Pinia | **Pinia 4.1.0 (2026-10-14)**, peer Vue ^3.5.11, ~6.7 kB gz [V npm/bundlephobia]. 14.8k stars, pushed 2026-12-06 [V]. Still the official store. |
| PWA | **vite-plugin-pwa 2.0.0 (2026-10-03)**, peer Vite up to ^8, workbox-build/window ^7.4.1, needs Node >= 20.19 [V npm, README]. 4.3k stars, pushed 2026-12-01. Cadence: 1.1.0 Oct 2025, 1.2.0 Nov 2025, 1.3.0 May 2026, 2.0.0 Oct 2026 [V releases API]. **Workbox 7.4.1 (2026-05-04)** is the latest Workbox on npm; Google's Workbox repo is alive (pushed 2026-12-05, 13k stars) but releases are slow [V]. Verdict: PWA tooling is solid and boring. |
| Release cadence | vue 3.5.x patches weekly-ish; Vite minor monthly; Nuxt minor monthly [V]. |
| VueUse | 15.1.0 (2026-11-23) [V]. Useful for `useDark`, `useOnline`, `useShare`, `useMediaQuery`, etc. |

---

## 2. Library survey

### 2A. Styled / full libraries

| Library | Latest (date) | Stars / last push | Licence & cost | Cadence / backing |
|---|---|---|---|---|
| **Nuxt UI 4** (`@nuxt/ui`) | 4.13.1 (2026-11-23) | 7.1k / 2026-12-06 | **MIT, fully free; the former Pro suite was merged in at v4 (Sept 2025)** [V nuxt.com blog + npm licence + `@nuxt/ui-pro` frozen at 3.3.7 on 2025-10-23] | Minor roughly every 2-5 weeks (4.12.0 Oct 15, 4.13.0 Nov 18) [V]. NuxtLabs, now part of Vercel [V blog]. 226 open issues. |
| **PrimeVue 5** | 5.0.6 (2026-11-27) | 14.5k / 2026-12-03 | **No longer open source.** v5 is under the "PrimeUI License": free Community licence only for orgs < $1M revenue, < 5 developers, < 10 employees, < $3M funding, plus individuals/non-profits; needs a licence **key** renewed every 12 months; commercial $599/dev (2026), $799 (2027) [V primeui.dev/nextchapter, LICENSE.md in the npm package]. Last MIT line is 4.5.5 (2026-04-08), **security fixes only**; the GitHub repo is read-only for issues [V README]. | 5.0.0 on 2026-07-15, then ~monthly patches [V]. |
| **Vuetify 4** | 4.3.6 (2026-12-01), 4.4.0-beta.1 (2026-12-06) | 41.1k / 2026-12-06 | MIT (npm) [V]; GitHub API says "other" but npm field is MIT | Very active, ~weekly patches [V]. Core team + paid sponsors/Enterprise. 291 open issues. |
| **Quasar** | 2.36.0 (2026-11-26) | 27.2k / 2026-12-03 | MIT [V] | Patch every ~4-5 days [V]. Only 64 open issues. Community-funded. |
| **Naive UI** | 2.45.3 (2026-08-27) | 18.6k / 2026-11-14 | MIT [V] | Slower: last npm release 3+ months ago [V]; 720 open issues. |
| **Element Plus** | 2.14.9 (2026-11-27) | 27.9k / 2026-12-03 | MIT [V] | Active; 1,180 open issues; desktop/admin-oriented [U]. |
| **Ant Design Vue** | 4.2.6 (**2024-11-11**) | 21.7k / pushed 2026-12-05 | NOASSERTION on GitHub (MIT historically [U]) | **Last npm release over two years ago** [V]; treat as stagnant. Exclude. |
| **Ionic Vue** | 9.0.15 (2026-12-02) | 52.8k (whole Ionic framework) / 2026-12-07 | MIT [V] | Very active. Web-components + iOS/MD "modes"; strongest for native-feel mobile but an opinionated navigation model (ion-router-outlet/IonPage) [U]. |
| Newcomers | **Vuetify v0** (`@vuetify/v0`, now a dependency of Vuetify 4 [V]) is a headless core; not yet evaluated deeply. Nuxt UI is itself the main "newcomer" success story. | | | |

### 2B. Headless / copy-in

| Library | Latest (date) | Stars / last push | Licence | Notes |
|---|---|---|---|---|
| **Reka UI** (ex Radix Vue) | 2.12.0 (2026-11-27); 3.0.0-alpha.1 (2026-12-04) | 7.0k / 2026-12-06 | MIT | Monthly minors [V]. Peer Vue >= 3.5.22. Deps: floating-ui, @internationalized/date, tanstack virtual [V]. Primitives in repo [V GitHub contents]: Autocomplete, Combobox, Calendar, RangeCalendar, DateField, DatePicker, DateRangePicker, TimeField, MonthPicker, YearPicker, Dialog, AlertDialog, **Drawer**, Popover, Tooltip, Toast, DropdownMenu, ContextMenu, Menubar, Tabs, ToggleGroup, Listbox, Tree, TagsInput, Splitter, Stepper, ScrollArea, Slider, Select, NumberField, PinInput, Form, ColorPicker, Rating, Carousel. No drag-and-drop, no file upload, no cropper, no command palette primitive (Combobox/Listbox composition). |
| **shadcn-vue** | 2.9.0 (2026-10-28) | 10.9k / 2026-12-06 | MIT | Copy-in CLI; styled wrappers over Reka UI + Tailwind. ~70 components incl. Drawer, Sonner, Command, Combobox, Calendar, Date Picker, Data Table, Sheet, Sidebar, Tags Input, Field, Form (guides for VeeValidate, TanStack Form, Formisch) [V component list]. No sortable. Code lives in our repo, so we own all drift. |
| **Headless UI Vue** | 1.7.23 (**2024-09-09**) | repo (React-centric) pushed 2026-04-13 | MIT | **Effectively abandoned for Vue** [V npm]. Exclude. |
| **Ark UI Vue** | 5.40.1 (2026-11-23) | 5.5k / 2026-12-07 | MIT | Active (Chakra team, Zag.js state machines). Strong, smaller community than Reka in Vue [U]. |
| **PrimeVue Unstyled / Volt** | Volt repo not found on GitHub; unstyled mode is part of PrimeVue, so now under the PrimeUI licence | | | Moot given licensing. |
| **daisyUI** | 5.8.3 (2026-11-26) | 43.1k / 2026-11-26 | MIT | Pure CSS classes (Tailwind plugin), framework-agnostic; no behaviour/a11y primitives. Needs Reka/own JS for overlays. Themeable via CSS variables; good for fast branded look but "daisy-looking" by default [U]. |
| **Flowbite Vue** | 0.5.0 (2026-11-19) | 955 / 2026-11-19 | MIT | Pre-1.0, small community [V]; skip. |

---

## 3. Per-contender rubric

### Nuxt UI 4 (works in plain Vue/Vite)

1. **Maintenance:** 4.13.1, 2026-11-23; MIT; free; 7.1k stars; frequent releases; Vercel-backed [V]. Requires Tailwind 4 and Vue (Reka UI peer >= 3.5.22). Pro components (Dashboard layout, Chat, Editor, Page sections, etc.) all free now [V component list].
2. **Look:** Clean, modern, "Nuxt-flavoured" shadcn-like aesthetic [U]. De-branding is comparatively easy: semantic colour aliases (primary/secondary/success...) mapped to CSS variables via Tailwind 4 `@theme`; per-component slot class overrides through `tailwind-variants` in `app.config`/vite plugin options; dark mode via `@nuxtjs/color-mode`/VueUse; `theme.unstyled` (4.9+) strips default classes [V install docs]. Mapping #173F30 -> primary 50-950 scale and sage ground -> neutral is straightforward. Density: default sizes xs-xl per component.
3. **SPA/SSR:** both; `ui()` Vite plugin after `vue()`, wrap in `UApp`, add `isolate` to root [V].
4. **Components [V list]:** (a) **no DnD**; (b) `InputMenu` (combobox with free-text/create-item and async search via `searchTerm` v-model) and `SelectMenu`; (c) `Modal`, `Slideover`, **`Drawer`** (vaul-vue, bottom sheet; note vaul-vue last published 2025-03, 0.4.1 [V npm]), `Popover`, `Toast`, `Tooltip`, `DropdownMenu`, `ContextMenu`; (d) `Tabs`, `ToggleGroup` (segmented); (e) `Calendar`, `InputDate` (no standalone "DatePicker" component; compose InputDate + Popover + Calendar), no week-grid/meal-planner calendar; (f) **`FileUpload`** exists; camera `capture` attribute and cropping are not provided [U: not documented in what I could read]; (g) `Table` (TanStack Table + virtual dependency in package [V]), `ScrollArea`; no dedicated virtual list [V not in list]; (h) `Form`/`FormField` with Zod, Valibot, Yup, Joi, Superstruct (Standard Schema) [V peer deps]; (i) `CommandPalette` [V].
5. **A11y:** Built on Reka UI (WAI-ARIA patterns, keyboard, focus) [V Reka intro; Nuxt UI a11y page not fetchable]. No formal WCAG conformance statement found [U].
6. **Mobile:** Drawer, Slideover, responsive Dashboard sidebar; Tailwind responsive utilities make desktop-width layouts easy. Good [U].
7. **Bundle:** Barrel size is misleading; auto-import tree-shakes. Bundlephobia full-barrel: 573 kB min / 159 kB gz main chunk (+ lazily split chunks) [V]. Realistic app that uses ~15 components plus Vue, router, Reka, floating-ui, tailwind-merge: roughly 130-200 kB gz initial JS [U estimate]. Must benchmark.
8. **Pain points:** Tailwind 4 required (no Tailwind-free path); Pro-grade surface area means many transitive deps (tiptap, ai SDK peers are optional [V peer list]); `experimental.componentDetection` exists because generated theme CSS is large [V]; Drawer relies on a slow-moving vaul-vue port [V]. Smaller community than Vuetify [U].

### Reka UI / shadcn-vue (headless + copy-in)

1. **Maintenance:** Reka 2.12.0 (2026-11-27), MIT, 7k stars; shadcn-vue 2.9.0 (2026-10-28), 10.9k stars; v3 alpha of Reka in progress (breaking changes ahead) [V].
2. **Look:** Zero default look from Reka; shadcn-vue ships a neutral, clean style. Full brand control via Tailwind 4 CSS variables (`--primary`, `--background` etc.); dark theme is the standard `.dark` variable set. Best of all options at "not looking like a library."
3. **SPA/SSR:** both (Reka handles SSR ids/Teleport) [U].
4. **Components:** (a) none, see DnD section; (b) Combobox/Autocomplete/TagsInput primitives, **free-text entry supported** on Combobox/Autocomplete (Autocomplete is specifically free-form) [V exists; behaviour U]; (c) Dialog, AlertDialog, Drawer (new, in Reka main [V]; shadcn-vue Drawer currently uses vaul-vue [U]), Popover, Toast, Sonner, Tooltip, DropdownMenu; (d) Tabs, ToggleGroup; (e) **Reka Calendar/RangeCalendar/DatePicker/DateField/TimeField on @internationalized/date, among the best a11y date components in any ecosystem** [V list; quality U]; week-strip meal planner must be built; (f) none; (g) @tanstack/vue-virtual is a Reka dependency [V] and a first-rate headless virtualiser; (h) shadcn-vue Form/Field with vee-validate/TanStack Form [V]; (i) shadcn-vue `Command` (cmdk-style on Reka Listbox/Combobox) [V list].
5. **A11y:** "Aligned with WAI-ARIA design patterns; handles aria attributes, keyboard nav, focus management" [V reka-ui.com]. No WCAG conformance claim [V].
6. **Mobile:** Touch handled by pointer events; Drawer/Sheet good. Full control over tap targets.
7. **Bundle:** Per-component imports tree-shake; Reka full barrel 951 kB min / 225 kB gz [V], but a real app imports a fraction. Likely smallest of the real options (~80-130 kB gz initial incl. Vue) [U estimate].
8. **Pain points:** You own the copied components and must merge upstream fixes by hand; Radix-to-Reka rename and v3 alpha means churn; shadcn-vue lags the React original [U]; more assembly time.

### Vuetify 4

1. **Maintenance:** 4.3.6 (2026-12-01), 4.4.0 beta 12-06; 41k stars; MIT; peer Vue ^3.5 or ^3.6.0-0 (ready for Vapor) [V].
2. **Look:** Material Design 3. Polished but unmistakably Material [U]; v4 added CSS layers/MD3 theming (listed on release-notes page [V topics only]). Theming via JS theme object that emits CSS variables, SASS variables for deep customisation, and light/dark themes built in. Making it look like a custom botanical brand is possible (colour tokens, fonts, rounded/flat `defaults`) but requires fighting MD proportions, elevation and ripple [U].
3. **SPA/SSR:** both; `VNoSsr`, SSR guide exists [V component exists].
4. **Components [V from npm package]:** (a) **no DnD**; (b) `VCombobox`, `VAutocomplete` (async via items + `v-model:search`); (c) `VDialog`, **`VBottomSheet`**, `VMenu`, `VSnackbar`/`VSnackbarQueue`, `VTooltip`, `VNavigationDrawer`; (d) `VTabs`, `VBtnToggle`; (e) **`VDatePicker`, `VDateInput`, `VCalendar`, `VTimePicker`; labs: `VDateRangePicker`, `VMonthPicker`** [V]; `VCalendar` is month/week/day with events; (f) `VFileUpload`, `VFileInput`; no camera/crop; (g) **`VVirtualScroll`, `VDataTable` virtual, `VInfiniteScroll`, `VTreeview`** [V]; (h) `VForm` + `VValidation`; works with vee-validate/Zod adapters [U]; (i) **`VCommandPalette` (labs)** and `VHotkey` [V]. Also `VPullToRefresh`, `VBottomNavigation`, `VSpeedDial`, `VStepper`.
5. **A11y:** Documents WCAG 2.1 AA-oriented effort and ARIA support in docs [U]; known historic gaps in complex widgets (Combobox/Autocomplete screen-reader behaviour) [U].
6. **Mobile:** Strong: bottom nav, bottom sheet, pull-to-refresh, responsive grid, display/breakpoint composables.
7. **Bundle:** Tree-shaken via vite-plugin-vuetify; typical small app 100-150 kB gz JS plus CSS [U]; Vuetify core barrel reports 75 kB min / 27.7 kB gz [V bundlephobia, partial]. 
8. **Pain points:** Material look; CSS specificity/override battles; heavy CSS; labs components API can change [U]; breaking v3->v4 migration [U].

### Quasar 2.36

1. 2.36.0 (2026-11-26), 27.2k stars, MIT, 64 open issues, patch every few days [V]. `@quasar/app-vite` 3.10.4 (2026-11-09) [V].
2. Look: Material-ish defaults, strong Sass variables ($primary etc.) and CSS custom properties, dark mode built in; branding is easy at colour level, harder at shape/density level [U].
3. SPA/SSR/PWA/SSG/Capacitor/Electron modes built in; **PWA mode is first-class (Workbox)**, a unique plus but a framework commitment (its own CLI/build) [V description on npm; details U].
4. Components: QTable, QVirtualScroll, QDialog, QMenu, QDate, QTime, QUploader, QSelect with filter/new-value (free-text) mode, QTabs, QBtnToggle, QPopupProxy, Notify, bottom sheet via QDialog position, touch directives (v-touch-swipe, v-touch-pan, v-touch-hold) [U for names; Quasar exists and is established]. No DnD, no command palette, no cropper [U].
5. A11y: partial; Quasar docs state a focus on accessibility but have no WCAG claim [U].
6. Mobile: very good.
7. Bundle: full barrel 602 kB min / 184 kB gz [V]; tree-shaken apps typically 90-150 kB gz [U].
8. Pain: opinionated framework (own build layer); look is distinctive; fewer modern headless-style a11y behaviours.

### PrimeVue 5

1-8 short: Rich widgets (DataTable, TreeTable, DatePicker, FileUpload, AutoComplete, Dialog, Drawer, Toast, Tabs, SelectButton, VirtualScroller, OrderList/Tree drag-reorder, Listbox...) and a strong design-token theming system (Aura/Lara/Material presets, `definePreset`, dark mode selector) [U for list; presence of v5 npm [V]]. **Dealbreaker risk:** v5 requires a PrimeUI licence key, Community tier only if < $1M revenue, < 5 devs etc.; a household app qualifies for free (individual), but the key must be renewed annually, packages are distributed compiled, and **new development is closed source** [V]. The MIT 4.5.5 line receives only security fixes [V]. Bundlephobia full barrel 2.1 MB / 429 kB gz [V], PrimeVue is the heaviest of the major options when not tree-shaken. Not recommended for a long-lived project when equivalent free MIT options exist.

### Naive UI, Element Plus, Ant Design Vue, Ionic Vue (brief)

- **Naive UI:** TypeScript-first, 80+ components with CSS-in-JS runtime theming via `themeOverrides` (easy to brand programmatically; dark mode built in) [U]. Full barrel 2.2 MB / 521 kB gz [V]. Release slowdown (2.45.3, Aug 2026) and 720 open issues [V]. Desktop-oriented, weaker mobile.
- **Element Plus:** Desktop admin look; SCSS/CSS-var theming; mobile support weak [U]. 300 kB gz barrel [V]. Not a fit.
- **Ant Design Vue:** stagnant npm (2024-11) [V]. Exclude.
- **Ionic Vue 9.0.15:** Best "feels native" iOS/Android components (action sheets, bottom sheet modals, gestures, datetime picker, swipe items, reorder group with touch `ion-reorder` [U]). But iOS/MD design languages fight a custom brand, imposes its own router outlet/page lifecycle, and desktop-width layout is mediocre (split-pane only) [U]. Consider only if a Capacitor store app is planned.

---

## 4. Drag-and-drop for nested sortable lists with touch and keyboard

| Option | Version / health | Nested + cross-list | Touch | Keyboard / screen reader | Notes |
|---|---|---|---|---|---|
| **vue-draggable-plus** (SortableJS wrapper) | 0.6.1 (2026-01-11); 4.0k stars; repo `Alfred-Skyblue/vue-draggable-plus`, pushed 2026-03-13; 107 open issues [V]. 14.5 kB gz [V]. | Yes: `group` option for cross-list moves; nested sortables work (Sortable's documented nested example) but need careful `group`/`fallbackOnBody`/`swapThreshold` tuning [U] | Yes (delay-on-touch, touch threshold options [V README]) | **None.** SortableJS keyboard accessibility is a long-open issue (#1951 open since 2020) [V]. | Most proven; must add own keyboard alternative. |
| **SortableJS** (underlying) | 1.15.7 (2026-02-11); 31.2k stars; last push 2026-03-24; 532 open issues [V] | as above | Yes | No | Maintenance slow, but stable. |
| **@dnd-kit/vue** | 0.5.3 (2026-10-31), beta tag in registry; **pre-1.0**, repo 17.9k stars, pushed 2026-12-01 [V]. First npm version 2026-02-10, 127 versions since [V]. 31 kB gz [V]. Requires Vue >= 3.5 [V]. | `useSortable` + `DragDropProvider`, multiple lists/groups supported in dnd-kit core; examples are React-first [V search] | Pointer/touch sensors in core [U for Vue adapter config] | dnd-kit core ships KeyboardSensor and screen-reader announcements [U that Vue adapter exposes both]; unproven in Vue | Most modern; riskiest API stability. Nested tree sorting is DIY. |
| **Atlassian Pragmatic drag and drop** | core 4.0.0 (2026-09-24); 12.8k stars; licence NOASSERTION (Apache-2.0 historically [U]) [V]. Framework-agnostic, no Vue adapter [V "any tech stack"]. | Excellent for trees/boards (hitbox packages) [U] | Built on **native HTML5 DnD** => touch long-press behaviour is OS/browser-dependent and historically unreliable on mobile Safari/Android [U] | Provides a11y *guidelines* and expects you to build keyboard alternatives [V nav lists "Accessibility guidelines"; detail U] | Great for desktop, weak for phone-first. |
| **FormKit drag-and-drop** | 0.9.0 (2026-11-24); 2.0k stars; 14 kB gz; Vue helper `useDragAndDrop` [V] | Multi-list via shared `group` [V]; nested not documented [V] | Not stated [V]; reported touch support [U] | Not stated [V] | Pre-1.0 but rapid. |
| vue-dnd-kit (zizigy, third-party) | seen in search only [U] | sortable lists, multi-group | unknown | unknown | Small community; not evaluated. |
| `vuedraggable` | npm latest 2.24.3 (Vue 2) / `next` 4.1.0 (2020-2023) [V] | | | | Stagnant; replaced by vue-draggable-plus. |

**Best choice, late 2026:** There is **no Vue DnD library that proves out nested + touch + keyboard on its own**. Recommended approach: use **vue-draggable-plus/SortableJS** for pointer + touch reordering (proven, small), and ship a **keyboard/screen-reader equivalent that is not drag-based** (focusable row menu: "Move up / Move down / Move to section...", or a "reorder mode" with arrow keys) built from Reka/Nuxt UI `DropdownMenu`. This is also better on phones (long-press drag in a scrolling page is fragile). Prototype **@dnd-kit/vue** in a day-long spike if built-in keyboard + announcements matter; pre-1.0 status is the risk.

---

## 5. Comparison table (A = excellent, F = unusable)

| Contender | Maint. | Look/brandable | SSR/SPA | Components needed | A11y | Mobile | Bundle | Licence risk |
|---|---|---|---|---|---|---|---|---|
| Nuxt UI 4 | A | A- | A | B+ | B+ | B+ | B | none (MIT) |
| Reka UI + shadcn-vue | A- | A | A | B (assemble) | A- | A- | A | none (MIT) |
| Vuetify 4 | A | C+ | A | A- | B | A- | B- | none |
| Quasar | A | C+ | A (PWA mode) | B+ | B- | A- | B- | none |
| PrimeVue 5 | B+ | B+ | A | A- | B | B | C | **keyed licence, closed** |
| Ionic Vue | A | C (iOS/MD) | B | B | B | A | B | none |
| Naive UI | B- | B | B+ | B | C+ | C | D | none |
| Element Plus | B | C | B+ | B | C+ | D | C | none |
| Ant Design Vue | F | C | B | B | C+ | D | D | unclear |
| daisyUI (+Reka) | A | B+ | A | C (CSS only) | n/a | B | A | none |

---

## 6. Ranked top 3 for THIS app

1. **Nuxt UI 4 in a plain Vue 3 + Vite SPA (with vite-plugin-pwa).** Free MIT with the Pro suite included, Tailwind 4 CSS-variable theming maps cleanly to #173F30/#F5F6F1/#F2B632 and a dark theme, Reka-based a11y, and it already covers Drawer, InputMenu (async combobox with create), Calendar/InputDate, FileUpload, CommandPalette, Toast, Tabs/ToggleGroup, Form with Standard Schema. Dashboard/Page layout components help use of desktop width. Risk: Tailwind-4 lock-in, vaul-vue Drawer staleness, a "Nuxt-looking" default needing deliberate restyling.
2. **Reka UI primitives + shadcn-vue copy-in on Tailwind 4.** The most custom, smallest bundle, best-in-class date primitives and virtualiser dependency. Cost: more assembly and ownership of copied code. Choose if the owner wants the look to be unmistakably ours; can be mixed with #1 since Nuxt UI is built on Reka.
3. **Vuetify 4** (alt: Quasar if first-class PWA scaffolding matters more than look). The widest built-in set (VBottomSheet, VDatePicker, VCalendar, VVirtualScroll, VCommandPalette labs, VPullToRefresh) and very active; but Material proportions make a custom brand harder.

Excluded: PrimeVue 5 (keyed non-OSS licence), Ant Design Vue and Headless UI Vue (stagnant), Element Plus/Naive UI (desktop-first).

---

## 7. Overall grade for the Vue UI ecosystem, by rubric item (for Blazor/Angular comparison)

| Rubric item | Grade | Reason |
|---|---|---|
| 1. Maintenance, licensing | **B+** | Strong momentum (Nuxt UI free, Vuetify, Quasar, Reka). Deductions: PrimeVue's switch to a keyed commercial licence, abandoned Headless UI Vue/Antdv, sub-1.0 DnD and no big-corp-backed kit. |
| 2. Look and brandability | **A-** | Tailwind 4 + Reka/shadcn/Nuxt UI is the best "make it ours" story of the three ecosystems; Material libs are weaker here. |
| 3. SPA/SSR fit | **A** | Plain SPA is first-class; Nuxt optional. |
| 4. Required components | **B** | Dialog/drawer/combobox/date/command palette solid; **DnD, crop/camera capture, week planner grid are gaps**. |
| 5. Accessibility | **B+** | Reka-based stacks very good; no formal WCAG conformance claims from most libraries; DnD keyboard is poor. |
| 6. Mobile/touch | **B+** | Good sheets/pickers; Ionic/Quasar/Vuetify strong; headless options need tuning. |
| 7. Bundle size | **B+** | Tree-shakable options give ~80-200 kB gz initial; PrimeVue/Naive are heavy. (Estimates [U]: measure in a spike.) |
| 8. Pain points / risk | **B** | Library churn (Reka v3 alpha, Vue 3.6 RC), licence shocks, Tailwind 4 coupling. |
| DnD (nested, touch, keyboard) | **C+** | SortableJS wrapper works for touch but lacks keyboard; dnd-kit/vue is promising but 0.x. |
| PWA tooling | **A-** | vite-plugin-pwa 2.0 + Workbox 7.4 mature; Workbox releases slow. |

---

## 8. Gaps we would have to build ourselves

1. **Keyboard/screen-reader reordering** (move up/down/to) and nested-group moves that work with touch; announcements via an `aria-live` region.
2. **Week/meal-plan grid** (7-day x meal-slot planner with phone swipe/stack and desktop multi-column layout); library calendars are date pickers or event calendars, not planners.
3. **Camera capture + image crop/resize flow:** `<input capture>` plus Cropper.js 2.3.1 (2026-10-16 [V npm]; `vue-advanced-cropper` last updated 2024-06 [V], stale), and client-side downscaling before upload.
4. **Offline data layer:** IndexedDB cache, optimistic mutation queue, background sync, conflict policy (Workbox gives caching/Background Sync only).
5. **Install/update UX:** prompt-for-update toast, install banner (vite-plugin-pwa helpers exist).
6. **Brand tokens**: Space Grotesk/Inter, sage/forest/saffron scales, dark-theme contrast tuning (AA check of saffron on forest and sage).
7. **Virtualised recipe grid** if the library exceeds a few hundred items (use @tanstack/vue-virtual 3.13.58 [V]).
8. Free-text + async search combobox tuning (debounce, abort, "create new ingredient" row), and ingredient-line editing UX.

---

## Sources

- Vue releases: https://github.com/vuejs/core/releases, https://api.github.com/repos/vuejs/core/releases/tags/v3.6.0-rc.1, https://raw.githubusercontent.com/vuejs/core/minor/CHANGELOG.md, https://registry.npmjs.org/vue
- Vite 8: https://vite.dev/blog/announcing-vite8
- Nuxt UI v4 blog: https://nuxt.com/blog/nuxt-ui-v4 ; Vue install: https://ui.nuxt.com/docs/getting-started/installation/vue ; components: https://ui.nuxt.com/docs/components ; npm: https://registry.npmjs.org/@nuxt/ui
- PrimeUI licensing: https://primeui.dev/nextchapter, https://unpkg.com/primevue@5.0.6/LICENSE.md, https://raw.githubusercontent.com/primefaces/primevue/master/README.md
- Vuetify: https://registry.npmjs.org/vuetify, https://unpkg.com/vuetify@4.3.6/lib/components/ , https://unpkg.com/vuetify@4.3.6/lib/labs/
- Reka UI: https://reka-ui.com/docs/overview/introduction, https://github.com/unovue/reka-ui, https://unpkg.com/reka-ui@2.12.0/package.json
- shadcn-vue: https://www.shadcn-vue.com/docs/components.html
- vite-plugin-pwa: https://github.com/vite-pwa/vite-plugin-pwa, https://registry.npmjs.org/vite-plugin-pwa/2.0.0 ; Workbox: https://registry.npmjs.org/workbox-build
- Pinia: https://github.com/vuejs/pinia, https://registry.npmjs.org/pinia
- DnD: https://github.com/Alfred-Skyblue/vue-draggable-plus, https://github.com/SortableJS/Sortable/issues?q=keyboard+accessibility, https://dndkit.com/vue, https://raw.githubusercontent.com/clauderic/dnd-kit/main/packages/vue/README.md, https://drag-and-drop.formkit.com/, https://atlassian.design/components/pragmatic-drag-and-drop/about
- Bundle sizes: https://bundlephobia.com/api/size?package=<pkg> (full-barrel, not tree-shaken)
- GitHub stats: https://api.github.com/repos/<owner>/<repo>; npm: https://registry.npmjs.org/<pkg>
- Secondary (unverified sentiment): https://www.c-sharpcorner.com/article/best-vue-ui-libraries-for-2026-which-one-should-you-choose/, https://www.monterail.com/blog/vue-development-challenges-state-of-vue, https://juejin.cn/post/7662256328783200319
