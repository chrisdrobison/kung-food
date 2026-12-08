# 0002: Meziantou.Framework.Imaging for image processing

Date: 2026-12-06. Status: accepted. The Phase 0 check passed on 2026-12-07 (see Check results), with the fixture caveat stated there. NetVips was not adopted.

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

## Phase 0 check (as planned)

A fixture set of real images (iPhone HEIC including portrait and Live Photo stills, large JPEGs with EXIF rotation, wide-gamut photos, animated WebP, a deliberately oversized file) run through decode, orient, resize and AVIF and WebP encode. Record time and memory per image, and confirm oversized input is rejected.

## Fallback

NetVips behind the same port.

## Check results

Run on 2026-12-07 with Meziantou.Framework.Imaging 1.2.24 (the newest stable, targets net10.0 and net11.0, MIT) behind `IImageProcessor` in `KungFood.DataSources.Imaging`. Machine: Apple M1 Max, 10 cores, 32 GB, macOS 27, .NET 11, Release build, one worker.

### What the fixtures are, and are not

The photos are four CC0 Android JPEGs from Wikimedia Commons and files derived from them ([SOURCES.md](../../tests/fixtures/images/SOURCES.md)). **They are not genuine iPhone captures.** The HEIC files were written by Apple's encoder (`sips`) from Android JPEGs: real HEIC with a 512 pixel tile grid, `irot` rotation and a colour box, but not what an iPhone camera writes. Not covered until the owner supplies a real iPhone photo: HDR gain maps, Live Photo stills, 10-bit HEVC, a Display P3 profile inside a HEIC, the camera's own rotation and EXIF, other tile layouts. Animated WebP and hostile structure inside the HEVC and AV1 decoders (beyond truncation) were not tested either.

### Criteria and outcome

Passes. Pass lines I set, since the issue gives no thresholds (change them if you disagree):

| Criterion | Result |
|---|---|
| HEIC decodes: landscape, portrait, 12 MP, 50 MP | Pass. 12 MP in about 240 ms, 50 MP in about 620 ms. Pixel content matches the source JPEG in both formats |
| Orientation: all eight EXIF values, and a HEIC stored landscape with `irot` that displays portrait | Pass, asserted on pixels (a missed or wrong turn fails 12 of the tests; checked by disabling auto-orient). The rotated HEIC also carries EXIF orientation 6 and was turned once, not twice |
| Variants upright and the right size | Pass. Longest side equals the requested edge, proportions kept, never enlarged |
| AVIF encode time (my line: the four AVIF variants of a 12 MP photo in under 10 s on one core) | Pass at effort 3: about 3.2 s in total (0.4 + 0.5 + 0.7 + 1.6 s). Effort 5, the library default, was about three times slower than effort 3 at 1920 px for 4% fewer bytes; effort 3 is the adapter default |
| Resource limits, rejection without exhausting memory | Pass. Input bytes are capped while reading (a source with no end is cut off), then the header's width, height and pixel count are checked, then pixels are decoded; the library's limits are set to the same values. A PNG declaring 100,000 x 100,000 pixels and a valid 16,000 x 16,000 PNG that inflates to 256 MB are refused as too large; the test asserts under 2 s and under 32 MB allocated. The 12 MP time and memory are in the table |
| Colour: wide gamut | A Display P3 JPEG is converted to sRGB and its profile and metadata are dropped. Asserted against the sRGB image it was made from. The library never converts colour implicitly; the adapter asks for it after resizing, which is cheaper |
| Not an image, truncated, unsupported | Refused as a result (`NotAnImage`, `Damaged`, `Unsupported`), nothing written |

Failed criteria: none, so the fallback does not apply and no NetVips adapter was added. The same contract (`ImageProcessorContract`) is what a NetVips adapter would have to pass.

On Linux x64: the Imaging tier runs the contract on the same fixtures in the `Imaging tests` CI job on ubuntu-latest and passes (the test run took 17.9 s in run 47938188736). The time and memory table below was measured on the laptop only and was not repeated on Linux.

Still open: a genuine iPhone photo in the fixture set, which the owner must supply, and the other gaps listed in the first section above.

### Design effects

1. A JPEG is decoded at 1/2, 1/4 or 1/8 size when the variant is much smaller, which is why JPEG decode is cheap at small edges and memory is low. HEIC, WebP and PNG decode whole.
2. Memory is the first, cold run of a process, so it includes buffer pools. A 50 MP HEIC peaked at 209 to 245 MB above the starting point; 12 MP photos at 15 to 115 MB. At the 100 MP limit expect roughly 500 MB for a whole-decoded format, an estimate and not a measurement; `MaxLiveBytes` caps it at 1.5 GiB.
3. Each variant call decodes again. HEIC decode (240 ms for 12 MP) is small against AVIF encode at 1280 px and up, so a call per variant is acceptable; a batch method can be added if Phase 1 shows otherwise.
4. Quality 70 was used for every row. AVIF and WebP quality scales differ; choose per format when the first variants ship.

### Measurements

Command: `dotnet run --no-build -c Release --project tests/KungFood.Imaging.Measurement -- --runs 3 --extra <50 MP JPEG> --extra <50 MP HEIC>` (see its README). `noodle-soup.jpg` is the 50 MP original (6144 x 8160) and `big50.heic` a 50 MP HEIC made from it with `sips`; neither is committed. `wide-gamut-p3.jpg` is 1200 px wide, so its 1280 and 1920 rows are not enlarged. Decode times at small edges vary by tens of milliseconds between runs because the machine was shared with the JIT and the OS; treat differences under about 100 ms as noise.

| Input | Variant | Edge | Decode ms | Orient, resize, sRGB ms | Encode ms | Total ms | Bytes | Peak memory above start MB | Allocated MB |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| photo-12mp.jpg | AVIF | 320 | 28 | 5 | 363 | 423 | 11,351 | 26 | 11 |
| photo-12mp.jpg | AVIF | 640 | 197 | 14 | 276 | 492 | 29,095 | 32 | 11 |
| photo-12mp.jpg | AVIF | 1280 | 35 | 28 | 600 | 664 | 74,518 | 51 | 12 |
| photo-12mp.jpg | AVIF | 1920 | 35 | 34 | 1557 | 1610 | 131,042 | 73 | 13 |
| photo-12mp.jpg | WebP | 320 | 139 | 4 | 21 | 165 | 6,702 | 23 | 10 |
| photo-12mp.jpg | WebP | 640 | 145 | 12 | 67 | 222 | 16,800 | 25 | 10 |
| photo-12mp.jpg | WebP | 1280 | 237 | 28 | 90 | 358 | 42,836 | 42 | 11 |
| photo-12mp.jpg | WebP | 1920 | 237 | 34 | 198 | 464 | 74,212 | 66 | 30 |
| rotated-6-12mp.jpg | AVIF | 320 | 31 | 10 | 167 | 206 | 14,773 | 28 | 10 |
| rotated-6-12mp.jpg | AVIF | 640 | 33 | 14 | 270 | 323 | 38,884 | 36 | 11 |
| rotated-6-12mp.jpg | AVIF | 1280 | 35 | 35 | 672 | 744 | 96,325 | 57 | 12 |
| rotated-6-12mp.jpg | AVIF | 1920 | 39 | 49 | 1389 | 1481 | 162,194 | 74 | 13 |
| rotated-6-12mp.jpg | WebP | 320 | 55 | 9 | 24 | 87 | 7,962 | 24 | 10 |
| rotated-6-12mp.jpg | WebP | 640 | 55 | 13 | 70 | 150 | 21,690 | 27 | 10 |
| rotated-6-12mp.jpg | WebP | 1280 | 36 | 34 | 208 | 281 | 57,560 | 47 | 11 |
| rotated-6-12mp.jpg | WebP | 1920 | 36 | 42 | 349 | 427 | 98,800 | 68 | 30 |
| portrait-24mp.jpg | AVIF | 320 | 41 | 15 | 171 | 228 | 14,673 | 31 | 10 |
| portrait-24mp.jpg | AVIF | 640 | 42 | 26 | 295 | 358 | 37,974 | 38 | 11 |
| portrait-24mp.jpg | AVIF | 1280 | 45 | 54 | 724 | 824 | 107,554 | 52 | 12 |
| portrait-24mp.jpg | AVIF | 1920 | 55 | 94 | 1548 | 1696 | 209,441 | 85 | 13 |
| portrait-24mp.jpg | WebP | 320 | 85 | 15 | 26 | 133 | 8,072 | 27 | 10 |
| portrait-24mp.jpg | WebP | 640 | 52 | 21 | 73 | 150 | 21,686 | 30 | 10 |
| portrait-24mp.jpg | WebP | 1280 | 47 | 49 | 225 | 322 | 60,272 | 39 | 11 |
| portrait-24mp.jpg | WebP | 1920 | 54 | 90 | 235 | 380 | 114,780 | 82 | 30 |
| heic-12mp.heic | AVIF | 320 | 241 | 48 | 343 | 637 | 11,785 | 76 | 7 |
| heic-12mp.heic | AVIF | 640 | 244 | 50 | 248 | 554 | 29,931 | 83 | 7 |
| heic-12mp.heic | AVIF | 1280 | 243 | 42 | 646 | 931 | 75,701 | 95 | 7 |
| heic-12mp.heic | AVIF | 1920 | 245 | 51 | 1325 | 1622 | 134,442 | 115 | 29 |
| heic-12mp.heic | WebP | 320 | 240 | 48 | 27 | 310 | 6,962 | 74 | 6 |
| heic-12mp.heic | WebP | 640 | 236 | 49 | 68 | 361 | 17,186 | 77 | 6 |
| heic-12mp.heic | WebP | 1280 | 234 | 58 | 185 | 480 | 43,230 | 81 | 7 |
| heic-12mp.heic | WebP | 1920 | 233 | 65 | 196 | 505 | 75,496 | 109 | 30 |
| heic-portrait-rotated.heic | AVIF | 320 | 249 | 29 | 75 | 372 | 14,796 | 52 | 2 |
| heic-portrait-rotated.heic | AVIF | 640 | 276 | 38 | 273 | 582 | 39,730 | 56 | 3 |
| heic-portrait-rotated.heic | AVIF | 1280 | 73 | 59 | 690 | 820 | 107,556 | 66 | 3 |
| heic-portrait-rotated.heic | AVIF | 1920 | 72 | 90 | 1439 | 1604 | 196,120 | 83 | 5 |
| heic-portrait-rotated.heic | WebP | 320 | 120 | 31 | 25 | 183 | 8,166 | 45 | 2 |
| heic-portrait-rotated.heic | WebP | 640 | 139 | 41 | 78 | 257 | 22,416 | 46 | 2 |
| heic-portrait-rotated.heic | WebP | 1280 | 266 | 56 | 148 | 469 | 59,836 | 55 | 2 |
| heic-portrait-rotated.heic | WebP | 1920 | 259 | 84 | 217 | 565 | 107,516 | 81 | 22 |
| wide-gamut-p3.jpg | AVIF | 320 | 17 | 11 | 127 | 155 | 14,979 | 22 | 1 |
| wide-gamut-p3.jpg | AVIF | 640 | 40 | 22 | 268 | 324 | 39,311 | 29 | 1 |
| wide-gamut-p3.jpg | AVIF | 1280 | 30 | 23 | 572 | 630 | 92,903 | 40 | 2 |
| wide-gamut-p3.jpg | AVIF | 1920 | 28 | 22 | 579 | 638 | 92,903 | 40 | 2 |
| wide-gamut-p3.jpg | WebP | 320 | 17 | 11 | 23 | 51 | 7,934 | 15 | 1 |
| wide-gamut-p3.jpg | WebP | 640 | 25 | 20 | 70 | 116 | 21,318 | 22 | 1 |
| wide-gamut-p3.jpg | WebP | 1280 | 26 | 20 | 177 | 223 | 51,622 | 29 | 1 |
| wide-gamut-p3.jpg | WebP | 1920 | 28 | 21 | 90 | 140 | 51,622 | 29 | 1 |
| noodle-soup.jpg | AVIF | 320 | 79 | 20 | 112 | 213 | 14,891 | 44 | 21 |
| noodle-soup.jpg | AVIF | 640 | 78 | 24 | 286 | 391 | 39,078 | 48 | 21 |
| noodle-soup.jpg | AVIF | 1280 | 85 | 53 | 708 | 855 | 111,116 | 60 | 22 |
| noodle-soup.jpg | AVIF | 1920 | 84 | 82 | 1471 | 1647 | 201,261 | 79 | 24 |
| noodle-soup.jpg | WebP | 320 | 78 | 20 | 24 | 125 | 8,146 | 40 | 20 |
| noodle-soup.jpg | WebP | 640 | 78 | 25 | 72 | 176 | 22,226 | 40 | 21 |
| noodle-soup.jpg | WebP | 1280 | 85 | 51 | 214 | 359 | 61,858 | 47 | 21 |
| noodle-soup.jpg | WebP | 1920 | 86 | 79 | 212 | 377 | 111,706 | 74 | 40 |
| big50.heic | AVIF | 320 | 623 | 134 | 81 | 838 | 14,963 | 209 | 122 |
| big50.heic | AVIF | 640 | 624 | 110 | 268 | 1017 | 40,884 | 212 | 126 |
| big50.heic | AVIF | 1280 | 621 | 187 | 710 | 1519 | 115,659 | 223 | 137 |
| big50.heic | AVIF | 1920 | 620 | 212 | 1487 | 2330 | 216,539 | 244 | 162 |
| big50.heic | WebP | 320 | 621 | 134 | 27 | 782 | 8,234 | 206 | 121 |
| big50.heic | WebP | 640 | 624 | 151 | 45 | 822 | 22,994 | 211 | 126 |
| big50.heic | WebP | 1280 | 626 | 135 | 92 | 854 | 63,526 | 220 | 139 |
| big50.heic | WebP | 1920 | 625 | 151 | 169 | 945 | 117,960 | 245 | 161 |
