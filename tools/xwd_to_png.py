#!/usr/bin/env python3
"""Pure-stdlib XWD (32-bit ZPixmap) to PNG converter for Xvfb verification."""
import struct
import subprocess
import sys
import zlib
from pathlib import Path


def build_png(width: int, height: int, rgb_rows: list[bytes]) -> bytes:
    def make_chunk(chunk_type: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)

    ihdr = struct.pack(">II", width, height) + b"\x08\x02\x00\x00\x00"
    raw = b"".join(b"\x00" + row for row in rgb_rows)
    return (
        b"\x89PNG\r\n\x1a\n"
        + make_chunk(b"IHDR", ihdr)
        + make_chunk(b"IDAT", zlib.compress(raw))
        + make_chunk(b"IEND", b"")
    )


def convert_xwd_bytes_to_png(xwd_data: bytes) -> bytes:
    if len(xwd_data) < 100:
        raise ValueError("xwd data too small")
    h = struct.unpack_from(">25I", xwd_data)
    if (
        h[2] != 2
        or h[7] != 0
        or h[11] != 32
        or h[14] != 0xFF0000
        or h[15] != 0x00FF00
        or h[16] != 0x0000FF
    ):
        raise ValueError(f"unexpected xwd format header: {h[:20]}")

    width, height, stride, num_colors = h[4], h[5], h[12], h[19]
    pixel_offset = h[0] + 12 * num_colors
    rgb_rows = []
    for y in range(height):
        start = pixel_offset + y * stride
        raw_row = xwd_data[start : start + stride]
        rgb = bytearray(width * 3)
        for x in range(width):
            i = x * 4
            j = x * 3
            rgb[j] = raw_row[i + 2]
            rgb[j + 1] = raw_row[i + 1]
            rgb[j + 2] = raw_row[i]
        rgb_rows.append(bytes(rgb))
    return build_png(width, height, rgb_rows)


def main() -> int:
    if len(sys.argv) == 2:
        out_path = Path(sys.argv[1])
        xwd_bytes = subprocess.check_output(["xwd", "-root", "-silent"])
    elif len(sys.argv) == 3:
        in_path = Path(sys.argv[1])
        out_path = Path(sys.argv[2])
        xwd_bytes = in_path.read_bytes()
    else:
        print("Usage: xwd_to_png.py [input.xwd] <output.png>", file=sys.stderr)
        return 2

    png_bytes = convert_xwd_bytes_to_png(xwd_bytes)
    tmp = out_path.with_suffix(out_path.suffix + ".tmp")
    tmp.write_bytes(png_bytes)
    tmp.replace(out_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
