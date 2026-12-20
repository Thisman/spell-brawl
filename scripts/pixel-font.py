"""Rebuild the bundled font with fonttools[woff]. No font tools needed to run the game."""
import hashlib
import pathlib
import sys
from fontTools.ttLib import TTFont

# https://github.com/google/fonts/blob/main/ofl/pixelifysans/PixelifySans%5Bwght%5D.ttf
source = pathlib.Path(sys.argv[1])
digest = hashlib.sha256(source.read_bytes()).hexdigest()
if digest != "9ba86cd010a4de309d263ceff8e8044092c9db7efda869620cb9ff1c4389e8a5":
    raise ValueError("Expected Pixelify Sans 1.000 from Google Fonts")

font = TTFont(source, recalcTimestamp=False)
# The upstream Cyrillic cmap skips capital О and П. Both shapes already
# exist in the Greek set at the same cap height, advance and weights.
for table in font["cmap"].tables:
    if table.isUnicode():
        table.cmap[0x041E] = table.cmap[0x039F]
        table.cmap[0x041F] = table.cmap[0x03A0]

for record in font["name"].names:
    if record.nameID in (1, 3, 4, 6, 25):
        name = record.toUnicode().replace("Pixelify Sans", "Brawl Pixel").replace("PixelifySans", "BrawlPixel")
        record.string = name.encode(record.getEncoding())

target = pathlib.Path(__file__).resolve().parents[1] / "client/fonts/brawl-pixel.woff2"
font.flavor = "woff2"
font.save(target)
check = TTFont(target).getBestCmap()
assert set(range(0x410, 0x450)) | {0x401, 0x451} <= check.keys()
