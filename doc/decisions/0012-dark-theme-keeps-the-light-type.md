# 0012: The dark theme keeps the light theme's type

Date: 2026-12-07. Status: accepted.

## Context

The UX decision gave the dark theme (Night Kitchen) Manrope for headings and body, and left open whether to keep that or share the light theme's Space Grotesk and Inter. Dark must be a second set of values for the same tokens, with no per-component theme branches.

## Decision

Both themes use Space Grotesk for headings and Inter for body text. Only colour tokens change between themes. Cook mode may choose its own type later.

## Why

1. Switching font families with the theme means different metrics, so layouts shift when the theme changes and every layout has to be checked twice.
2. A third self-hosted font adds weight to the first load for a feature most visits will not use.
3. One product voice in both themes.

## Costs accepted

1. Night Kitchen's glanceable, rounded character is only partly carried; colour does that work.
2. Inter at light weights on a dark ground can look thin. Body text stays at regular weight or heavier.

Added later: see [0169](0169-green-bars-new-type-and-two-greens.md) for the heading font, now Bricolage Grotesque in both themes.
