"""Cuts the radio portraits out of the intro panels, so each speaker looks as they do in the story.

Run:  python tools/make_portraits.py      (needs Pillow)
"""
import pathlib
from PIL import Image

CONTENT = pathlib.Path(__file__).resolve().parent.parent / "Noxxaz/Content"
# speaker: (panel, centre x, centre y, side) in panel pixels
CROPS = {
    "hale": ("stage1_1", 640, 330, 520),
    "voss": ("stage3_2", 627, 300, 500),
    "ruiz": ("stage4_0", 815, 280, 440),
    "pip": ("stage1_3", 712, 480, 540),
}
SIZE = 256

out = CONTENT / "Portraits"
out.mkdir(exist_ok=True)
for name, (panel, x, y, side) in CROPS.items():
    art = Image.open(CONTENT / "Intro" / f"{panel}.png").convert("RGB")
    left = min(max(0, x - side // 2), art.width - side)
    top = min(max(0, y - side // 2), art.height - side)
    art.crop((left, top, left + side, top + side)).resize((SIZE, SIZE), Image.LANCZOS).save(out / f"{name}.png")
