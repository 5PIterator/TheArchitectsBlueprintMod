"""Resize pixel-art item images onto a 28x28 Terraria sprite.

The script finds the sprite-pixel grid, crops to a whole number of those
pixels, and keeps one color per pixel. The result is centered on the
28x28 canvas. It is not stretched.

Usage:
    python tools/resize_sprites.py image.png another.jpg --out Content/Temp
    python tools/resize_sprites.py cropped.png --pixel 2
"""

import argparse
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image


"""Collapses a pixel-art sprite onto a square item canvas."""
def resize_sprite(path: Path, size: int, pixel: tuple[int, int] | None, keep_background: bool) -> tuple[Image.Image, tuple[int, int], tuple[int, int]]:
    # --- Find one square sprite pixel, crop to that grid, then center the sprite.

    pixels = np.array(Image.open(path).convert("RGBA"))
    scale, offset_x, offset_y = find_grid(pixels, pixel)
    sampled = sample_grid(pixels, scale, offset_x, offset_y)
    if not keep_background:
        sampled = clear_backdrop(sampled)
    fitted = center_sprite(sampled, size)
    return fitted, (scale, scale), (sampled.shape[1], sampled.shape[0])


"""Finds the square sprite-pixel size and where that grid starts."""
def find_grid(pixels: np.ndarray, pixel: tuple[int, int] | None) -> tuple[int, int, int]:
    # --- Search scales near the repeating edge gap and keep the phase with the flattest blocks.

    if pixel is not None:
        scales = [pixel[0]]
    else:
        hint = edge_gap(pixels)
        scales = list(range(max(2, hint - 4), hint + 5))

    anchor = content_anchor(pixels)
    best = None
    for scale in scales:
        step = max(1, scale // 8)
        local = None
        for offset_y in range(0, scale, step):
            for offset_x in range(0, scale, step):
                error = alignment_error(pixels, scale, offset_x, offset_y, anchor)
                if local is None or error < local[0]:
                    local = (error, scale, offset_x, offset_y)

        _, _, offset_x, offset_y = local
        for next_y in range(max(0, offset_y - step), min(scale, offset_y + step + 1)):
            for next_x in range(max(0, offset_x - step), min(scale, offset_x + step + 1)):
                error = alignment_error(pixels, scale, next_x, next_y, anchor)
                if error < local[0]:
                    local = (error, scale, next_x, next_y)
        if best is None or local[0] < best[0]:
            best = local

    return best[1], best[2], best[3]


"""Returns the most common distance between color changes."""
def edge_gap(pixels: np.ndarray) -> int:
    # --- Measure horizontal color steps and take the most frequent gap.

    rgb = pixels[:, :, :3].astype(np.int16)
    changed = np.abs(np.diff(rgb, axis=1)).max(axis=2) > 28
    columns = np.where(changed.mean(axis=0) > 0.04)[0]
    if len(columns) < 3:
        return 2
    gaps = np.diff(columns)
    gaps = gaps[(gaps >= 2) & (gaps <= 80)]
    if len(gaps) == 0:
        return 2
    return int(np.argmax(np.bincount(gaps)))


"""Returns a point on the sprite where colors actually change."""
def content_anchor(pixels: np.ndarray) -> tuple[int, int]:
    # --- Pick the column and row with the strongest color steps.

    rgb = pixels[:, :, :3].astype(np.int16)
    horizontal = np.abs(np.diff(rgb, axis=1)).max(axis=2).sum(axis=0)
    vertical = np.abs(np.diff(rgb, axis=0)).max(axis=2).sum(axis=1)
    return int(np.argmax(horizontal)), int(np.argmax(vertical))


"""Returns how mixed the colors are inside each grid block."""
def alignment_error(pixels: np.ndarray, scale: int, offset_x: int, offset_y: int, anchor: tuple[int, int]) -> float:
    # --- A matching grid makes each block one flat color, so its variance is low.

    height, width = pixels.shape[:2]
    anchor_x, anchor_y = anchor
    origin_x = offset_x + max(0, (anchor_x - offset_x) // scale - 6) * scale
    origin_y = offset_y + max(0, (anchor_y - offset_y) // scale - 6) * scale
    x1 = min(width, origin_x + 12 * scale)
    y1 = min(height, origin_y + 12 * scale)
    x1 = offset_x + ((x1 - offset_x) // scale) * scale
    y1 = offset_y + ((y1 - offset_y) // scale) * scale
    blocks_x = (x1 - origin_x) // scale
    blocks_y = (y1 - origin_y) // scale
    if blocks_x < 2 or blocks_y < 2:
        return 1e9

    crop = pixels[origin_y:y1, origin_x:x1, :3]
    sample = crop.reshape(blocks_y, scale, blocks_x, scale, 3).astype(np.float32)
    return float(sample.var(axis=(1, 3)).mean())


"""Crops to whole sprite pixels and keeps the median color of each one."""
def sample_grid(pixels: np.ndarray, scale: int, offset_x: int, offset_y: int) -> np.ndarray:
    # --- Drop the partial blocks at the edges, then read the center of every remaining block.

    height, width = pixels.shape[:2]
    x1 = offset_x + ((width - offset_x) // scale) * scale
    y1 = offset_y + ((height - offset_y) // scale) * scale
    crop = pixels[offset_y:y1, offset_x:x1]
    blocks_y = crop.shape[0] // scale
    blocks_x = crop.shape[1] // scale
    blocks = crop.reshape(blocks_y, scale, blocks_x, scale, 4)
    margin = 0 if scale < 6 else scale // 6
    inner = blocks[:, margin:scale - margin, :, margin:scale - margin, :]
    median = np.median(inner, axis=(1, 3))
    sampled = np.clip(median, 0, 255).astype(np.uint8)
    sampled[:, :, 3] = 255
    return sampled


"""Clears a flat low-chroma backdrop that touches the frame of the sprite grid."""
def clear_backdrop(sampled: np.ndarray) -> np.ndarray:
    # --- Flood from low-chroma corners so saturated sprite pixels stay opaque.

    colors = sampled[:, :, :3].astype(np.int16)
    corners = np.stack([colors[0, 0], colors[0, -1], colors[-1, 0], colors[-1, -1]])
    if int((corners.max(axis=1) - corners.min(axis=1)).max()) > 18:
        return sampled

    background = np.median(corners, axis=0)
    chroma = colors.max(axis=2) - colors.min(axis=2)
    near = (np.abs(colors - background).max(axis=2) <= 20) & (chroma <= 14)
    height, width = near.shape
    filled = np.zeros((height, width), dtype=bool)
    queue = deque()
    for x in range(width):
        for y in (0, height - 1):
            if near[y, x] and not filled[y, x]:
                filled[y, x] = True
                queue.append((y, x))
    for y in range(height):
        for x in (0, width - 1):
            if near[y, x] and not filled[y, x]:
                filled[y, x] = True
                queue.append((y, x))
    while queue:
        y, x = queue.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny = y + dy
            nx = x + dx
            if 0 <= ny < height and 0 <= nx < width and near[ny, nx] and not filled[ny, nx]:
                filled[ny, nx] = True
                queue.append((ny, nx))

    cleared = sampled.copy()
    cleared[filled, 3] = 0
    return cleared


"""Centers the sprite on the item canvas without stretching it."""
def center_sprite(sampled: np.ndarray, size: int) -> Image.Image:
    # --- Trim empty rows, then paste the sprite in the middle when it fits.

    opaque = sampled[:, :, 3] > 0
    rows = np.where(opaque.any(axis=1))[0]
    columns = np.where(opaque.any(axis=0))[0]
    if len(rows) == 0 or len(columns) == 0:
        return Image.fromarray(np.zeros((size, size, 4), dtype=np.uint8), "RGBA")

    tight = sampled[rows[0]:rows[-1] + 1, columns[0]:columns[-1] + 1]
    sprite_h, sprite_w = tight.shape[:2]
    if sprite_w > size or sprite_h > size:
        return Image.fromarray(tight, "RGBA")

    canvas = np.zeros((size, size, 4), dtype=np.uint8)
    origin_y = (size - sprite_h) // 2
    origin_x = (size - sprite_w) // 2
    canvas[origin_y:origin_y + sprite_h, origin_x:origin_x + sprite_w] = tight
    return Image.fromarray(canvas, "RGBA")


"""Reads sprite paths from files and from the top level of folders."""
def collect_inputs(paths: list[Path]) -> list[Path]:
    # --- Expand directories to image files and keep files that exist.

    images = []
    for path in paths:
        if path.is_dir():
            images.extend(sorted(item for item in path.iterdir() if item.suffix.lower() in {".png", ".jpg", ".jpeg"}))
        elif path.is_file():
            images.append(path)
        else:
            raise SystemExit(f"Not a file or folder: {path}")
    return images


"""Parses a pixel size of '2' or '40 38'."""
def parse_pixel(values: list[str] | None) -> tuple[int, int] | None:
    # --- One number is a square block. Two numbers keep the width as the square size.

    if not values:
        return None
    side = int(values[0])
    return side, side


"""Resizes each sprite and writes a PNG."""
def main() -> None:
    # --- Parse arguments, resize every input, and print the measured pixel size.

    parser = argparse.ArgumentParser(description="Resize pixel-art sprites to 28x28 without stretching.")
    parser.add_argument("paths", nargs="+", type=Path, help="Image files or a folder of sprites.")
    parser.add_argument("--out", type=Path, help="Folder for the PNGs. Defaults to beside each input.")
    parser.add_argument("--size", type=int, default=28, help="Output canvas width and height. Default: 28.")
    parser.add_argument("--pixel", nargs="+", help="Force the sprite pixel size in image pixels, such as 2 or 40.")
    parser.add_argument("--keep-background", action="store_true", help="Leave a flat backdrop in place.")
    args = parser.parse_args()

    pixel = parse_pixel(args.pixel)
    if args.out is not None:
        args.out.mkdir(parents=True, exist_ok=True)

    for path in collect_inputs(args.paths):
        fitted, measured, logical = resize_sprite(path, args.size, pixel, args.keep_background)
        if args.out is None:
            destination = path.with_name(f"{path.stem}_{args.size}.png")
        else:
            destination = args.out / f"{path.stem}.png"
        if destination.resolve() == path.resolve():
            destination = path.with_name(f"{path.stem}_{args.size}.png")
        fitted.save(destination)
        print(f"{path.name}: sprite pixel {measured[0]}x{measured[1]}, grid {logical[0]}x{logical[1]} -> {destination}")


if __name__ == "__main__":
    main()
