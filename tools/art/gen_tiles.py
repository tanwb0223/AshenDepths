"""Generate dungeon tiles, props, lighting textures, app icon."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa

OUTLINE = (14, 10, 22, 255)


# ------------------------------------------------------------------ floor

FLOOR_BASE = C("#34323f")
FLOOR_LT = C("#434153")
FLOOR_DK = C("#272531")
FLOOR_HI = C("#4e4c60")
GROUT = C("#1a1823")
MOSS = C("#3d5a3a")
MOSS_L = C("#557a4a")
MOSS_D = C("#263a27")
BLOOD = C("#5e181c")
BLOOD_D = C("#3d0f13")


def floor_tile(seed, layout, extra=None):
    rng = random.Random(seed)
    cv = Canvas(32, 32)
    cv.rect(0, 0, 31, 31, GROUT)

    if layout == "2x2":
        xs, ys = [0, 16, 32], [0, 16, 32]
    elif layout == "3x3":
        xs, ys = [0, 11, 22, 32], [0, 11, 22, 32]
    elif layout == "2x1":
        xs, ys = [0, 16, 32], [0, 32]
    elif layout == "1x2":
        xs, ys = [0, 32], [0, 16, 32]
    else:  # slab
        xs, ys = [0, 32], [0, 32]

    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            x0, x1 = xs[i] + 1, xs[i + 1] - 1
            y0, y1 = ys[j] + 1, ys[j + 1] - 1
            if x1 < x0:
                x1 = x0
            if y1 < y0:
                y1 = y0
            # stone body with noise
            for y in range(y0, y1 + 1):
                for x in range(x0, x1 + 1):
                    r = rng.random()
                    col = FLOOR_BASE
                    if r < 0.06:
                        col = dark(FLOOR_BASE, 0.9)
                    elif r < 0.11:
                        col = light(FLOOR_BASE, 1.08)
                    cv.put(x, y, col)
            # bevel
            cv.hline(x0 + 1, x1 - 1, y0, FLOOR_LT)
            cv.vline(x0, y0 + 1, y1 - 1, FLOOR_LT)
            cv.hline(x0 + 1, x1 - 1, y1, FLOOR_DK)
            cv.vline(x1, y0 + 1, y1 - 1, FLOOR_DK)
            # corner highlight
            cv.put(x0, y0, FLOOR_HI)

    if extra == "cracks":
        x, y = rng.randint(4, 10), rng.randint(3, 9)
        for _ in range(rng.randint(14, 24)):
            cv.put(x, y, GROUT)
            if rng.random() < 0.5:
                cv.put(x + 1, y, FLOOR_DK)
            x += rng.choice((1, 1, 1, 0, -1))
            y += rng.choice((0, 1, 1))
            if not (2 <= x <= 29 and 2 <= y <= 29):
                break
    elif extra == "moss":
        cx, cy = rng.choice((6, 25)), rng.choice((7, 24))
        for _ in range(70):
            x = cx + rng.randint(-6, 6)
            y = cy + rng.randint(-5, 5)
            if 1 <= x <= 30 and 1 <= y <= 30 and (x - cx) ** 2 + (y - cy) ** 2 < rng.randint(14, 40):
                cv.put(x, y, rng.choice((MOSS, MOSS, MOSS_L, MOSS_D)))
    elif extra == "blood":
        cx, cy = rng.randint(10, 22), rng.randint(10, 22)
        for _ in range(90):
            x = cx + rng.randint(-9, 9)
            y = cy + rng.randint(-7, 7)
            if 0 <= x <= 31 and 0 <= y <= 31:
                d = (x - cx) ** 2 + (y - cy) ** 2
                if d < 24:
                    cv.put(x, y, rng.choice((BLOOD, BLOOD, BLOOD_D)))
                elif d < 70 and rng.random() < 0.12:
                    cv.put(x, y, BLOOD_D)
    elif extra == "pebbles":
        for _ in range(14):
            x, y = rng.randint(2, 28), rng.randint(2, 28)
            cv.put(x, y, FLOOR_LT)
            cv.put(x + 1, y, FLOOR_HI)
            cv.put(x, y + 1, FLOOR_DK)
    elif extra == "moss_crack":
        for _ in range(40):
            x, y = rng.randint(2, 29), rng.randint(2, 29)
            if rng.random() < 0.5:
                cv.put(x, y, rng.choice((MOSS, MOSS_D)))
        x, y = rng.randint(6, 24), 2
        for _ in range(18):
            cv.put(x, y, GROUT)
            x += rng.choice((-1, 0, 1))
            y += 1
            if y > 29:
                break
    return cv


def gen_floor():
    cv = Canvas(32 * 4, 32 * 2)
    specs = [
        ("2x2", None), ("2x2", "cracks"), ("2x2", "moss"), ("3x3", None),
        ("2x2", "blood"), ("slab", "cracks"), ("2x2", "pebbles"), ("2x2", "moss_crack"),
    ]
    for i, (layout, extra) in enumerate(specs):
        t = floor_tile(100 + i * 7, layout, extra)
        cv.blit(t, (i % 4) * 32, (i // 4) * 32)
    cv.save("tiles/floor.png")


# ------------------------------------------------------------------ walls

def wall_tile(mask, seed):
    rng = random.Random(seed)
    cv = Canvas(32, 32)
    top_base = C("#22212e")
    top_lt = C("#2f2e3f")
    top_dk = C("#181722")
    face = C("#3b3949")
    face_lt = C("#4d4b5f")
    face_dk = C("#2a2835")
    mortar = C("#16151f")
    edge = (11, 9, 16, 255)

    for y in range(32):
        for x in range(32):
            r = rng.random()
            col = top_base
            if r < 0.07:
                col = dark(top_base, 0.88)
            elif r < 0.12:
                col = top_lt
            cv.put(x, y, col)

    N = bool(mask & 1)
    E = bool(mask & 2)
    S = bool(mask & 4)
    W = bool(mask & 8)

    # front face when the south neighbour is floor
    if not S:
        fy = 11
        cv.rect(0, fy, 31, 31, face)
        # 2 rows of bricks
        rows = [(fy, 10), (fy + 10, 11)]
        for ri, (by, bh) in enumerate(rows):
            cv.hline(0, 31, by, light(face_lt, 1.1))
            cv.hline(0, 31, by + 1, face_lt)
            cv.hline(0, 31, by + bh - 1, mortar)
            cv.hline(0, 31, by + bh, mortar) if by + bh <= 31 else None
            # per-brick shading + mortar joints
            joints = [0, 8, 16, 24, 32] if ri == 0 else [0, 12, 20, 32]
            for k in range(len(joints) - 1):
                bx0, bx1 = joints[k], joints[k + 1] - 1
                cv.rect(bx0, by + 2, bx0, by + bh - 2, face_lt if ri == 0 else face)
                cv.vline(bx0, by + 2, by + bh - 2, face_lt)
                if rng.random() < 0.5:
                    cv.vline(rng.randint(bx0 + 2, bx1 - 1), by + 3, by + bh - 3, face_dk)
                if rng.random() < 0.4:
                    cv.put(rng.randint(bx0 + 1, bx1 - 1), by + 2, face_dk)
            for jx in joints[:-1]:
                cv.vline(jx, by, by + bh - 1, mortar)
        # top rim of the face
        cv.hline(0, 31, fy, light(face_lt, 1.2))
        cv.hline(0, 31, 31, edge)
        # occasional moss on the face
        if rng.random() < 0.45:
            mx = rng.randint(2, 26)
            for _ in range(rng.randint(8, 20)):
                x = mx + rng.randint(-3, 3)
                y = fy + rng.randint(0, 5)
                if 0 <= x <= 31 and fy <= y <= 31:
                    cv.put(x, y, rng.choice((MOSS, MOSS_D)))
    else:
        # flat top: subtle stone slab seams
        if rng.random() < 0.7:
            cv.hline(0, 31, 15 + rng.randint(-2, 2), top_dk)
        if rng.random() < 0.5:
            cv.vline(rng.randint(8, 24), 0, 31, top_dk)

    # north rim
    if not N:
        cv.hline(0, 31, 0, C("#514f66"))
        cv.hline(0, 31, 1, C("#3a3849"))
        cv.hline(0, 31, 2, top_dk)
    # side edges
    if not W:
        cv.vline(0, 0, 31, edge)
        cv.vline(1, 2, 31, top_dk)
    if not E:
        cv.vline(31, 0, 31, edge)
        cv.vline(30, 2, 31, top_dk)
    # corner highlights
    if not N and not W:
        cv.put(0, 0, edge)
        cv.put(1, 0, C("#6a6884"))
        cv.put(0, 1, C("#4a485c"))
    if not N and not E:
        cv.put(31, 0, edge)
        cv.put(30, 0, C("#6a6884"))
    return cv


def gen_walls():
    cv = Canvas(32 * 4, 32 * 4)
    for mask in range(16):
        t = wall_tile(mask, 500 + mask * 3)
        cv.blit(t, (mask % 4) * 32, (mask // 4) * 32)
    cv.save("tiles/wall.png")


# ------------------------------------------------------------------ decor

def gen_decor():
    cv = Canvas(32 * 4, 32)
    # 0: bones
    c = Canvas(32, 32)
    bone = C("#9a927c"); bone_l = C("#b6ae96"); bone_d = C("#6a6454")
    for (x, y, dx, dy) in ((8, 12, 1, 0.4), (16, 20, 0.9, -0.4), (10, 24, 1, 0)):
        for k in range(10):
            c.put(int(x + dx * k), int(y + dy * k), bone)
            c.put(int(x + dx * k), int(y + dy * k) + 1, bone_d)
        c.put(int(x), int(y), bone_l); c.put(int(x + dx * 9), int(y + dy * 9), bone_l)
    c.ell(22, 12, 3, 3, bone); c.rect(20, 14, 23, 15, bone_d)
    c.put(21, 12, (36, 32, 44, 255)); c.put(23, 12, (36, 32, 44, 255))
    c.outline(OUTLINE)
    cv.blit(c, 0, 0)

    # 1: rubble
    c = Canvas(32, 32)
    rng = random.Random(7)
    for _ in range(12):
        x, y = rng.randint(6, 24), rng.randint(8, 26)
        w, h = rng.randint(2, 5), rng.randint(2, 4)
        c.rect(x, y, x + w, y + h, rng.choice((C("#434153"), C("#4e4c60"), C("#3a3848"))))
        c.hline(x, x + w, y, C("#5c5a70")); c.hline(x, x + w, y + h, C("#252330"))
    c.outline(OUTLINE)
    cv.blit(c, 32, 0)

    # 2: blood splat
    c = Canvas(32, 32)
    rng = random.Random(11)
    for _ in range(160):
        x, y = 16 + rng.randint(-11, 11), 16 + rng.randint(-9, 9)
        d = (x - 16) ** 2 / 1.4 + (y - 16) ** 2
        if d < rng.randint(20, 70) and 1 <= x <= 30 and 1 <= y <= 30:
            c.put(x, y, rng.choice((C("#5e181c"), C("#5e181c"), C("#421014"), C("#7a2024"))))
    cv.blit(c, 64, 0)

    # 3: moss patch
    c = Canvas(32, 32)
    rng = random.Random(13)
    for _ in range(110):
        x, y = 16 + rng.randint(-10, 10), 16 + rng.randint(-9, 9)
        if (x - 16) ** 2 + (y - 16) ** 2 < rng.randint(16, 75) and 1 <= x <= 30 and 1 <= y <= 30:
            c.put(x, y, rng.choice((MOSS, MOSS_L, MOSS_D)))
    cv.blit(c, 96, 0)
    cv.save("tiles/decor.png")


# ------------------------------------------------------------------ stairs / props

def gen_stairs():
    cv = Canvas(32, 32)
    stone = C("#4a4859"); stone_l = C("#63617a"); stone_d = C("#2a2835"); darkc = (8, 6, 12, 255)
    # outer frame
    cv.rect(1, 2, 30, 31, stone)
    cv.rect_outline(1, 2, 30, 31, stone_l)
    cv.hline(2, 29, 3, stone_d)
    cv.vline(30, 3, 31, stone_d)
    # descending steps
    for i in range(4):
        inset = 3 + i * 3
        y0 = 4 + i * 4
        shade = 1.0 - i * 0.26
        col = (int(stone[0] * shade), int(stone[1] * shade), int(stone[2] * shade), 255)
        col_l = (int(stone_l[0] * shade), int(stone_l[1] * shade), int(stone_l[2] * shade), 255)
        cv.rect(inset, y0, 31 - inset, y0 + 3, col)
        cv.hline(inset, 31 - inset, y0, col_l)
        cv.hline(inset, 31 - inset, y0 + 3, darkc)
    # dark pit
    cv.rect(14, 20, 17, 25, darkc)
    # warm embers glow at the bottom
    cv.put(15, 22, C("#ff9a3c")); cv.put(16, 23, C("#ffd45a")); cv.put(16, 21, C("#b8400e"))
    # moss on frame
    cv.put(2, 6, MOSS); cv.put(3, 7, MOSS_D); cv.put(28, 27, MOSS); cv.put(29, 26, MOSS_L)
    cv.outline(OUTLINE)
    cv.save("tiles/stairs.png")


def gen_brazier():
    cv = Canvas(16 * 4, 32)
    for f in range(4):
        c = Canvas(16, 32)
        # stand
        iron = C("#3e3c4e"); iron_l = C("#5c5a70"); iron_d = C("#252330")
        c.rect(6, 24, 9, 31, iron_d)
        c.rect(4, 31, 11, 31, iron)
        c.rect(3, 20, 12, 23, iron)
        c.hline(3, 12, 20, iron_l)
        c.hline(4, 11, 23, iron_d)
        c.put(4, 21, iron_l)
        # flames
        rng = random.Random(40 + f)
        cx = 8
        flame_cols = [C("#b8400e"), C("#ff6a00"), C("#ffb020"), C("#ffe066"), C("#fff6c8")]
        heights = [11, 9, 7, 5, 3]
        for k, col in enumerate(flame_cols):
            h = heights[k] + rng.randint(-1, 1)
            w = 4 - k if k < 3 else (2 if k == 3 else 1)
            for y in range(20 - h, 20):
                t = (y - (20 - h)) / float(h)
                ww = max(1, int(round(w * (0.35 + 0.65 * (1 - abs(t - 0.55) * 2)))))
                wob = int(round(math.sin((y + f * 3) * 0.8 + k) * (1 if k < 2 else 0.4)))
                c.hline(cx - ww // 2 + wob, cx + (ww - 1) // 2 + wob, y, col)
        # sparks
        for _ in range(3):
            c.put(cx + rng.randint(-5, 5), rng.randint(2, 10), C("#ffb020") if rng.random() < 0.5 else C("#ffe066"))
        c.outline(OUTLINE)
        cv.blit(c, f * 16, 0)
    cv.save("props/brazier.png")


def gen_chest():
    cv = Canvas(24 * 2, 24)
    wood = C("#6b4a2e"); wood_l = C("#8f6a44"); wood_d = C("#3f2a1a")
    metal = C("#9a8a5a"); metal_l = C("#d8c47a"); metal_d = C("#5c5030")
    for f in range(2):
        c = Canvas(24, 24)
        if f == 0:
            # closed chest
            c.rect(3, 11, 20, 21, wood)
            c.rect(3, 8, 20, 11, wood_l)
            c.hline(4, 19, 8, light(wood_l, 1.2))
            c.hline(3, 20, 11, wood_d)
            c.hline(3, 20, 21, wood_d)
            c.rect(3, 12, 4, 21, wood_d)
            # metal bands
            c.rect(6, 8, 7, 21, metal)
            c.rect(16, 8, 17, 21, metal)
            c.vline(6, 8, 21, metal_l); c.vline(16, 8, 21, metal_l)
            # lock
            c.rect(10, 12, 13, 15, metal_l)
            c.put(11, 14, C("#2a2018")); c.put(12, 14, C("#2a2018"))
        else:
            # open chest
            c.rect(3, 14, 20, 21, wood)
            c.rect(4, 14, 19, 16, C("#14101a"))
            c.hline(3, 20, 21, wood_d)
            c.rect(3, 14, 4, 21, wood_d)
            # lid flipped back
            c.rect(4, 5, 19, 9, wood_l)
            c.hline(4, 19, 5, light(wood_l, 1.2))
            c.hline(4, 19, 9, wood_d)
            c.rect(6, 5, 7, 9, metal); c.rect(16, 5, 17, 9, metal)
            # gold glint inside
            c.put(9, 16, C("#ffe066")); c.put(12, 17, C("#ffd45a")); c.put(15, 16, C("#ffe066"))
            c.put(11, 16, C("#ffd45a")); c.put(13, 16, C("#fff6c8"))
        c.outline(OUTLINE)
        cv.blit(c, f * 24, 0)
    cv.save("props/chest.png")


def gen_altar():
    cv = Canvas(32, 32)
    stone = C("#4a4859"); stone_l = C("#6a6884"); stone_d = C("#2a2835"); dark = C("#14111c")
    # base
    cv.rect(5, 25, 26, 31, stone_d)
    cv.hline(5, 26, 25, stone_l); cv.hline(5, 26, 31, dark)
    cv.vline(5, 25, 31, stone_l); cv.vline(26, 25, 31, dark)
    # shaft
    cv.rect(9, 17, 22, 24, stone)
    cv.vline(9, 17, 24, stone_l); cv.vline(10, 17, 24, stone_l)
    cv.vline(22, 17, 24, stone_d); cv.vline(21, 18, 24, stone_d)
    cv.hline(9, 22, 24, stone_d)
    # glowing runes on the shaft
    for (rx, ry) in ((13, 19), (16, 21), (18, 19), (15, 23), (17, 23), (15, 19), (17, 21)):
        cv.put(rx, ry, C("#ffd45a"))
    cv.put(16, 20, C("#fff6c8")); cv.put(16, 22, C("#ff9a3c"))
    # bowl
    cv.rect(6, 12, 25, 17, stone)
    cv.hline(6, 25, 12, stone_l)
    cv.hline(6, 25, 17, stone_d)
    cv.vline(6, 12, 17, stone_l); cv.vline(25, 12, 17, stone_d)
    # embers and flame
    cv.rect(8, 12, 23, 13, C("#b8400e"))
    cv.rect(10, 11, 21, 13, C("#ff8a2c"))
    cv.rect(12, 10, 19, 12, C("#ffb040"))
    cv.rect(14, 9, 17, 11, C("#ffe066"))
    cv.rect(15, 8, 16, 9, C("#fff6c8"))
    cv.put(12, 7, C("#ffb040")); cv.put(16, 6, C("#ffe066")); cv.put(19, 7, C("#ff8a2c")); cv.put(15, 5, C("#ffb040"))
    cv.put(9, 5, C("#ffd45a")); cv.put(22, 6, C("#ff9a3c")); cv.put(24, 9, C("#ffd45a"))
    cv.outline(OUTLINE)
    cv.save("props/altar.png")


def gen_light():
    n = 256
    img = np.zeros((n, n, 4), dtype=np.uint8)
    for y in range(n):
        for x in range(n):
            d = math.hypot(x - 127.5, y - 127.5) / 127.5
            a = max(0.0, 1.0 - d)
            a = a * a * (3 - 2 * a)
            a = a ** 1.4
            img[y, x] = (255, 255, 255, int(a * 255))
    Canvas.from_array = None
    from PIL import Image as _I
    path = os.path.join(ART, "fx", "light.png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    _I.fromarray(img, "RGBA").save(path)


def gen_icon():
    cv = Canvas(32, 32)
    bg = C("#14121d"); bg2 = C("#1e1b2c"); gold = C("#c99a2e"); gold_l = C("#f2d16b"); gold_d = C("#7a5a1a")
    cv.rect(0, 0, 31, 31, bg)
    cv.rect(1, 1, 30, 30, bg2)
    cv.rect_outline(1, 1, 30, 30, gold)
    cv.hline(2, 29, 2, gold_l)
    cv.hline(2, 29, 29, gold_d)
    cv.vline(2, 2, 29, gold_l); cv.vline(29, 2, 29, gold_d)
    # hood silhouette
    hood = C("#39496b"); hood_l = C("#566d96"); hood_d = C("#232d46")
    for y in range(7, 26):
        half = 6 if y > 9 else (4 if y == 8 else 2)
        cv.hline(16 - half, 16 + half, y, hood)
    cv.hline(13, 18, 6, hood)
    cv.vline(9, 10, 24, hood_l); cv.vline(10, 9, 25, hood_l)
    cv.vline(22, 10, 24, hood_d); cv.vline(21, 9, 25, hood_d)
    # face
    cv.rect(12, 11, 19, 21, (12, 9, 18, 255))
    # eyes
    cv.rect(13, 15, 15, 16, C("#ffb020")); cv.rect(16, 15, 18, 16, C("#ffb020"))
    cv.put(13, 15, C("#fff6c8")); cv.put(18, 15, C("#fff6c8"))
    # embers
    cv.put(6, 27, C("#ff9a3c")); cv.put(25, 6, C("#ffd45a")); cv.put(24, 27, C("#b8400e"))
    big = cv.copy()
    # scale 4x
    out = Canvas(128, 128)
    for y in range(32):
        for x in range(32):
            col = cv.get(x, y)
            out.rect(x * 4, y * 4, x * 4 + 3, y * 4 + 3, col)
    out.save("ui/icon.png")


def main():
    gen_floor()
    gen_walls()
    gen_decor()
    gen_stairs()
    gen_brazier()
    gen_chest()
    gen_altar()
    gen_light()
    gen_icon()
    # previews
    fl = Canvas(32 * 4, 32 * 2)
    from PIL import Image
    fimg = Image.open(os.path.join(ART, "tiles/floor.png"))
    wimg = Image.open(os.path.join(ART, "tiles/wall.png"))
    save_preview(fimg, "tiles_floor.png", 3)
    save_preview(wimg, "tiles_wall.png", 3)


if __name__ == "__main__":
    main()
