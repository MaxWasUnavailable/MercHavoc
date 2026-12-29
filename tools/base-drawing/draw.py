# /// script
# requires-python = ">=3.11"
# dependencies = ["numpy==2.4.6", "pillow==13.0.0"]
# ///
"""Draws the outfit's base and writes its pictures to MercHavoc.Plugin/Content/base.

    uv run tools/base-drawing/draw.py                    # the pictures, their masks, layers.json and the small one on the map
    uv run tools/base-drawing/draw.py --preview <folder> # sheet.png with every state instead, and <layer>-<state>.png with each in the whole picture
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import small
import walker

CONTENT = Path(__file__).resolve().parents[2] / "MercHavoc.Plugin" / "Content" / "base"

# The preview's colours: the menu's ground, the hull's grey, the selected section's amber and its fill.
GROUND, LINE, HULL, AMBER, AMBER_FILL = (13, 14, 22), (255, 255, 255), (146, 148, 157), (245, 163, 33), (37, 29, 23)
LABEL = (150, 152, 160)
APPROVED = {"engineering": "two", "sensors": "three", "comms": "two", "artillery": "howitzer", "catapults": "two"}


def picture_name(layer, state):
    return f"{layer}-{state}" if state else layer


def framed(pixels):
    return pixels[:, walker.LEFT:walker.LEFT + walker.WIDTH]


def save(pixels, path):
    """White where a pixel is set, transparent elsewhere."""
    rgba = np.full((*pixels.shape, 4), 255, np.uint8)
    rgba[..., 3] = np.where(pixels, 255, 0)
    Image.fromarray(rgba, "RGBA").save(path, optimize=True)


def write_content():
    CONTENT.mkdir(parents=True, exist_ok=True)
    for layer, states in walker.LAYERS:
        for state, draw in states.items():
            canvas = draw()
            save(framed(canvas.line), CONTENT / f"{picture_name(layer, state)}.png")
            save(framed(canvas.mask), CONTENT / f"{picture_name(layer, state)}-mask.png")
    on_map = small.walker()
    save(on_map.line, CONTENT / "on-map.png")
    save(on_map.mask, CONTENT / "on-map-mask.png")
    layers = {"schemaVersion": 1, "width": walker.WIDTH, "height": walker.H, "layers": [layer for layer, _ in walker.LAYERS]}
    (CONTENT / "layers.json").write_text(json.dumps(layers, indent=2) + "\n", encoding="utf-8", newline="\n")


def compose(states, selected=None, worn=False):
    """The layers over one another as the page shows them: each one's mask in the ground's colour, then its lines."""
    out = np.zeros((walker.H, walker.WIDTH, 3), np.uint8)
    out[:] = GROUND
    for layer, drawings in walker.LAYERS:
        if layer == "patches" and not worn:
            continue
        canvas = drawings[states.get(layer, "")]()
        out[framed(canvas.mask)] = AMBER_FILL if layer == selected else GROUND
        out[framed(canvas.line)] = AMBER if layer == selected else HULL if layer in ("legs", "hull", "patches") else LINE
    return Image.fromarray(out, "RGB")


def enlarged(image, scale):
    return image.resize((image.width * scale, image.height * scale), Image.NEAREST)


def alone(draw):
    canvas = draw()
    out = np.zeros((walker.H, walker.WIDTH, 3), np.uint8)
    out[:] = GROUND
    out[framed(canvas.line)] = LINE
    return Image.fromarray(out, "RGB")


def write_sheet(path, scale=2, gap=32, label_height=28):
    """The walker with its sections whole and damaged, then every layer's states, each cut to the space the layer takes."""
    font = ImageFont.load_default(18)
    groups = [[("whole", enlarged(compose(APPROVED), scale)), ("damaged, with patches", enlarged(compose({layer: "damaged" for layer in APPROVED}, worn=True), scale))]]
    for layer, drawings in sorted(walker.LAYERS, key=lambda entry: len(entry[1]) == 1):
        ys, xs = np.nonzero(np.any([framed(draw().mask) for draw in drawings.values()], axis=0))
        box = (int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1)
        groups.append([(picture_name(layer, state), enlarged(alone(draw).crop(box), scale)) for state, draw in drawings.items()])
    width = gap + sum(tile.width + gap for _, tile in groups[0])
    rows, x = [[]], gap
    for group in groups:
        group_width = sum(tile.width + gap for _, tile in group)
        if rows[-1] and x + group_width > width:
            rows.append([])
            x = gap
        rows[-1] += group
        x += group_width
    heights = [max(tile.height for _, tile in row) + label_height + gap for row in rows]
    sheet = Image.new("RGB", (width, sum(heights) + gap), GROUND)
    pen = ImageDraw.Draw(sheet)
    y = gap
    for row, height in zip(rows, heights):
        x = gap
        for name, tile in row:
            pen.text((x, y), name, fill=LABEL, font=font)
            sheet.paste(tile, (x, y + label_height))
            x += tile.width + gap
        y += height
    sheet.save(path)


def write_preview(folder):
    folder.mkdir(parents=True, exist_ok=True)
    for layer, drawings in walker.LAYERS:
        for state in drawings:
            if state:
                compose({**APPROVED, layer: state}, layer).save(folder / f"{picture_name(layer, state)}.png")
    compose(APPROVED).save(folder / "whole.png")
    compose({layer: "damaged" for layer in APPROVED}, worn=True).save(folder / "damaged.png")
    write_sheet(folder / "sheet.png")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Draws the outfit's base.")
    parser.add_argument("--preview", type=Path, metavar="FOLDER", help="write a sheet of every state there instead of the content")
    preview = parser.parse_args().preview
    write_preview(preview) if preview else write_content()
