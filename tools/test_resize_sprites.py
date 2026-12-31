"""Builds checkerboard fixtures and checks that resize keeps one pixel per cell."""

import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from resize_sprites import resize_sprite

RED = (220, 40, 48, 255)
CYAN = (40, 180, 220, 255)
BACKGROUND = (31, 28, 37, 255)
OUT = Path(__file__).resolve().parent / "testdata"


"""Paints a checker of known cells onto a canvas."""
def paint_checker(canvas_w: int, canvas_h: int, cell: int, offset_x: int, offset_y: int, cells_x: int, cells_y: int, origin_x: int, origin_y: int) -> np.ndarray:
    # --- Fill the frame with the backdrop, then stamp each cell in its grid slot.

    image = np.zeros((canvas_h, canvas_w, 4), dtype=np.uint8)
    image[:, :] = BACKGROUND
    for cell_y in range(cells_y):
        for cell_x in range(cells_x):
            color = RED if (cell_x + cell_y) % 2 == 0 else CYAN
            x0 = offset_x + (origin_x + cell_x) * cell
            y0 = offset_y + (origin_y + cell_y) * cell
            image[y0:y0 + cell, x0:x0 + cell] = color
    return image


"""Writes one checkerboard fixture."""
def write_checker(name: str, image: np.ndarray) -> Path:
    # --- Save the array as a PNG in the testdata folder.

    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / name
    Image.fromarray(image, "RGBA").save(path)
    return path


"""Checks that a centered checker survived as single exact-color pixels."""
def expect_checker(path: Path, cells_x: int, cells_y: int) -> None:
    # --- Resize, then compare every sprite pixel with the painted checker.

    fitted, measured, logical = resize_sprite(path, 28, None, False)
    canvas = np.array(fitted)
    assert fitted.size == (28, 28), (path.name, fitted.size)
    assert measured[0] == measured[1]
    opaque = canvas[:, :, 3] > 0
    rows = np.where(opaque.any(axis=1))[0]
    columns = np.where(opaque.any(axis=0))[0]
    assert len(rows) == cells_y, (path.name, len(rows), cells_y)
    assert len(columns) == cells_x, (path.name, len(columns), cells_x)
    assert rows[-1] - rows[0] + 1 == cells_y
    assert columns[-1] - columns[0] + 1 == cells_x
    sprite = canvas[rows[0]:rows[-1] + 1, columns[0]:columns[-1] + 1]
    for cell_y in range(cells_y):
        for cell_x in range(cells_x):
            expected = RED if (cell_x + cell_y) % 2 == 0 else CYAN
            got = tuple(int(v) for v in sprite[cell_y, cell_x])
            assert got == expected, (path.name, cell_x, cell_y, got, expected)
    print(f"ok {path.name}: pixel {measured[0]}, grid {logical[0]}x{logical[1]}, sprite {cells_x}x{cells_y}")


"""Builds the fixtures and checks each one."""
def main() -> None:
    # --- Exact 2x2 grid, offset 40px grid, and a small sprite inside a backdrop.

    exact = paint_checker(56, 56, 2, 0, 0, 28, 28, 0, 0)
    offset = paint_checker(854, 888, 40, 18, 15, 20, 21, 0, 0)
    island = paint_checker(854, 888, 40, 18, 15, 8, 6, 4, 5)
    expect_checker(write_checker("checker_2.png", exact), 28, 28)
    expect_checker(write_checker("checker_40_offset.png", offset), 20, 21)
    expect_checker(write_checker("checker_40_island.png", island), 8, 6)


if __name__ == "__main__":
    main()
