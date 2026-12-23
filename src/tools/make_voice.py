"""Renders NOXXAZ's original dialogue and radio callouts with the Kokoro-82M voice model.

Run:  python tools/make_voice.py path/to/kokoro-v1.0.onnx path/to/voices-v1.0.bin
(needs kokoro-onnx, numpy, scipy and ffmpeg). Model and voices are Apache-2.0.
Callouts are read from Content/Callouts.json and intro lines from Content/Stages/*.json,
so text and audio cannot drift apart.
"""
import json, pathlib, subprocess, sys
import numpy as np
from scipy import signal
from kokoro_onnx import Kokoro

CONTENT = pathlib.Path(__file__).resolve().parent.parent / "Noxxaz/Content"
OUT = CONTENT / "Voice"
# speaker: (voice, speed, accent)
CAST = {"HALE": ("bm_george", 0.98, "en-gb"), "VOSS": ("af_bella", 1.04, "en-us"),
        "PIP": ("bf_emma", 1.02, "en-gb"), "RUIZ": ("am_fenrir", 1.02, "en-us")}

def radio(x, sr, amount):
    """Band-limits and saturates speech so that it sounds like it came over a cockpit set."""
    band = signal.sosfilt(signal.butter(3, [320, 3600], "bandpass", fs=sr, output="sos"), x)
    hot = np.tanh(band * 3.5) / np.tanh(3.5)
    y = x * (1 - amount) + hot * amount
    hiss = np.random.default_rng(3).standard_normal(len(y)) * 0.006 * amount
    y = y + signal.sosfilt(signal.butter(2, [800, 4000], "bandpass", fs=sr, output="sos"), hiss)
    return y / max(1e-9, np.abs(y).max()) * 0.92

def main(model, voices):
    tts = Kokoro(model, voices)
    OUT.mkdir(parents=True, exist_ok=True)

    def render(name, speaker, text, amount):
        voice, speed, lang = CAST[speaker]
        audio, sr = tts.create(text, voice=voice, speed=speed, lang=lang)
        pcm = (radio(audio, sr, amount) * 32767).astype("<i2").tobytes()
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(sr), "-ac", "1",
                        "-i", "-", "-ar", "44100", str(OUT / f"{name}.wav")], input=pcm, check=True)

    # A category's first line is <category>.wav, the rest are <category>_2.wav and so on.
    for category, lines in json.loads((CONTENT / "Callouts.json").read_text()).items():
        for i, line in enumerate(lines):
            render(category if i == 0 else f"{category}_{i + 1}", line["speaker"], line["text"], 0.85)
    for stage in sorted((CONTENT / "Stages").glob("stage*.json")):
        data = json.loads(stage.read_text())
        for i, line in enumerate(data["intro"]):
            render(f"intro{data['number']}_{i}", line["speaker"], line["text"], 0.3)
    print(len(list(OUT.glob("*.wav"))), "clips")

main(*sys.argv[1:3])
