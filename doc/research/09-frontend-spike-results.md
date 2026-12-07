# Frontend spike results

Date: 2026-12-06. Scope and kill criteria: [../plans/09-frontend-spike.md](../plans/09-frontend-spike.md). Outcome: Vue chosen, [ADR 0003](../decisions/0003-vue-frontend.md).

## How to read this

The same three screens (grouped ingredient editor, offline cook mode, offline shopping list) were built in Blazor WebAssembly, Angular and Vue by separate coding agents, each to the same contract and fixtures.

Two kinds of number appear below:

- **Independent**: from a shared measurement script, written by an agent that could not modify the apps. The spike code and script were deleted after the decision.
- **Self-reported**: from the agent that built that app. Treat with more caution.

The owner chose Vue before the shared script had finished, so the run was stopped. Blazor has self-reported numbers only. Nothing ran on a real phone.

## What was built with

| | Blazor | Angular | Vue |
|---|---|---|---|
| Version | .NET 11 standalone WebAssembly | Angular 22.3.2, zoneless | Vue 3.5, Vite 8 |
| UI | Hand-written components | Angular Material 3 (theme, buttons, toggles) | Nuxt UI 4 |
| Drag and drop | SortableJS via 29 lines of JavaScript | CDK drag-drop | vue-draggable-plus |
| Offline | Service worker + localStorage | Angular service worker + localStorage | vite-plugin-pwa (Workbox) |

## Results

| Measure | Blazor (self-reported) | Angular (independent) | Vue (independent) |
|---|---|---|---|
| First-load download, cook mode | 1.87 MB tuned, 2.6 MB baseline | 160 KB | 190 KB |
| Total after offline precache | not measured | 186 KB | 401 KB |
| Usable on emulated slow phone, first visit | about 11.2 s tuned, 12.4 s baseline | measurement failed (timeout) | 1.41 s |
| Usable on repeat visit | about 2 s | measurement failed (timeout) | 0.44 s |
| Offline cold start with scaling | pass | pass | pass |
| Offline list: queue, reload, sync | pass | pass | pass |
| Mouse drag, within and across groups | pass | pass | pass |
| Touch drag, within and across groups | pass | 5/5 and 5/5 | 5/5 and 5/5 |
| Keyboard reorder | pass | pass | pass |
| Typing under 4x CPU slowdown | no long tasks | no long tasks, 16 ms worst | no long tasks, 16 ms worst |
| Golden scaling rows matched | 66/66 | 66/66 | 66/66 |
| Paste sample | pass | pass | pass |
| Hand-written lines | 1,011 (C# 493, Razor 418, CSS 71, JS 29) | 728 | 748 |
| Packages installed | 25 NuGet | 396 npm | 619 npm |
| Clean production build (self-reported) | 17 to 19 s | about 4 s | about 5 s |

"Emulated slow phone" is Chromium at 390 by 844 with 4x CPU slowdown and slow 4G (1.6 Mbps down, 150 ms latency).

## Blazor against its kill criteria

Self-reported, tuned build (runtime relinking, invariant globalization, no ahead-of-time compilation).

| # | Criterion | Result |
|---|---|---|
| 1 | Touch drag across groups reliable | Pass |
| 2 | No long tasks over 100 ms per keystroke | Pass |
| 3 | Under half of editor code is JavaScript | Pass: 17 of 445 lines |
| 4 | Offline cold start, queued changes survive | Pass |
| 5 | First load under 3 MB | Pass: 1.87 MB |
| 6 | Usable within 4 s on the emulated phone, cold | Fail: about 11 s |

The failure is download time, not processing: with CPU slowdown alone it was about 2 s. Runtime relinking with invariant globalization cut the download from 2.6 MB to 1.87 MB. The largest files were the core library (528 KB), the .NET runtime (424 KB) and System.Text.Json (148 KB).

The two concerns the spike was designed around did not materialise: the editor needed almost no JavaScript, and touch drag worked.

## UI library ecosystems

Grades are the research agents' judgement. Their opinions on visual quality are unverified because library demo sites did not render for them.

| | Blazor | Angular | Vue |
|---|---|---|---|
| Overall | C+ / B- | B | B+ |
| Look and custom branding | C+ | B+ | A- |
| Offline tooling | C | C+ | A- |
| Nested drag and drop with touch and keyboard | C- | D+ | C+ |
| Upload, camera, crop | D | C | not graded separately |
| Top pick | BlazorBlueprint (one year old) | Material 3 + CDK | Nuxt UI 4 |

No ecosystem has a ready-made nested sortable list with keyboard support.

## Problems each builder hit

**Blazor**
- Blazor leaves comment markers among a container's children, which broke reordering after a SortableJS drop until all child nodes were snapshotted and restored.
- .NET 11 refuses invariant globalization without relinking, so the baseline build keeps full culture data.
- Disabling reflection-based JSON broke Blazor's own JavaScript interop.
- Full trimming removed component constructors until the app assembly was rooted.

**Angular**
- With zoneless change detection, a value read immediately after a click was stale until the handler forced change detection. This may be the cause of the failed load-time measurement; it was not investigated.
- Offline data went in localStorage because the first visit is not controlled by the service worker.

**Vue**
- Nuxt UI fetches icons from an outside service at runtime. Icons were bundled and the remote provider disabled.
- Nuxt UI inputs do not forward `data-testid` to the inner input, so native inputs were used.
- vue-draggable-plus needed its fallback mode for reliable mouse and touch.

**All**
- Screen wake lock could not be exercised in headless Chromium.

## Not done

1. Real iOS Safari check of offline cook mode.
2. Independent measurement of Blazor.
3. Diagnosis of Angular's load-time measurement timeout.
4. Drag over a long list that needs auto-scroll.
