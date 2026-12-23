"""Cuts the title screen's animation layers out of the supplied logo painting.

Usage: python tools/make_title_art.py   (needs numpy, Pillow and opencv-python-headless)
"""
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

TOOLS = Path(__file__).resolve().parent
OUT = TOOLS.parent / "Noxxaz" / "Content" / "Title"
WIDTH = 1920

source = Image.open(TOOLS / "art" / "noxxaz_logo.png").convert("RGB")
HEIGHT = round(source.height * WIDTH / source.width)
art = np.array(source.resize((WIDTH, HEIGHT), Image.LANCZOS))

# The painting has a genre ribbon across its top left corner. Sky is painted over it: the colours around the
# corner carried inwards, then grain and stars to match.
RIBBON = 340  # how far along each edge the ribbon reaches, in source pixels
reach = RIBBON * WIDTH / source.width
rows, columns = np.mgrid[0:HEIGHT, 0:WIDTH]
past = (columns + rows - reach) / np.sqrt(2)  # distance beyond the ribbon's long edge
t = np.clip(1 - past / 70, 0, 1)
cover = (t * t * (3 - 2 * t))[..., None]  # eased, so that the new sky has no visible edge
eighth = (WIDTH // 8, HEIGHT // 8)
low = cv2.inpaint(cv2.resize(art, eighth, interpolation=cv2.INTER_AREA),
                  (cv2.resize(cover, eighth) > 0.02).astype(np.uint8), 12, cv2.INPAINT_TELEA)
sky = cv2.GaussianBlur(cv2.resize(low, (WIDTH, HEIGHT), interpolation=cv2.INTER_CUBIC), (0, 0), 22).astype(np.float32)
random = np.random.default_rng(7)
# Faint clouds, as in the rest of the painting's sky.
clouds = cv2.resize(random.normal(0, 1, (HEIGHT // 80 + 1, WIDTH // 80 + 1)).astype(np.float32), (WIDTH, HEIGHT),
                    interpolation=cv2.INTER_CUBIC)
sky *= 1 + 0.14 * cv2.GaussianBlur(clouds, (0, 0), 16)[..., None]
sky *= (1 - 0.3 * np.clip((reach - columns - rows) / reach, 0, 1))[..., None]  # deeper space in the corner
sky += cv2.GaussianBlur(random.normal(0, 5, (HEIGHT, WIDTH)).astype(np.float32), (0, 0), 0.8)[..., None]
stars = np.zeros((HEIGHT, WIDTH, 3), np.float32)
for _ in range(170):
    at = (int(random.integers(0, reach)), int(random.integers(0, reach)))
    brightness = float(random.random() ** 3) * 200 + 35
    radius = 2 if random.random() < 0.05 else 1 if random.random() < 0.35 else 0
    cv2.circle(stars, at, radius, (brightness * 0.8, brightness * 0.92, brightness), -1, cv2.LINE_AA)
sky += cv2.GaussianBlur(stars, (0, 0), 0.7)
art = np.clip(art * (1 - cover) + sky * cover, 0, 255).astype(np.uint8)

# The emblem's outline, traced on a 2x crop of the source whose corner is at (250, 30).
EMBLEM = [
    (155, 168), (262, 195), (490, 278), (600, 345), (606, 290), (700, 325), (790, 345), (880, 385),
    (943, 335), (946, 382), (1003, 366), (1064, 382), (1064, 334), (1125, 385), (1215, 345),
    (1300, 325), (1398, 289), (1393, 345), (1520, 280), (1752, 196), (1852, 166), (1800, 268),
    (1730, 300), (1748, 308), (1712, 372), (1640, 420), (1640, 446), (1860, 446), (1860, 500),
    (1800, 640), (1795, 690), (1860, 742), (1860, 780), (1520, 782), (1500, 826), (1362, 830),
    (1350, 850), (1408, 905), (1270, 848), (1215, 840), (1200, 905), (1150, 935), (1142, 1020),
    (1075, 1020), (1045, 930), (1030, 930), (1020, 985), (985, 985), (975, 930), (960, 930),
    (925, 1020), (875, 1000), (855, 935), (822, 870), (840, 800), (715, 850), (598, 905),
    (650, 840), (640, 830), (500, 826), (470, 790), (382, 785), (170, 830), (163, 640),
    (195, 640), (185, 500), (150, 480), (85, 447), (345, 447), (345, 405), (290, 345),
    (262, 305), (290, 300), (212, 270),
]
scale = WIDTH / source.width
outline = np.array([((x / 2 + 250) * scale, (y / 2 + 30) * scale) for x, y in EMBLEM], np.int32)
mask = np.zeros((HEIGHT, WIDTH), np.uint8)
cv2.fillPoly(mask, [outline], 255)
mask = cv2.GaussianBlur(mask, (5, 5), 0)

hsv = cv2.cvtColor(art, cv2.COLOR_RGB2HSV)
hue, sat, val = (hsv[..., i].astype(np.float32) for i in range(3))


def ramp(x, low, high):
    return np.clip((x - low) / (high - low), 0, 1)


def save(name, rgb, alpha, size=None):
    """Saved with straight alpha; the game premultiplies on loading."""
    image = Image.fromarray(np.dstack([rgb, alpha]).astype(np.uint8), "RGBA")
    if size:
        image = image.resize(size, Image.LANCZOS)
    image.save(OUT / name)


def region(boxes):
    """A soft-edged mask of boxes given in source pixels."""
    out = np.zeros((HEIGHT, WIDTH), np.float32)
    for x0, y0, x1, y1 in boxes:
        out[int(y0 * scale):int(y1 * scale), int(x0 * scale):int(x1 * scale)] = 1
    return cv2.GaussianBlur(out, (0, 0), 14)


def glow(name, lit, where):
    """The lit pixels and their halo, for adding back over the picture to brighten it."""
    core = art.astype(np.float32) * (lit * where)[..., None]
    small = cv2.resize(core, (WIDTH // 2, HEIGHT // 2), interpolation=cv2.INTER_AREA)
    halo = cv2.GaussianBlur(small, (0, 0), 7) * 1.5 + small * 0.55
    halo = np.clip(halo, 0, 255)
    alpha = halo.max(axis=2)
    colour = halo / np.maximum(alpha, 1)[..., None] * 255
    save(name, np.clip(colour, 0, 255), alpha)


OUT.mkdir(parents=True, exist_ok=True)

# The picture with the emblem painted out, so that the emblem can float over it.
hole = cv2.dilate((mask > 20).astype(np.uint8), np.ones((9, 9), np.uint8))
small = cv2.inpaint(cv2.resize(art, (WIDTH // 2, HEIGHT // 2), interpolation=cv2.INTER_AREA),
                    cv2.resize(hole, (WIDTH // 2, HEIGHT // 2), interpolation=cv2.INTER_NEAREST), 6, cv2.INPAINT_TELEA)
filled = np.where(hole[..., None] > 0, cv2.resize(small, (WIDTH, HEIGHT)), art)
Image.fromarray(filled).save(OUT / "backdrop.png")

save("emblem.png", art, mask)

# What the light sweep catches: the bright, unsaturated metal of the emblem.
metal = ramp(val, 110, 215) * (1 - ramp(sat, 70, 150)) * (mask / 255)
save("shine.png", np.full_like(art, 255), metal * 255)

cyan = ramp(val, 170, 245) * ramp(sat, 70, 140) * ((hue > 82) & (hue < 112))
orange = ramp(val, 170, 245) * ramp(sat, 110, 190) * ((hue > 5) & (hue < 28))
fire = ramp(val, 190, 250) * ramp(sat, 60, 150) * ((hue < 30) | (hue > 140))
everywhere = np.ones((HEIGHT, WIDTH), np.float32)
emblem = mask.astype(np.float32) / 255
glow("glow_blue.png", cyan, emblem)
glow("glow_orange.png", orange, emblem)
# Exhausts and laser bolts of the pilot's wing, then the enemy's guns, missiles and engines.
glow("engines.png", cyan, region([(0, 150, 480, 640)]) * (1 - emblem))
glow("fire.png", fire, region([(940, 0, 1503, 640)]) * (1 - emblem))


# CGA has four colours, so the nearest one to each pixel would swamp the picture in cyan. These layers are
# drawn for it instead: black space, cyan and magenta shapes, white highlights, and no dithering.
CYAN, MAGENTA, WHITE = (85, 255, 255), (255, 85, 255), (255, 255, 255)


def four(picture, dim, bright):
    smooth = cv2.medianBlur(picture, 5)
    tones = cv2.cvtColor(smooth, cv2.COLOR_RGB2HSV)
    luma = cv2.cvtColor(smooth, cv2.COLOR_RGB2GRAY)
    warm = (tones[..., 0] < 35) | (tones[..., 0] > 135)
    out = np.zeros_like(picture)
    out[luma > dim] = CYAN
    out[(luma > dim) & warm & (tones[..., 1] > 60)] = MAGENTA
    out[luma > bright] = WHITE
    return out


Image.fromarray(four(filled, 100, 205)).save(OUT / "backdrop_cga.png")
plate = four(art, 90, 175)
# The neon strips take their own colours, and swap to white when lit.
for name, strips in (("emblem_cga.png", (CYAN, MAGENTA)), ("emblem_cga_lit.png", (WHITE, WHITE))):
    emblem_art = plate.copy()
    emblem_art[cyan > 0.3] = strips[0]
    emblem_art[orange > 0.3] = strips[1]
    save(name, emblem_art, np.where(mask > 127, 255, 0))
