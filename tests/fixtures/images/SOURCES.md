# Image fixtures

Photos for the image processing contract (`tests/KungFood.Testing/ImageProcessorContract.cs`) and the measurement (`tests/KungFood.Imaging.Measurement`). About 15.7 MB in all.

**None of these is a genuine iPhone capture.** The four originals are JPEGs from Android phones. Every HEIC here was written by Apple's encoder on macOS (`sips`) from one of those JPEGs, so it is a real HEIC that a real HEIF library must decode, but it is not what an iPhone camera writes. Not covered until the owner supplies a real iPhone photo: HDR gain maps, Live Photo stills, 10-bit HEVC, a Display P3 profile inside a HEIC, the way the camera itself writes its rotation and EXIF, and tile layouts other than the 512 pixel tiles `sips` chooses.

## Originals

Four photographs from Wikimedia Commons, all CC0 1.0 (public domain dedication, https://creativecommons.org/publicdomain/zero/1.0/). The author is as Commons records it in `extmetadata` (`Artist`). They are not committed; `derive.sh` rebuilds everything from them.

| Commons file | Author | Original size |
|---|---|---|
| [Smoked salmon pasta - Figaros, Brighton 2024-04-19.jpg](https://commons.wikimedia.org/wiki/File:Smoked_salmon_pasta_-_Figaros,_Brighton_2024-04-19.jpg) | Andy Li | 4032 x 3024 |
| [Vegetarian creamy pasta - Jollof Café 2023-06-28.jpg](https://commons.wikimedia.org/wiki/File:Vegetarian_creamy_pasta_-_Jollof_Caf%C3%A9_2023-06-28.jpg) | Andy Li | 4032 x 3024 |
| [Barlovento, La Palma, garden salad.jpg](https://commons.wikimedia.org/wiki/File:Barlovento,_La_Palma,_garden_salad.jpg) | Gerda Arendt | 4000 x 3000 |
| [Noodle soups in Asia Bowl 2025-07-26.jpg](https://commons.wikimedia.org/wiki/File:Noodle_soups_in_Asia_Bowl_2025-07-26.jpg) | Andy Li | 6144 x 8160 (50 MP) |

Below they are called pasta, creamy-pasta, salad and noodle-soup. All four are sRGB with no EXIF rotation.

## Metadata

`jpegmeta.py` rewrites a JPEG's segments without recompressing it. It keeps the JFIF header and the ICC profile and drops everything else: EXIF (camera, model, date, any location), XMP, thumbnails, vendor segments, and anything after the end-of-image marker (the noodle-soup original carries an Ultra HDR gain map there). Where a file needs an orientation, it writes a new EXIF block that holds only that tag. No file here contains the bytes `GPS` (checked with `grep -c -a GPS`). The HEIC files are made from those stripped JPEGs. `heic-12mp.heic` has a small EXIF item that holds resolution tags only; the others have none, except that `heic-portrait-rotated.heic` has one holding orientation 6.

## Files

| File | Size | What it is |
|---|---|---|
| `photo-12mp.jpg` | 3.2 MB | pasta as shot, 4032 x 3024 (12.2 MP), no orientation, metadata stripped |
| `rotated-6-12mp.jpg` | 3.5 MB | salad, 4000 x 3000 (12 MP) stored landscape, EXIF orientation 6 (rotate 90 degrees clockwise to display), so it displays 3000 x 4000 |
| `orientation-1.jpg` to `orientation-8.jpg` | 173 KB each | the same creamy-pasta image at 960 x 720, byte-identical pixels, one file per EXIF orientation value 1 to 8 (the files differ only in the orientation tag) |
| `portrait-24mp.jpg` | 4.1 MB | noodle-soup at 4337 x 5760 (25 MP), portrait pixels, no orientation |
| `portrait-1536.jpg` | 739 KB | noodle-soup at 1536 x 2040, the upright reference for the portrait HEIC files |
| `heic-landscape.heic` | 351 KB | pasta at 2016 x 1512, Apple HEIC, one 512 pixel tile grid, `irot` angle 0, no ICC (nclx colour box) |
| `heic-portrait.heic` | 473 KB | noodle-soup at 1536 x 2040, stored portrait, `irot` angle 0, with a 608 byte ICC profile |
| `heic-portrait-rotated.heic` | 476 KB | the same portrait picture stored as 2040 x 1536 landscape pixels with `irot` angle 3 (270 degrees counter-clockwise, which is 90 clockwise to display), so it displays 1536 x 2040. The file also carries EXIF orientation 6, as the JPEG it came from did: the library must apply the rotation once, not twice |
| `heic-12mp.heic` | 1.7 MB | pasta at 4032 x 3024, Apple HEIC, `irot` angle 0 |
| `wide-gamut-p3.jpg` | 247 KB | salad at 1200 x 900 converted to Display P3 with the system profile and tagged with it (ICC profile `Display P3`) |
| `wide-gamut-srgb.jpg` | 250 KB | the same image in sRGB, the picture `wide-gamut-p3.jpg` was converted from; what a correct sRGB variant of the P3 file looks like |

`jpegmeta.py` and `derive.sh` are the tools that made them.

## How they were made

On macOS 27 with `/usr/bin/sips`, Python 3 and the four originals in one folder:

```
tests/fixtures/images/derive.sh <folder with pasta.jpg creamy-pasta.jpg salad.jpg noodle-soup.jpg>
```

The steps in `derive.sh`, for each derived file (`strip` is `python3 -I jpegmeta.py in out [orientation]`):

| File | Commands |
|---|---|
| `photo-12mp.jpg` | `strip pasta.jpg photo-12mp.jpg` |
| `rotated-6-12mp.jpg` | `strip salad.jpg rotated-6-12mp.jpg 6` |
| `orientation-N.jpg` | `sips -Z 960 creamy-pasta.jpg --out base.jpg`, then `strip base.jpg orientation-N.jpg N` for N in 1 to 8 |
| `portrait-24mp.jpg` | `sips -Z 5760 noodle-soup.jpg --out p.jpg`, `strip p.jpg portrait-24mp.jpg` |
| `heic-landscape.heic` | `sips -Z 2016 pasta.jpg --out l.jpg`, `strip l.jpg l2.jpg`, `sips -s format heic l2.jpg --out heic-landscape.heic` |
| `portrait-1536.jpg`, `heic-portrait.heic` | `sips -Z 2040 noodle-soup.jpg --out q.jpg`, `strip q.jpg portrait-1536.jpg`, `sips -s format heic portrait-1536.jpg --out heic-portrait.heic` |
| `heic-portrait-rotated.heic` | `sips -r 270 portrait-1536.jpg --out s.jpg` (pixels turned counter-clockwise), `strip s.jpg s6.jpg 6` (orientation 6 says turn them back), `sips -s format heic s6.jpg --out heic-portrait-rotated.heic`. `sips` honours the JPEG's orientation by writing the HEIC `irot` box |
| `heic-12mp.heic` | `sips -s format heic pasta-stripped.jpg --out heic-12mp.heic` |
| `wide-gamut-srgb.jpg`, `wide-gamut-p3.jpg` | `sips -Z 1200 salad.jpg --out s.jpg`, `strip s.jpg wide-gamut-srgb.jpg`, `sips --matchTo "/System/Library/ColorSync/Profiles/Display P3.icc" wide-gamut-srgb.jpg --out p3.jpg`, `strip p3.jpg wide-gamut-p3.jpg` |

The `irot` and tile boxes were read with a small box walker over the HEIC (`ispe`, `irot`, `colr`), not taken on trust from `sips -g`, which does not report them.

## Not committed

Hostile inputs are built at run time by `tests/KungFood.Testing/HostileImages.cs`: a PNG header that declares 100,000 x 100,000 pixels with no data, a valid 16,000 x 16,000 gray PNG of zeros (about 250 KB that would decode to 256 MB), a 2 x 2 bitmap, and truncated copies of the photos above.

The measurement also took the full 50 MP noodle-soup original and a 50 MP HEIC made from it with `sips -s format heic` (6144 x 8160, 1024 pixel tiles) as extra inputs, to see what a 48 MP phone photo costs. They are too large to commit and are not needed to run the tests.
