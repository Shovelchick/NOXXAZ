# Asset sources

| Asset | Source | Licence |
|---|---|---|
| `Models/*` | Modelled and baked for this game by `tools/make_models.py` (Blender) | Part of this repository |
| `Audio/*.ogg` | Original compositions, synthesised by `tools/make_audio.py` | Part of this repository |
| `Audio/*.wav` | Original sound effects, synthesised by `tools/make_audio.py` | Part of this repository |
| `Voice/*.wav` | Original script, spoken by the Kokoro-82M model (kokoro-onnx release `model-files-v1.0`) through `tools/make_voice.py` | Model and voices: Apache-2.0 |
| `Portraits/*.png` | Cropped from the intro panels by `tools/make_portraits.py` | Same as `Intro/*.png` |
| `Fonts/orbitron.*` | Orbitron, from github.com/google/fonts, rasterised by `tools/make_font.py` | SIL OFL 1.1 (`Fonts/OFL.txt`) |
| `Textures/*.jpg`, surfaces baked into `Models/*.png` | Photographs from polyhaven.com: blue_metal_plate, green_metal_rust, rusty_metal_sheet, rock_face_03, metal_plate_02, red_laterite_soil_stones, snow_02, metal_grate_rusty, painted_metal_shutter; graded by `tools/fetch_textures.py` | CC0 |
| `Intro/*.png` | Drawn for this game by `tools/make_intro_art.py` with the Animagine XL 3.1 image model (huggingface.co/cagliostrolab/animagine-xl-3.1); original characters and scenes | Model: CreativeML Open RAIL++-M |
| `Title/*.png` | Layers cut by `tools/make_title_art.py` from the logo painting the repository owner supplied (`tools/art/noxxaz_logo.png`) | Supplied by the repository owner |
| `Stages/*.json` | Original layouts and script, from `tools/make_stages.py` | Part of this repository |

