"""Pack Super Pixel Effects Gigapack Free v2.6.0 (Will Tice / unTied Games).

python Tools/Art/pack_effects.py /path/to/unpacked/pack [--check]
Requires Pillow. Pass the directory containing PNG, or PNG itself.
All indices in the source manifest refer to frameNNNN.png, starting at zero.
"""

import argparse
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageOps


ROOT = Path(__file__).resolve().parents[2] / "Assets/SpellBrawl"
OUTPUTS = ROOT / "Editor/SourceAssets/Sheet.bytes", ROOT / "Art/Textures/Effects/SpellSheet.png"
TILE, COLUMNS, ROWS = 64, 8, 26

# SpellClips.cs, from top left. Start, native canvas, PNG folder, frames.
# Stun samples the complete 24-frame sparkle loop in 16 steps. For a continuous
# fire bed, play the hot part of the blast back and forth before it turns to smoke.
CLIPS = (
    (0, 48, "symmetrical_explosion_004_small_orange", range(10)),
    (10, 32, "symmetrical_explosion_002_small_orange", range(11)),
    (21, 64, "epic_explosion_001_small_orange", range(13)),
    (34, 48, "lightning_burst_003_small_violet", range(10)),
    (44, 64, "lightning_strike_001_small_violet", range(7)),
    (51, 48, "symmetrical_impact_002_small_blue", range(10)),
    (61, 64, "spell_poison_001_small_green", range(17)),
    (78, 64, "spell_heal_001_small_red", range(16)),
    (94, 64, "scifi_warp_003_small_blue", range(12)),
    (106, 24, "status_sparkling_001_small_yellow", tuple(i * 3 // 2 for i in range(16))),
    (122, 64, "stylized_explosion_003_small_yellow", (2, 3, 4, 5, 6, 5, 4, 3, 2, 3, 4, 5, 6, 5, 4)),
)

# The remaining seven cells in the last clip row (137–143, left to right).
STATUSES = (
    ("spell_defense_up_001_small_blue", 10),
    ("spell_attack_up_001_small_red", 10),
    ("symbol_warning_001_large_yellow", 10),
    ("symbol_failure_001_large_red", 10),
    ("stylized_skull_smoke_burst_001_large_white", 4),
    ("status_poison_001_small_green", 2),
    ("spell_haste_001_large_green", 3),
)

# SpellView.cs rows count up from the bottom. Trim the transparent borders
# around standalone symbols so their visible outlines fill the quad.
SHAPES = (
    ("symmetrical_impact_001_large_yellow", 0),  # spark
    ("lightning_burst_001_large_violet", 1),    # core
    ("stylized_explosion_002_small_violet", 4), # shield
    ("scifi_warp_002_small_red", 7),           # ground ring
    ("round_sparkle_burst_001_large_blue", 2),  # swirl
    ("directional_impact_001_large_blue", 0),   # pointed hit
    ("round_sparkle_burst_001_large_blue", 0),     # diffuse flash
    ("round_light_burst_001_small_yellow", 2),      # horizontal beam
)

# Keep the full ring without the loose sparks outside it. Box edges use
# Pillow's left, top, right (exclusive), bottom (exclusive) convention.
CROPS = {("scifi_warp_002_small_red", 7): (11, 11, 37, 37)}


def manifest():
    for start, size, source, frames in CLIPS:
        for i, index in enumerate(frames):
            yield start + i, source, index, size, False, 0
    for cell, (source, index) in enumerate(STATUSES, start=137):
        yield cell, source, index, TILE, True, 0

    def row(y, source, frames, *, trim=False, spin=False):
        for x, frame in enumerate(frames):
            yield (ROWS - 1 - y) * COLUMNS + x, source, frame, TILE, trim, x // 2 if spin else 0

    yield from row(0, "stylized_explosion_002_small_violet", (3, 4, 5, 4, 3, 4, 5, 4))  # Horizon
    yield from row(1, "symmetrical_explosion_001_large_orange", (3, 4) * 4, spin=True)  # Meteor
    yield from row(2, "stylized_explosion_003_small_yellow", (2, 3, 4, 5, 6, 5, 4, 3))   # Fire
    yield from row(3, "scifi_charge_up_001_small_yellow", (0, 1, 3, 4, 6, 7, 9, 10))    # Star
    yield from row(4, "symmetrical_impact_004_small_yellow", range(8))                   # Flash
    yield from row(5, "round_heart_burst_001_large_red", range(4, 12), trim=True)        # Heal
    for x, (source, index) in enumerate(SHAPES):
        yield (ROWS - 1 - 6) * COLUMNS + x, source, index, TILE, True, 0
    yield from row(7, "symmetrical_smoke_burst_001_large_brown", (2, 3) * 4, trim=True, spin=True)


def pack(png):
    sources = {}
    for path in png.glob("*/*/*/frame0000.png"):
        if path.parent.name in sources:
            raise ValueError(f"Ambiguous source {path.parent.name}")
        sources[path.parent.name] = path.parent
    atlas = Image.new("RGBA", (COLUMNS * TILE, ROWS * TILE))
    filled = set()
    for cell, source, index, size, trim, turns in manifest():
        if source not in sources:
            raise ValueError(f"{source} missing under {png}")
        path = sources[source] / f"frame{index:04d}.png"
        with Image.open(path) as image:
            frame = image.convert("RGBA")
        if (source, index) in CROPS:
            frame = frame.crop(CROPS[source, index])
        if trim:
            frame = frame.crop(frame.getbbox())
        frame = ImageOps.contain(frame, (size, size), Image.Resampling.NEAREST)
        if turns:
            frame = frame.rotate(90 * turns, expand=True)
        if cell in filled or not frame.getbbox():
            raise ValueError(f"Duplicate or blank cell {cell} from {path}")
        filled.add(cell)
        x = cell % COLUMNS * TILE + (TILE - frame.width) // 2
        y = cell // COLUMNS * TILE + (TILE - frame.height) // 2
        atlas.paste(frame, (x, y))
    expected = set(range(COLUMNS * ROWS))
    if filled != expected:
        raise ValueError(f"Unexpected or missing cells {sorted(filled ^ expected)}")
    return atlas


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pack", type=Path)
    parser.add_argument("--check", action="store_true", help="Check both outputs without writing")
    args = parser.parse_args()
    png = args.pack if args.pack.name == "PNG" else args.pack / "PNG"
    try:
        atlas = pack(png)
        if not args.check:
            data = BytesIO()
            atlas.save(data, format="PNG", compress_level=9)
            for path in OUTPUTS:
                path.write_bytes(data.getvalue())
        if OUTPUTS[0].read_bytes() != OUTPUTS[1].read_bytes():
            raise ValueError("Sheet.bytes and SpellSheet.png differ")
        with Image.open(OUTPUTS[1]) as actual:
            if actual.size != atlas.size or actual.mode != atlas.mode:
                raise ValueError(f"Unexpected sheet format {actual.size} {actual.mode}")
            for cell in range(ROWS * COLUMNS):
                x, y = cell % COLUMNS * TILE, cell // COLUMNS * TILE
                box = x, y, x + TILE, y + TILE
                if actual.crop(box).tobytes() != atlas.crop(box).tobytes():
                    raise ValueError(f"Cell {cell} differs from pack")
    except (OSError, ValueError) as error:
        parser.error(str(error))
    print(f"Verified both sheets: {COLUMNS * ROWS} cells from the pack.")


if __name__ == "__main__":
    main()
