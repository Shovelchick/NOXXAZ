"""Draws the stage introduction panels with the Animagine XL 3.1 image model.

Run:  python tools/make_intro_art.py MODEL_DIR [stageN_line ...]
(needs torch, diffusers, transformers and accelerate; a CPU with AVX-512/AMX or a GPU)
Model licence: CreativeML Open RAIL++-M. Characters, ships and scenes are original to NOXXAZ.
"""
import pathlib, sys, time
import torch
from diffusers import EulerAncestralDiscreteScheduler, StableDiffusionXLPipeline

OUT = pathlib.Path(__file__).resolve().parent.parent / "Noxxaz/Content/Intro"

VOSS = ("1girl, solo, adult woman, 30 years old, short auburn bob hair, green eyes, freckles, "
        "white and orange flight suit, shoulder harness")
HALE = ("1boy, solo, old man, grey hair, short grey beard, scar on eyebrow, dark navy officer coat, "
        "high collar, silver insignia")
RUIZ = ("1boy, solo, adult man, buzz cut, black hair, dark skin, broad shoulders, olive green tactical vest, "
        "headset")
PIP = ("no humans, small spherical white robot drone, single round cyan lens eye, two small side fins, hovering")
STYLE = "anime screencap, cel shading, cinematic lighting, science fiction, masterpiece, best quality, very aesthetic"
NEGATIVE = ("nsfw, lowres, bad anatomy, bad hands, extra fingers, text, logo, watermark, signature, username, "
            "worst quality, low quality, jpeg artifacts, child, loli, multiple views")

PANELS = {
    "stage1_0": "no humans, dark mining colony at night on a barren moon, lights going out, starry sky, wide shot",
    "stage1_1": f"{HALE}, grim expression, spaceship command bridge, red hologram of machines",
    "stage1_2": "no humans, gigantic ring shaped orbital space station with docking gates, blue planet behind, wide shot",
    "stage1_3": f"{PIP}, inside spaceship hangar, fuel gauge hologram",
    "stage1_4": f"{VOSS}, confident smirk, sitting in fighter cockpit, holding flight helmet, hangar lights",
    "stage2_0": f"{PIP}, flying over a lava planet surface, heat haze, orange glow",
    "stage2_1": f"{RUIZ}, serious, pointing at hologram map, industrial foundry on screen, orange light",
    "stage2_2": f"{VOSS}, worried but focused, fighter cockpit, orange light from below, close-up",
    "stage2_3": "no humans, deep red canyon with a huge industrial foundry, molten metal, gun turrets, wide shot",
    "stage2_4": f"{VOSS}, determined, wearing flight helmet with raised visor, fighter cockpit, motion lines",
    "stage3_0": "no humans, ice moon covered with huge satellite dishes, aurora in black sky, wide shot",
    "stage3_1": f"{PIP}, inside a dark ice cave, concentric red sound wave rings around it",
    "stage3_2": f"{VOSS}, raised eyebrow, fighter cockpit, blue ice light",
    "stage3_3": f"{PIP}, proud, tilted, fighter cockpit dashboard, blue light",
    "stage3_4": f"{VOSS}, grinning, gripping flight stick, fighter cockpit, blue ice light",
    "stage4_0": f"{RUIZ}, relaxed smile, leaning back in chair, window with stars",
    "stage4_1": "no humans, dense asteroid field laced with purple energy beams, deep space, wide shot",
    "stage4_2": f"{HALE}, pointing forward, command bridge, purple nebula in window",
    "stage4_3": f"{VOSS}, side view, looking out of cockpit canopy at giant shadow among asteroids",
    "stage4_4": f"{RUIZ}, fierce grin, clenched fist, gunnery station, purple light",
    "stage5_0": f"{HALE}, solemn, saluting, command bridge, red alert light",
    "stage5_1": f"{PIP}, facing a giant glowing magenta eye in darkness",
    "stage5_2": f"{VOSS}, angry, fighter cockpit, magenta light, close-up",
    "stage5_3": f"{VOSS}, gentle smile, looking at small spherical white robot with cyan eye, cockpit, magenta light",
    "stage5_4": "no humans, spacecraft, jet fighter with swept wings, white hull, orange tail fins, twin engines, flying toward a giant magenta energy core, speed lines, view from behind",
}

def main(model, names):
    device = "cuda" if torch.cuda.is_available() else "cpu"
    pipe = StableDiffusionXLPipeline.from_pretrained(model, torch_dtype=torch.bfloat16, use_safetensors=True,
                                                     add_watermarker=False)
    pipe.scheduler = EulerAncestralDiscreteScheduler.from_config(pipe.scheduler.config)
    pipe.to(device)
    pipe.vae.enable_tiling()
    OUT.mkdir(parents=True, exist_ok=True)
    for name in names or PANELS:
        start = time.time()
        seed = list(PANELS).index(name) + 100
        image = pipe(f"{PANELS[name]}, {STYLE}", negative_prompt=NEGATIVE, width=1344, height=768,
                     num_inference_steps=22, guidance_scale=6,
                     generator=torch.Generator(device).manual_seed(seed)).images[0]
        image.save(OUT / f"{name}.png")
        print(name, f"{time.time() - start:.0f}s", flush=True)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
