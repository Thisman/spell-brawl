"""Pack Pixeloid Sans Regular and Bold from the extracted FontSpace directory.
Usage: python3 scripts/pixel-font.py /path/to/ttfs  (requires fonttools[woff])
Source: https://www.fontspace.com/pixeloid-font-f69232
"""
from hashlib import sha256
from pathlib import Path
import sys
from fontTools.ttLib import TTFont

faces = {
    "regular": ("PixeloidSans-*.ttf", "6c74e947e13eac61b3199cfe85ae78d3b27865aec4b9b4b39a05d34518d3bb3e"),
    "bold": ("PixeloidSansBold-*.ttf", "d8bc38413101440e2d68b8d886f82dae298e3d4550728b5c99f717377ed8a195"),
}
output = Path(__file__).resolve().parents[1] / "client/fonts"
required = set(range(0x410, 0x450)) | set(map(ord, "Ёё0123456789←↑↓→×№«»—…"))
for style, (pattern, digest) in faces.items():
    source, = Path(sys.argv[1]).glob(pattern)
    if sha256(source.read_bytes()).hexdigest() != digest:
        raise ValueError(f"Unexpected font version: {source}")
    font = TTFont(source, recalcTimestamp=False)
    # The OFL reserves the upstream name. Keep the attribution, outlines and metrics.
    for record in font["name"].names:
        if record.nameID in (1, 3, 4, 6):
            name = record.toUnicode().replace("Pixeloid Sans", "Spell Brawl UI").replace("PixeloidSans", "SpellBrawlUI")
            record.string = name.encode(record.getEncoding())
    font.flavor = "woff2"
    target = output / f"spell-brawl-ui-{style}.woff2"
    font.save(target)
    check = TTFont(target)
    assert required <= check.getBestCmap().keys()
    assert check.getBestCmap() == font.getBestCmap()
    assert check["hmtx"].metrics == font["hmtx"].metrics
