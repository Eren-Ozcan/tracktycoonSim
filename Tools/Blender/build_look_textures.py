"""Draws the ground textures and the shine masks that LowPolyLook lays over the low-poly set.

python Tools/Blender/build_look_textures.py Assets/_Project/Art/LowPoly/LookTextures Tools/Blender/build_lowpoly_set.py

Run it again after a colour was added to the palette. Needs Pillow; the same input always gives the same pictures.
"""
import math, os, random, re, sys
from PIL import Image, ImageDraw
out, palette_script = sys.argv[1], sys.argv[2]
SIZE, SS = 2048, 2
os.makedirs(out, exist_ok=True)


def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
def shade(c, f): return tuple(max(0, min(255, round(v * f))) for v in c)


def facets(draw, dice, cells, color_at, size):
    """Jittered triangles that repeat at the edges of the texture."""
    step = size / cells
    jitter = {(i, j): (dice.uniform(-.36, .36), dice.uniform(-.36, .36)) for i in range(cells) for j in range(cells)}
    def point(i, j):
        dx, dy = jitter[i % cells, j % cells]
        return ((i + dx) * step, (j + dy) * step)
    tone = {}
    for i in range(-1, cells + 1):
        for j in range(-1, cells + 1):
            a, b, c, d = point(i, j), point(i + 1, j), point(i + 1, j + 1), point(i, j + 1)
            for k, tri in enumerate(((a, b, c), (a, c, d))):
                key = (i % cells, j % cells, k)
                middle = (sum(p[0] for p in tri) / 3 % size, sum(p[1] for p in tri) / 3 % size)
                if key not in tone:
                    tone[key] = color_at(middle, dice)
                draw.polygon(tri, fill=tone[key])


def save(image, name): image.resize((SIZE, SIZE), Image.LANCZOS).save(f"{out}/{name}.png")


BIG = SIZE * SS
METRE = BIG / 16
CELL = BIG / 4   # 4 m, four cells in a tile of 16 m


def lawn():
    dice = random.Random(3)
    image = Image.new("RGB", (BIG, BIG)); draw = ImageDraw.Draw(image)
    tones = (rgb("6FA35A"), rgb("639650"))
    own = {(i, j): dice.uniform(.985, 1.015) for i in range(4) for j in range(4)}
    for i in range(4):
        for j in range(4):
            draw.rectangle([i * CELL, j * CELL, (i + 1) * CELL, (j + 1) * CELL], fill=shade(tones[(i + j) % 2], own[i, j]))
    # Short clippings, flat triangles a hand wide.
    for _ in range(1500):
        x, y = dice.uniform(0, BIG), dice.uniform(0, BIG)
        base = tones[(int(x // CELL) + int(y // CELL)) % 2]
        color = shade(base, dice.choice((.93, .955, 1.05, 1.08)))
        angle, length, width = dice.uniform(0, 6.3), dice.uniform(.09, .22) * METRE, dice.uniform(.025, .05) * METRE
        ux, uy = math.cos(angle), math.sin(angle)
        for ox in (-BIG, 0, BIG):
            for oy in (-BIG, 0, BIG):
                if -METRE < x + ox < BIG + METRE and -METRE < y + oy < BIG + METRE:
                    cx, cy = x + ox, y + oy
                    draw.polygon([(cx - uy * width, cy + ux * width), (cx + uy * width, cy - ux * width), (cx + ux * length, cy + uy * length)], fill=color)
    save(image, "Lawn")


def rough():
    dice = random.Random(5)
    image = Image.new("RGB", (BIG, BIG)); draw = ImageDraw.Draw(image)
    tones = [rgb(h) for h in ("7FA862", "78A15C", "86AE68", "729B58", "8FAE68")]
    facets(draw, dice, 14, lambda p, d: d.choice(tones), BIG)
    save(image, "Rough")


def dirt():
    dice = random.Random(9)
    image = Image.new("RGB", (BIG, BIG)); draw = ImageDraw.Draw(image)
    tones = [rgb(h) for h in ("AE9270", "A88C6A", "B49877", "A18564", "B79E7E")]
    facets(draw, dice, 13, lambda p, d: d.choice(tones), BIG)
    stones = [rgb(h) for h in ("C9BBA4", "93826C", "D3C8B4", "857562")]
    for _ in range(2600):
        x, y, r = dice.uniform(0, BIG), dice.uniform(0, BIG), dice.uniform(.018, .06) * METRE
        n, turn, color = dice.choice((4, 5, 6)), dice.uniform(0, 6), dice.choice(stones)
        for ox in (-BIG, 0, BIG):
            for oy in (-BIG, 0, BIG):
                if -r <= x + ox <= BIG + r and -r <= y + oy <= BIG + r:
                    draw.polygon([(x + ox + math.cos(turn + k * 6.283 / n) * r, y + oy + math.sin(turn + k * 6.283 / n) * r * .8) for k in range(n)], fill=color)
    save(image, "Dirt")


def concrete():
    dice = random.Random(12)
    image = Image.new("RGB", (BIG, BIG)); draw = ImageDraw.Draw(image)
    base, joint = rgb("B4B1A8"), rgb("8F8C86")
    for i in range(4):
        for j in range(4):
            tone = shade(base, dice.uniform(.94, 1.03))
            x, y = i * CELL, j * CELL
            draw.rectangle([x, y, x + CELL, y + CELL], fill=tone)
            for _ in range(2):
                cx, cy, r = x + dice.uniform(.25, .75) * CELL, y + dice.uniform(.25, .75) * CELL, dice.uniform(.08, .2) * CELL
                draw.polygon([(cx + math.cos(k) * r * dice.uniform(.6, 1.1), cy + math.sin(k) * r * dice.uniform(.6, 1.1)) for k in range(6)], fill=shade(tone, dice.choice((.955, 1.03))))
            if dice.random() < .5:
                px, py, heading = x + .02 * CELL, y + dice.uniform(.2, .8) * CELL, dice.uniform(-.5, .5)
                line = [(px, py)]
                for _ in range(6):
                    heading += dice.uniform(-.6, .6)
                    px += math.cos(heading) * .11 * CELL; py += math.sin(heading) * .11 * CELL
                    line.append((min(px, x + CELL * .97), min(max(py, y + .03 * CELL), y + CELL * .97)))
                draw.line(line, fill=shade(tone, .8), width=int(.018 * METRE))
    half = .025 * METRE
    for k in range(5):
        draw.rectangle([k * CELL - half, 0, k * CELL + half, BIG], fill=joint)
        draw.rectangle([0, k * CELL - half, BIG, k * CELL + half], fill=joint)
    save(image, "Concrete")


def masks():
    """Red: metallic, alpha: smoothness, one swatch for each colour of the palette."""
    source = open(palette_script, encoding="utf-8").read()
    names = re.findall(r'"(\w+)": "[0-9a-f]{6}"', source[source.index("PALETTE = {"):source.index("NAMES =")])
    groups = {"paint": ["paint", "visor"], "glass": ["glass"], "steel": ["rim", "steel"], "painted": ["yellow", "orange", "blue", "blue_dark", "red", "steel_dark", "black", "green", "cream"],
              "asphalt": ["asphalt", "asphalt_light", "line"], "kerb": ["kerb_red", "kerb_white"], "tyre": ["tyre", "seat"], "wood": ["wood", "wood_dark", "board"],
              "sign": ["sign_blue", "sign_cream", "sign_board"]}
    looks = {
        "Matte": {"other": .1},
        "Satin": {"paint": .7, "glass": .85, "steel": .6, "painted": .45, "asphalt": .35, "kerb": .4, "tyre": .25, "wood": .1, "other": .05},
        "Gloss": {"paint": .92, "glass": .95, "steel": .85, "painted": .78, "asphalt": .55, "kerb": .7, "tyre": .5, "wood": .45, "other": .1},
    }
    for letter, look in looks.items():
        image = Image.new("RGBA", (32, 32), (0, 0, 0, 0)); draw = ImageDraw.Draw(image)
        for index, name in enumerate(names):
            group = next((g for g, members in groups.items() if name in members), "other")
            metal = .5 if group == "steel" and letter != "Matte" else 0
            x, y = index % 8 * 4, 28 - index // 8 * 4
            draw.rectangle([x, y, x + 3, y + 3], fill=(round(metal * 255), 0, 0, round((.05 if group == "sign" else look.get(group, look["other"])) * 255)))
        image.save(f"{out}/Shine{letter}.png")


for draw_one in (lawn, rough, dirt, concrete, masks):
    draw_one()
