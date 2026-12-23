"""Downloads the CC0 photographs from Poly Haven and grades them for the game.

Run:  python tools/fetch_textures.py        (needs pillow and numpy)

Each photo is brought to a common brightness with most of its colour removed, so that the
stage themes and model tints decide the hue while the photo supplies the surface detail.
Then rebuild the models: python tools/make_models.py
"""
import io, pathlib, urllib.request
import numpy as np
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent
URL = "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{0}/{0}_diff_1k.jpg"

# output path (relative to src/): (Poly Haven asset, colour kept, mean brightness, contrast)
TEXTURES = {
    "tools/textures/metal_panels": ("blue_metal_plate", 0.15, 0.62, 1.5),
    "tools/textures/painted_metal": ("green_metal_rust", 0.10, 0.68, 1.3),
    "tools/textures/metal_worn": ("rusty_metal_sheet", 0.20, 0.62, 1.2),
    "tools/textures/rock": ("rock_face_03", 0.35, 0.60, 1.2),
    "Noxxaz/Content/Textures/dock_floor": ("metal_plate_02", 0.25, 0.60, 1.6),
    "Noxxaz/Content/Textures/canyon_floor": ("red_laterite_soil_stones", 0.45, 0.60, 1.5),
    "Noxxaz/Content/Textures/ice_floor": ("snow_02", 0.30, 0.70, 1.3),
    "Noxxaz/Content/Textures/core_floor": ("metal_grate_rusty", 0.15, 0.58, 1.5),
    "Noxxaz/Content/Textures/metal_panels": ("painted_metal_shutter", 0.20, 0.64, 1.3),
    "Noxxaz/Content/Textures/metal_worn": ("rusty_metal_sheet", 0.20, 0.60, 1.3),
    "Noxxaz/Content/Textures/rock": ("rock_face_03", 0.35, 0.60, 1.2),
}

def main():
    cache = {}
    for target, (asset, keep, mean, contrast) in TEXTURES.items():
        if asset not in cache:
            request = urllib.request.Request(URL.format(asset), headers={"User-Agent": "asset-fetch/1.0"})
            with urllib.request.urlopen(request) as response:
                cache[asset] = np.asarray(Image.open(io.BytesIO(response.read())).convert("RGB"), np.float32) / 255
        photo = cache[asset]
        grey = photo @ np.array([0.299, 0.587, 0.114], np.float32)
        out = grey[..., None] + (photo - grey[..., None]) * keep
        out = (out - out.mean()) * contrast + mean
        path = ROOT.parent / f"{target}.jpg"
        path.parent.mkdir(parents=True, exist_ok=True)
        Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path, quality=90)
        print(target, "<-", asset)

main()
