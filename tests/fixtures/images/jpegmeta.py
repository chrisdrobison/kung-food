"""Rewrites a JPEG's metadata segments without touching the compressed pixels.

Keeps the JFIF header and the ICC profile, drops every other APPn and COM segment
(camera, location, thumbnails, vendor data), and optionally writes a fresh EXIF block
holding only the orientation.

    python3 -I jpegmeta.py in.jpg out.jpg [orientation 1-8]
"""

import struct
import sys


def segments(data):
    assert data[:2] == b"\xff\xd8", "not a JPEG"
    i = 2
    while True:
        assert data[i] == 0xFF
        marker = data[i + 1]
        if marker == 0xDA:
            return data[i:]
        length = struct.unpack(">H", data[i + 2 : i + 4])[0]
        yield marker, data[i : i + 2 + length]
        i += 2 + length


def exif_orientation(orientation):
    tiff = b"MM\x00\x2a" + struct.pack(">I", 8)
    tiff += struct.pack(">H", 1) + struct.pack(">HHI", 0x0112, 3, 1)
    tiff += struct.pack(">HH", orientation, 0) + struct.pack(">I", 0)
    body = b"Exif\x00\x00" + tiff
    return b"\xff\xe1" + struct.pack(">H", len(body) + 2) + body


def rewrite(data, orientation):
    kept = []
    scan = None
    gen = segments(data)
    try:
        while True:
            marker, raw = next(gen)
            is_app = 0xE0 <= marker <= 0xEF
            if marker == 0xFE:
                continue
            if is_app:
                keep = (marker == 0xE0 and raw[4:9] == b"JFIF\x00") or (
                    marker == 0xE2 and raw[4:16] == b"ICC_PROFILE\x00"
                )
                if not keep:
                    continue
            kept.append((marker, raw))
    except StopIteration as done:
        scan = done.value
    out = b"\xff\xd8"
    jfif = [raw for m, raw in kept if m == 0xE0]
    rest = [raw for m, raw in kept if m != 0xE0]
    out += b"".join(jfif)
    if orientation:
        out += exif_orientation(orientation)
    # Entropy-coded data stuffs every 0xFF, so the first FFD9 ends the image; anything after it
    # (an Ultra HDR gain map, a second picture) is dropped.
    end = scan.index(b"\xff\xd9") + 2
    return out + b"".join(rest) + scan[:end]


if __name__ == "__main__":
    source, target = sys.argv[1], sys.argv[2]
    orientation = int(sys.argv[3]) if len(sys.argv) > 3 else 0
    with open(source, "rb") as f:
        result = rewrite(f.read(), orientation)
    with open(target, "wb") as f:
        f.write(result)
