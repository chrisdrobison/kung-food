# 0002: Meziantou.Framework.Imaging for image processing

Date: 2026-12-06. Status: accepted, pending the Phase 0 check below.

## Context

We need to decode photos from phones and recipe sites, fix orientation, resize, and encode responsive AVIF and WebP variants. ImageSharp requires a licence key. NetVips, the first-draft choice, wraps a native library, which complicates containers and the Aspire-run test environment, and its HEIC support depends on how the native build was compiled.

Source: the author's post of 2026-11-30, https://www.meziantou.net/exploring-meziantou-framework-image-processing-in-dotnet-without-native-dependencies.htm, and the package's NuGet page. Figures below are the author's own and were not independently checked.

## Decision

Use Meziantou.Framework.Imaging behind an `IImageProcessor` port.

## Why

1. Fully managed, no native dependencies, AOT compatible. Same behaviour on a Mac, in CI and in a Linux container.
2. Decodes HEIC, which is what iPhones produce. This removes a known pain point.
3. Encodes AVIF and WebP, the two variant formats we want.
4. Targets .NET 10 and .NET 11. MIT licence according to the post.
5. Has resource limits that are checked before pixel allocation, which matters because we decode files from arbitrary websites.
6. Handles auto-orientation and keeps or converts colour profiles explicitly.

## Risks

1. Very new: version 1.2.x, announced a week before this decision. One maintainer.
2. Managed HEVC and AV1 codecs are large and complex. Decoder bugs on hostile input are a realistic concern.
3. Resize is slower than SkiaSharp in the author's benchmarks, markedly so on Apple silicon. This is acceptable because variants are generated in background jobs.
4. AVIF encode speed was not in the benchmarks.
5. WebAssembly support is not stated. All processing is server-side, so this does not block us.

## Constraints

1. Nothing outside the adapter references the library.
2. Every decode sets resource limits (allocation bytes, frame count) and runs in a background job, never in a request.
3. Originals are always kept, so variants can be regenerated with a different library.

## Phase 0 check

A fixture set of real images (iPhone HEIC including portrait and Live Photo stills, large JPEGs with EXIF rotation, wide-gamut photos, animated WebP, a deliberately oversized file) run through decode, orient, resize and AVIF and WebP encode. Record time and memory per image, and confirm oversized input is rejected.

## Fallback

NetVips behind the same port.
