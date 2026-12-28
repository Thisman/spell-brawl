"""Pack Super Pixel Effects Gigapack Free v3.4.0 (Will Tice / unTied Games)
and the project's icons and original meteor and black hole animations.

python Tools/Art/pack_effects.py /path/to/unpacked/pack [--check]
Requires Pillow. Pass the directory containing PNG, or PNG itself.
Numbered frames refer to frameNNNN.png, starting at zero.
"""

import argparse
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageOps


ROOT = Path(__file__).resolve().parents[2] / "Assets/SpellBrawl"
ICONS = ROOT / "Art/UI/Resources/Icons"
# Spell Brawl's original bottom two rows, preserved from SpellSheet.png at fee9867.
METEOR_HORIZON = Path(__file__).with_name("MeteorHorizon.png")
OUTPUTS = ROOT / "Editor/SourceAssets/Sheet.bytes", ROOT / "Art/Textures/Effects/SpellSheet.png"
TILE, COLUMNS, ROWS = 64, 8, 26

# SpellClips.cs, from top left. Start, native canvas, PNG folder, frames.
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
    (106, 24, "status_confused_001_small_yellow", range(16)),
    (122, 64, "stylized_explosion_003_small_yellow", range(14)),
)

# Match the icons in EffectGallery. The final slot keeps the pull arrow.
STATUSES = (
    (ICONS / "Cards/aegis.png", None),
    (ICONS / "Cards/mirror.png", None),
    (ICONS / "Cards/mute.png", None),
    (ICONS / "Menu/Swords.png", None),
    (ICONS / "Cards/vortex.png", None),
    ("status_poison_001_small_green", 2),
    (ICONS / "Menu/ArrowRight.png", None),
)

# SpellView.cs rows count up from the bottom. Trim the transparent borders
# around standalone symbols so their visible outlines fill the quad.
SHAPES = (
    ("symmetrical_impact_001_large_yellow", 0),  # spark
    ("lightning_burst_001_large_violet", 1),    # core
    ("stylized_explosion_002_small_violet", 4), # shield
    ("scifi_warp_002_small_red", 7),           # ground ring
    ("round_sparkle_burst_001_large_blue", 2),  # swirl
    ("scifi_warp_002_small_red", 6),           # ground ring with outer sparks
    ("round_sparkle_burst_001_large_blue", 0),     # diffuse flash
    ("round_light_burst_001_small_yellow", 2),      # horizontal beam
)

# Keep the full ring without the loose sparks outside it. Box edges use
# Pillow's left, top, right (exclusive), bottom (exclusive) convention.
CROPS = {("scifi_warp_002_small_red", 7): (11, 11, 37, 37)}


def manifest():
    for start, size, source, frames in CLIPS:
        for i, index in enumerate(frames):
            yield start + i, source, index, size, False
    # Keep the first frame of the former fire loop outside the one-shot clip.
    yield 136, "stylized_explosion_003_small_yellow", 2, TILE, False
    for cell, (source, index) in enumerate(STATUSES, start=137):
        yield cell, source, index, TILE, index is not None

    def row(y, source, frames, *, trim=False):
        for x, frame in enumerate(frames):
            yield (ROWS - 1 - y) * COLUMNS + x, source, frame, TILE, trim

    # Keep the fireball core at (32,46). The boomerang reuses its three
    # distinct frames in a forward/backward cycle in SpellTimeline.
    for cell in range(5):
        yield 184 + cell, "fire_looping_003A_small_orange", cell, TILE, False
    for cell in range(3):
        yield 189 + cell, "stylized_explosion_002_small_violet", cell+3, TILE, False
    yield from row(3, "scifi_charge_up_001_small_yellow", (0, 1, 3, 4, 6, 7, 9, 10))    # Star
    yield from row(4, "symmetrical_impact_004_small_yellow", range(8))                   # Flash
    yield from row(5, "round_heart_burst_001_large_red", range(4, 12), trim=True)        # Heal
    for x, (source, index) in enumerate(SHAPES):
        # Keep the radiating spokes centred on the ring despite uneven sparks.
        trim = (source, index) != ("scifi_warp_002_small_red", 6)
        yield (ROWS - 1 - 6) * COLUMNS + x, source, index, TILE, trim
    yield from row(7, "scifi_warp_001_small_green", range(2,10))                          # Wormhole


def pack(png):
    sources = {}
    for path in png.glob("*/*/*/frame0000.png"):
        if path.parent.name in sources:
            raise ValueError(f"Ambiguous source {path.parent.name}")
        sources[path.parent.name] = path.parent
    atlas = Image.new("RGBA", (COLUMNS * TILE, ROWS * TILE))
    with Image.open(METEOR_HORIZON) as strip:
        if strip.mode != atlas.mode or strip.size != (atlas.width, 2 * TILE):
            raise ValueError(f"Unexpected animation strip format {strip.size} {strip.mode}")
        atlas.paste(strip, (0, atlas.height - strip.height))
    filled = set(range((ROWS - 2) * COLUMNS, ROWS * COLUMNS))
    for cell, source, index, size, trim in manifest():
        if index is None:
            path = source
        else:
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
                    raise ValueError(f"Cell {cell} differs from source")
    except (OSError, ValueError) as error:
        parser.error(str(error))
    print(f"Verified both sheets: {COLUMNS * ROWS} cells from the pack, icons and game animations.")


if __name__ == "__main__":
    main()
