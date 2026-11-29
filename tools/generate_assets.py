"""Generates the clicker demo's placeholder art + click sound into ../clicker/resources.
Run:  python tools/generate_assets.py     (needs: pip install pillow)
Every button PNG is a horizontal sprite sheet of 4 frames:
  0 = normal | 1 = pressed | 2 = can't afford (greyed) | 3 = maxed (gold)
"""
import math, os, random, struct, wave
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(__file__), "..", "clicker", "resources")
os.makedirs(OUT, exist_ok=True)
SS = 4  # supersampling for smooth edges

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))

def finish(img, w, h):
    return img.resize((w, h), Image.LANCZOS)

# ---------- big round button (2 frames: normal, pressed) ----------
def big_button():
    S = 220
    sheet = Image.new("RGBA", (S * 2, S), (0, 0, 0, 0))
    for f in range(2):
        img = Image.new("RGBA", (S * SS, S * SS), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        pad = (10 if f == 0 else 16) * SS
        box = (pad, pad, S * SS - pad, S * SS - pad)
        base = (46, 204, 113) if f == 0 else (30, 150, 85)
        d.ellipse(box, fill=lerp(base, (0, 0, 0), 0.35))                       # rim
        inset = 10 * SS
        d.ellipse((box[0] + inset, box[1] + inset, box[2] - inset, box[3] - inset), fill=base)
        if f == 0:                                                              # shine (alpha-blended)
            shine = Image.new("RGBA", img.size, (0, 0, 0, 0))
            ImageDraw.Draw(shine).ellipse((S * SS * 0.30, S * SS * 0.22, S * SS * 0.56, S * SS * 0.36), fill=(255, 255, 255, 90))
            img = Image.alpha_composite(img, shine)
        sheet.paste(finish(img, S, S), (f * S, 0))
    sheet.save(os.path.join(OUT, "button_click.png"))

# ---------- rounded rect buttons (4 frames) ----------
W, H = 200, 80
PALETTES = {  # normal, pressed, disabled, maxed
    "upgrade": [(52, 152, 219), (31, 97, 141), (84, 96, 108), (241, 196, 15)],
    "auto":    [(230, 126, 34), (160, 82, 12), (96, 90, 84),  (241, 196, 15)],
}

def icon_up_arrow(d, cx, cy, s, col):
    d.polygon([(cx, cy - s), (cx + s, cy + s * 0.1), (cx + s * 0.4, cy + s * 0.1), (cx + s * 0.4, cy + s),
               (cx - s * 0.4, cy + s), (cx - s * 0.4, cy + s * 0.1), (cx - s, cy + s * 0.1)], fill=col)

def icon_clock(d, cx, cy, s, col):
    w = int(s * 0.28)
    d.ellipse((cx - s, cy - s, cx + s, cy + s), outline=col, width=w)
    d.line((cx, cy, cx, cy - s * 0.65), fill=col, width=w)
    d.line((cx, cy, cx + s * 0.5, cy + s * 0.2), fill=col, width=w)

def wide_button(name, icon):
    sheet = Image.new("RGBA", (W * 4, H), (0, 0, 0, 0))
    for f in range(4):
        img = Image.new("RGBA", (W * SS, H * SS), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        base = PALETTES[name][f]
        m = (4 if f != 1 else 8) * SS
        r = 18 * SS
        d.rounded_rectangle((m, m, W * SS - m, H * SS - m), r, fill=lerp(base, (0, 0, 0), 0.4))
        d.rounded_rectangle((m + 5 * SS, m + 5 * SS, W * SS - m - 5 * SS, H * SS - m - 5 * SS), r - 4 * SS, fill=base)
        ink = (255, 255, 255, 255) if f != 2 else (170, 170, 170, 255)
        if f == 3: ink = (90, 65, 0, 255)
        icon(d, W * SS / 2, H * SS / 2, 20 * SS, ink)
        sheet.paste(finish(img, W, H), (f * W, 0))
    sheet.save(os.path.join(OUT, f"button_{name}.png"))

# ---------- level pips (2 frames: off, on) ----------
def pips():
    S = 20
    sheet = Image.new("RGBA", (S * 2, S), (0, 0, 0, 0))
    for f, col in enumerate([(70, 70, 80), (241, 196, 15)]):
        img = Image.new("RGBA", (S * SS, S * SS), (0, 0, 0, 0))
        ImageDraw.Draw(img).rounded_rectangle((2 * SS, 2 * SS, (S - 2) * SS, (S - 2) * SS), 4 * SS, fill=col)
        sheet.paste(finish(img, S, S), (f * S, 0))
    sheet.save(os.path.join(OUT, "pip.png"))

# ---------- click.wav : short tick, 44.1kHz mono 16-bit ----------
def click_wav():
    sr, dur = 44100, 0.07
    rnd = random.Random(1)
    samples = []
    for i in range(int(sr * dur)):
        t = i / sr
        env = math.exp(-t * 70)
        tone = math.sin(2 * math.pi * (900 - 4000 * t) * t) * 0.7
        noise = (rnd.random() * 2 - 1) * 0.3 * math.exp(-t * 200)
        samples.append(int(max(-1, min(1, (tone + noise) * env)) * 32000))
    with wave.open(os.path.join(OUT, "click.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes(b"".join(struct.pack("<h", s) for s in samples))

big_button(); wide_button("upgrade", icon_up_arrow); wide_button("auto", icon_clock); pips(); click_wav()
print("assets written to", os.path.abspath(OUT))
