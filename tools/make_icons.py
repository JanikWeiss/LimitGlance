"""Erzeugt das App-Symbol von LimitGlance für alle Plattformen.

Aufruf (aus dem Repo-Ordner):  python3 tools/make_icons.py
Benötigt Pillow (pip install pillow).

Das Symbol ist bewusst eigenständig (zwei Ring-Anzeigen) und enthält kein Anthropic- oder Claude-Logo.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
SS = 4  # Supersampling für glatte Kanten

TEAL = (43, 176, 166)
INDIGO = (110, 106, 240)
BG_TOP = (24, 27, 52)
BG_BOTTOM = (44, 49, 94)


def gradient(size):
    img = Image.new("RGB", (size, size))
    d = ImageDraw.Draw(img)
    for y in range(size):
        t = y / (size - 1)
        c = tuple(round(BG_TOP[i] + (BG_BOTTOM[i] - BG_TOP[i]) * t) for i in range(3))
        d.line([(0, y), (size, y)], fill=c)
    return img


def render(size, rounded=True, full_bleed=False):
    s = size * SS
    canvas = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    bg = gradient(s).convert("RGBA")
    mask = Image.new("L", (s, s), 0)
    md = ImageDraw.Draw(mask)
    if full_bleed:
        md.rectangle([0, 0, s, s], fill=255)
    else:
        inset = round(s * 0.06) if rounded else 0
        radius = round(s * 0.2237) if rounded else 0
        md.rounded_rectangle([inset, inset, s - inset, s - inset], radius=radius, fill=255)
    canvas.paste(bg, (0, 0), mask)

    d = ImageDraw.Draw(canvas)
    cx = cy = s / 2
    # Äußerer Ring (5 Stunden), innerer Ring (Woche)
    rings = [
        (0.30, 0.062, TEAL, 0.72),
        (0.19, 0.062, INDIGO, 0.45),
    ]
    for radius_f, width_f, color, fraction in rings:
        r = s * radius_f
        w = round(s * width_f)
        box = [cx - r, cy - r, cx + r, cy + r]
        track = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        ImageDraw.Draw(track).arc(box, 0, 360, fill=(255, 255, 255, 40), width=w)
        canvas.alpha_composite(track)
        d = ImageDraw.Draw(canvas)
        start = -90
        end = start + 360 * fraction
        d.arc(box, start, end, fill=color + (255,), width=w)
        # runde Enden
        import math
        for ang in (start, end):
            a = math.radians(ang)
            px = cx + (r - w / 2) * math.cos(a)
            py = cy + (r - w / 2) * math.sin(a)
            d.ellipse([px - w / 2, py - w / 2, px + w / 2, py + w / 2], fill=color + (255,))
    # Mittelpunkt
    dot = s * 0.045
    d.ellipse([cx - dot, cy - dot, cx + dot, cy + dot], fill=(255, 255, 255, 235))
    return canvas.resize((size, size), Image.LANCZOS)


def main():
    apple = ROOT / "apple" / "Shared" / "Assets.xcassets" / "AppIcon.appiconset"
    apple.mkdir(parents=True, exist_ok=True)
    # iOS: randloses Quadrat (iOS rundet selbst ab)
    render(1024, full_bleed=True).convert("RGB").save(apple / "AppIcon-iOS-1024.png")
    # macOS: abgerundet mit Rand nach Apple-Raster
    mac_sizes = [16, 32, 64, 128, 256, 512, 1024]
    for sz in mac_sizes:
        render(sz).save(apple / f"AppIcon-mac-{sz}.png")

    win = ROOT / "windows" / "src" / "LimitGlance.App" / "Assets"
    win.mkdir(parents=True, exist_ok=True)
    big = render(256)
    big.save(win / "LimitGlance-256.png")
    big.save(win / "LimitGlance.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])

    docs = ROOT / "docs" / "images"
    docs.mkdir(parents=True, exist_ok=True)
    render(256).save(docs / "icon.png")
    print("Symbole erzeugt.")


if __name__ == "__main__":
    main()
