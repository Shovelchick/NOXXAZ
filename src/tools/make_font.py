"""Rasterises Orbitron (SIL Open Font License) into the glyph atlas the game draws text with.

Run:  python tools/make_font.py path/to/Orbitron.ttf     (needs pillow)
"""
import json, pathlib, sys
from PIL import Image, ImageDraw, ImageFont

OUT = pathlib.Path(__file__).resolve().parent.parent / "Noxxaz/Content/Fonts"
font = ImageFont.truetype(sys.argv[1], 64)
font.set_variation_by_name("Bold")
atlas = Image.new("RGBA", (1024, 1024), (255, 255, 255, 0))
draw = ImageDraw.Draw(atlas)
glyphs, x, y, line = {}, 2, 2, 96
for code in range(32, 127):
    c = chr(code)
    advance = font.getlength(c)
    w = int(advance) + 12
    if x + w + 24 > atlas.width:
        x, y = 2, y + line + 2
    draw.text((x + 6, y + 6), c, font=font, fill=(255, 255, 255, 255))
    glyphs[c] = [x, y, w, line, advance]
    x += w + 24  # room for the next glyph's overhang, such as the tail of "j"
OUT.mkdir(parents=True, exist_ok=True)
atlas.save(OUT / "orbitron.png")
(OUT / "orbitron.json").write_text(json.dumps(glyphs))
