# 0149: The image port takes bytes and decodes once per call

Date: 2026-12-20. Status: accepted.

## Context

`IImageProcessor` took a `Stream` per call and wrote one variant per call. Every caller already held the picture as a `byte[]`, so each call copied it into a growing `MemoryStream` before reading it. A recipe photo made its eight variants (four edges, AVIF and WebP) and its preview in nine calls: nine copies, nine decodes. A HEIC cannot be decoded at a reduced size, so it was decoded whole nine times. Blob reads copied the same way: the response went into a growing `MemoryStream`, then `ToArray()` copied it again.

Measured on this machine (`photo-12mp.jpg`, facts, preview and the eight variants): 199 MB allocated and 3.5 s; `heic-12mp.heic`: 152 MB and 4.9 s.

## Decision

1. **The port takes the caller's bytes.** `ReadFacts(ReadOnlySpan<byte>)` and `ReadPreview(ReadOnlySpan<byte>, ...)` are synchronous, since decoding from memory is CPU work with nothing to wait for. `WriteVariantsAsync(ReadOnlyMemory<byte>, requests)` stays asynchronous for encoding, which can be cancelled. The adapter decodes with the library's span overloads and never copies the input. Input over `MaxInputBytes` is refused by its length, so a stream with no end is no longer a case.
2. **One decode per call.** `WriteVariantsAsync` decodes at the largest edge asked for, makes the picture upright and sRGB once, then shrinks it in place from the largest edge to the smallest, encoding each variant on the way down. Variants come back as `ImageVariant` (facts and bytes) in the order asked. Callers that want one variant ask for one.
3. **Blob reads allocate their result only.** S3 reads into an array of the response's `Content-Length`. Google Cloud Storage does not give the length before the download, so it writes into `PooledDownload`, which grows in buffers rented from the shared pool and returns one array of the exact length.
4. **Serving an image stays a `byte[]`.** After item 3 it is one array of the image's exact size, at most a few hundred KB, with a year-long immutable cache header. Streaming it would carry a disposable stream through the query, the bus and four controllers for little gain.

## Consequences

1. The same photo now allocates 65 MB in 2.4 s (JPEG) and 103 MB in 2.8 s (HEIC).
2. A smaller variant is resampled from the larger one instead of from the decode. The contract's colour and orientation tolerances hold.
3. Earlier ADRs (0033, 0034, 0067) name `ReadFactsAsync` and `ReadPreviewAsync`; those are now `ReadFacts` and `ReadPreview`.
