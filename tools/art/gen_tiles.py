"""Generate dungeon tiles, props, lighting textures, app icon (native 2x / 64px art)."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa

OUTLINE = (14, 10, 22, 255)


# ------------------------------------------------------------------ palette

FLOOR_BASE = C("#34323f")
FLOOR_LT = C("#434153")
FLOOR_DK = C("#272531")
FLOOR_HI = C("#56546c")
GROUT = C("#15131d")
GROUT_L = C("#211f2c")
MOSS = C("#3d5a3a")
MOSS_L = C("#5c8450")
MOSS_D = C("#263a27")
BLOOD = C("#5e181c")
BLOOD_D = C("#3d0f13")
BLOOD_L = C("#7a2024")


def shade(c, f, a=None):
    return (max(0, min(255, int(c[0] * f))), max(0, min(255, int(c[1] * f))),
            max(0, min(255, int(c[2] * f))), c[3] if a is None else a)


def mixc(a, b, t):
    return (int(a[0] + (b[0] - a[0]) * t), int(a[1] + (b[1] - a[1]) * t),
            int(a[2] + (b[2] - a[2]) * t), int(a[3] + (b[3] - a[3]) * t))


# ------------------------------------------------------------------ floor (64x64 cells)

def _stone_body(cv, x0, y0, x1, y1, rng, base, lt, dk, hi, bevel=2):
    """Detailed stone slab: noisy fill, subtle streaks, 2px bevel + 1px inner highlight, chips."""
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            col = base
            r = rng.random()
            # soft directional light: upper-left slightly brighter
            g = 1.0 + 0.055 * ((x0 - x) / max(1, x1 - x0)) * 0.6 + 0.055 * ((y0 - y) / max(1, y1 - y0)) * 0.6
            col = shade(base, g)
            if r < 0.035:
                col = mixc(col, dk, 0.55)
            elif r < 0.062:
                col = mixc(col, lt, 0.5)
            elif r < 0.07:
                col = mixc(col, hi, 0.55)
            cv.put(x, y, col)
    # hairline grain streaks (1px)
    for _ in range(max(2, (x1 - x0) * (y1 - y0) // 420)):
        sx = rng.randint(x0 + 2, max(x0 + 2, x1 - 7))
        sy = rng.randint(y0 + 3, max(y0 + 3, y1 - 3))
        ln = rng.randint(3, 9)
        horiz = rng.random() < 0.6
        for k in range(ln):
            px = sx + (k if horiz else rng.choice((0, 0, 1)))
            py = sy + (rng.choice((0, 0, 1)) if horiz else k)
            if x0 + 1 <= px <= x1 - 1 and y0 + 1 <= py <= y1 - 1:
                cv.put(px, py, mixc(base, dk, 0.45))
                if rng.random() < 0.45 and py + 1 <= y1 - 1:
                    cv.put(px, py + 1, mixc(base, lt, 0.4))
    # bevels
    if x1 - x0 > 4 and y1 - y0 > 4:
        cv.hline(x0 + 1, x1 - 1, y0, lt)
        cv.hline(x0 + 1, x1 - 1, y0 + 1, mixc(base, lt, 0.65))
        cv.vline(x0, y0 + 1, y1 - 1, lt)
        cv.vline(x0 + 1, y0 + 2, y1 - 2, mixc(base, lt, 0.6))
        cv.hline(x0 + 1, x1 - 1, y1, dk)
        cv.hline(x0 + 1, x1 - 1, y1 - 1, mixc(base, dk, 0.6))
        cv.vline(x1, y0 + 1, y1 - 1, dk)
        cv.vline(x1 - 1, y0 + 2, y1 - 2, mixc(base, dk, 0.55))
        cv.put(x0, y0, hi)
        cv.put(x0 + 1, y0, hi)
        cv.put(x0, y0 + 1, mixc(hi, lt, 0.4))
    # chipped corners / edge nicks
    for _ in range(rng.randint(0, 2)):
        if rng.random() < 0.5:
            cx = rng.choice((x0, x1))
            cy = rng.choice((y0, y1))
        else:
            cx = rng.randint(x0 + 2, max(x0 + 2, x1 - 2))
            cy = rng.choice((y0, y1))
        for k in range(rng.randint(1, 3)):
            cv.put(cx + rng.randint(-2, 2), cy + rng.randint(-1, 1), dk)


def floor_tile(seed, layout, extra=None):
    rng = random.Random(seed)
    cv = Canvas(64, 64)
    cv.rect(0, 0, 63, 63, GROUT)

    if layout == "2x2":
        xs, ys = [0, 32, 64], [0, 32, 64]
    elif layout == "3x3":
        xs, ys = [0, 21, 43, 64], [0, 21, 43, 64]
    elif layout == "2x1":
        xs, ys = [0, 32, 64], [0, 64]
    elif layout == "1x2":
        xs, ys = [0, 64], [0, 32, 64]
    else:  # slab
        xs, ys = [0, 64], [0, 64]

    # grout highlight pixels along joints (finer depth)
    for jx in xs[1:-1]:
        for y in range(64):
            if rng.random() < 0.25:
                cv.put(jx - 1, y, GROUT_L)
    for jy in ys[1:-1]:
        for x in range(64):
            if rng.random() < 0.25:
                cv.put(x, jy - 1, GROUT_L)

    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            x0, x1 = xs[i] + 2, xs[i + 1] - 2
            y0, y1 = ys[j] + 2, ys[j + 1] - 2
            if x1 - x0 < 2:
                x0 = xs[i] + 1
                x1 = x0 + 1
            if y1 - y0 < 2:
                y0 = ys[j] + 1
                y1 = y0 + 1
            _stone_body(cv, x0, y0, x1, y1, rng, FLOOR_BASE, FLOOR_LT, FLOOR_DK, FLOOR_HI)

    if extra == "cracks":
        x, y = rng.randint(6, 26), rng.randint(5, 22)
        ang = rng.choice((0.35, 0.8, 1.2))
        for _ in range(rng.randint(26, 42)):
            if 2 <= x <= 61 and 2 <= y <= 61:
                cv.put(x, y, (22, 19, 30, 255))
                cv.put(x, y + 1, (52, 49, 66, 255)) if rng.random() < 0.6 else None
                if rng.random() < 0.18:
                    # side branch
                    bx, by = x, y
                    for _ in range(rng.randint(2, 5)):
                        bx += rng.choice((-1, 0, 1))
                        by += rng.choice((-1, 0, 1))
                        if 2 <= bx <= 61 and 2 <= by <= 61:
                            cv.put(bx, by, (22, 19, 30, 255))
                ang += rng.uniform(-0.35, 0.35)
                ang = max(0.1, min(1.5, ang))
                x += int(round(math.cos(ang) * 1.3)) + rng.choice((-1, 0, 0, 1))
                y += int(round(math.sin(ang) * 1.3))
    elif extra == "moss":
        cx, cy = rng.choice((12, 50)), rng.choice((13, 49))
        for _ in range(260):
            x = cx + rng.randint(-14, 14)
            y = cy + rng.randint(-11, 11)
            d = (x - cx) ** 2 / 1.15 + (y - cy) ** 2
            if 1 <= x <= 62 and 1 <= y <= 62 and d < rng.randint(28, 105):
                col = rng.choice((MOSS, MOSS, MOSS_D, MOSS_L))
                cv.put(x, y, col)
                if col == MOSS_L and rng.random() < 0.35:
                    cv.put(x, y - 1, mixc(MOSS_L, (200, 230, 160, 255), 0.35))
    elif extra == "blood":
        cx, cy = rng.randint(20, 44), rng.randint(20, 44)
        for _ in range(360):
            x = cx + rng.randint(-18, 18)
            y = cy + rng.randint(-14, 14)
            d = (x - cx) ** 2 / 1.5 + (y - cy) ** 2
            if 0 <= x <= 63 and 0 <= y <= 63:
                if d < 40:
                    cv.put(x, y, rng.choice((BLOOD, BLOOD, BLOOD_D, BLOOD_L)))
                elif d < 140 and rng.random() < 0.16:
                    cv.put(x, y, BLOOD_D)
        # droplets
        for _ in range(10):
            a = rng.random() * math.tau
            rr = rng.uniform(20, 34)
            dx, dy = int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr)
            if 2 <= dx <= 60 and 2 <= dy <= 60:
                cv.put(dx, dy, BLOOD)
                cv.put(dx + 1, dy, BLOOD_D)
    elif extra == "pebbles":
        for _ in range(12):
            x, y = rng.randint(5, 55), rng.randint(5, 55)
            w, h = rng.randint(1, 3), rng.randint(1, 2)
            cv.ell(x, y, w, h, rng.choice((FLOOR_LT, mixc(FLOOR_LT, FLOOR_HI, 0.4), FLOOR_DK)))
            cv.put(x - 1, y - 1, FLOOR_HI)
            cv.hline(x - w + 1, x + w - 1, y + h, shade(FLOOR_DK, 0.8))
    elif extra == "moss_crack":
        for _ in range(90):
            x, y = rng.randint(3, 60), rng.randint(3, 60)
            if rng.random() < 0.5:
                cv.put(x, y, rng.choice((MOSS, MOSS_D, MOSS_L)))
        x, y = rng.randint(10, 48), 4
        for _ in range(34):
            if 2 <= x <= 61 and 3 <= y <= 61:
                cv.put(x, y, (12, 10, 16, 255))
                cv.put(x + 1, y, (46, 43, 58, 255)) if rng.random() < 0.3 else None
            x += rng.choice((-2, -1, 0, 1, 2))
            y += rng.choice((1, 1, 2))
            if y > 61:
                break
    # fine dust speckles (very sparse 1px)
    for _ in range(14):
        x, y = rng.randint(1, 62), rng.randint(1, 62)
        if cv.get(x, y)[3] > 0:
            cv.put(x, y, mixc(cv.get(x, y)[:3] + (255,), FLOOR_HI, 0.35))
    return cv


def gen_floor():
    cv = Canvas(64 * 4, 64 * 2)
    specs = [
        ("2x2", None), ("2x2", "cracks"), ("2x2", "moss"), ("3x3", None),
        ("2x2", "blood"), ("slab", "cracks"), ("2x2", "pebbles"), ("2x2", "moss_crack"),
    ]
    for i, (layout, extra) in enumerate(specs):
        t = floor_tile(100 + i * 7, layout, extra)
        cv.blit(t, (i % 4) * 64, (i // 4) * 64)
    cv.save("tiles/floor.png")


# ------------------------------------------------------------------ walls (64x64 cells, 4x4 masks)

def wall_tile(mask, seed):
    rng = random.Random(seed)
    cv = Canvas(64, 64)
    top_base = C("#22212e")
    top_lt = C("#31303f")
    top_hi = C("#3d3c4f")
    top_dk = C("#181722")
    face = C("#3b3949")
    face_lt = C("#53516a")
    face_dk = C("#2a2835")
    mortar = C("#121019")
    edge = (11, 9, 16, 255)

    # flat stone top: micro noise + clusters
    for y in range(64):
        for x in range(64):
            col = top_base
            r = rng.random()
            if r < 0.06:
                col = shade(top_base, 0.86)
            elif r < 0.1:
                col = top_lt
            elif r < 0.108:
                col = top_hi
            cv.put(x, y, col)
    # fine stone flecks / hairline streaks on top
    for _ in range(28):
        x, y = rng.randint(2, 60), rng.randint(2, 60)
        cv.put(x, y, rng.choice((top_lt, top_dk)))
    for _ in range(5):
        x, y = rng.randint(4, 48), rng.randint(4, 58)
        ln = rng.randint(4, 10)
        for k in range(ln):
            if 1 <= x + k <= 62:
                cv.put(x + k, y, mixc(top_base, top_dk, 0.55))
                cv.put(x + k, y + 1, mixc(top_base, top_lt, 0.45))

    N = bool(mask & 1)
    E = bool(mask & 2)
    S = bool(mask & 4)
    W = bool(mask & 8)

    # front face when the south neighbour is floor
    if not S:
        fy = 22
        cv.rect(0, fy, 63, 63, face)
        # 3 rows of bricks (fine 2px mortar joints)
        rows = [(fy, 13), (fy + 14, 14), (fy + 29, 13)]
        for ri, (by, bh) in enumerate(rows):
            cv.hline(0, 62, by, shade(face_lt, 1.12))
            cv.hline(0, 62, by + 1, face_lt)
            # brick variations: subtle per-brick tint
            joints = ([0, 16, 32, 48, 64] if ri % 2 == 0 else [0, 10, 26, 42, 56, 64])
            for k in range(len(joints) - 1):
                bx0, bx1 = joints[k] + 1, joints[k + 1] - 2
                if bx1 < bx0:
                    bx1 = bx0
                tint = rng.uniform(0.93, 1.08)
                for y in range(by + 2, min(63, by + bh - 1)):
                    for x in range(bx0, bx1 + 1):
                        col = shade(face if (x + y) % 2 == 0 else face, tint)
                        if rng.random() < 0.04:
                            col = shade(col, 0.88)
                        elif rng.random() < 0.03:
                            col = mixc(col, face_lt, 0.5)
                        cv.put(x, y, col)
                # brick edge highlights and shadows (1px)
                cv.hline(bx0, bx1, by + 2, mixc(face_lt, face, 0.35))
                cv.vline(bx0, by + 2, min(63, by + bh - 2), mixc(face_lt, face, 0.3))
                cv.vline(bx1, by + 3, min(63, by + bh - 2), face_dk)
                if rng.random() < 0.35:
                    sx = rng.randint(bx0 + 2, max(bx0 + 2, bx1 - 3))
                    cv.line(sx, by + 3, min(bx1 - 1, sx + rng.randint(2, 6)), by + rng.randint(4, max(4, bh - 4)),
                            face_dk, 1)
            for jx in joints[1:-1]:
                cv.vline(jx - 1, by, min(63, by + bh - 1), mortar)
                cv.vline(jx, by, min(63, by + bh - 1), mortar)
                if rng.random() < 0.5:
                    cv.put(jx, by + rng.randint(3, max(3, bh - 3)), mixc(mortar, face_lt, 0.4))
        # top rim of the face: crisp 2px bright lip + dark underside
        cv.hline(0, 63, fy, shade(face_lt, 1.25))
        cv.hline(0, 63, fy + 1, face_lt)
        cv.hline(0, 63, fy + 2, mixc(face_dk, mortar, 0.4))
        # bottom edge
        cv.hline(0, 63, 63, edge)
        cv.hline(0, 63, 62, mortar)
        # moss patches on the face
        if rng.random() < 0.5:
            mx = rng.randint(5, 50)
            for _ in range(rng.randint(20, 46)):
                x = mx + rng.randint(-7, 7)
                y = fy + rng.randint(0, 12)
                if 0 <= x <= 63 and fy <= y <= 63:
                    col = rng.choice((MOSS, MOSS_D, MOSS, MOSS_L))
                    cv.put(x, y, col)
                    if col == MOSS_L and rng.random() < 0.3:
                        cv.put(x, y - 1, mixc(MOSS_L, (190, 220, 150, 255), 0.4))
        # low cracks
        if rng.random() < 0.45:
            cx, cy = rng.randint(6, 56), rng.randint(fy + 4, 56)
            for _ in range(rng.randint(5, 12)):
                if 1 <= cx <= 62 and 1 <= cy <= 62:
                    cv.put(cx, cy, mixc(face_dk, mortar, 0.5))
                cx += rng.choice((-1, 0, 1))
                cy += rng.choice((1, 1, 1, 0))
    else:
        # flat top: subtler stone slab seams with 1px highlight beside seam
        for _ in range(2):
            sy = rng.choice((rng.randint(10, 22), rng.randint(40, 54)))
            cv.hline(1, 62, sy, top_dk)
            cv.hline(1, 62, sy + 1, mixc(top_base, top_lt, 0.55))
        if rng.random() < 0.7:
            sx = rng.choice((rng.randint(12, 26), rng.randint(38, 52)))
            cv.vline(sx, 2, 61, top_dk)
            cv.vline(sx + 1, 2, 61, mixc(top_base, top_lt, 0.5))

    # north rim (2px lip + inner shadow)
    if not N:
        cv.hline(0, 63, 0, C("#5a5872"))
        cv.hline(0, 63, 1, C("#4a485d"))
        cv.hline(0, 63, 2, mixc(top_base, top_dk, 0.45))
        cv.hline(0, 63, 3, top_dk)
    # west / east rims
    if not W:
        cv.vline(0, 0, 63, edge)
        cv.vline(1, 0, 63, mixc(top_dk, edge, 0.4))
        cv.vline(2, 2, 62, top_dk)
    if not E:
        cv.vline(63, 0, 63, edge)
        cv.vline(62, 0, 63, mixc(top_dk, edge, 0.4))
        cv.vline(61, 2, 62, top_dk)
    # corner highlights
    if not N and not W:
        cv.put(0, 0, edge); cv.put(1, 0, C("#757392")); cv.put(2, 0, C("#6a6884"))
        cv.put(0, 1, C("#5d5b76")); cv.put(0, 2, C("#4a485c"))
    if not N and not E:
        cv.put(63, 0, edge); cv.put(62, 0, C("#757392")); cv.put(61, 0, C("#6a6884"))
        cv.put(63, 1, C("#5d5b76")); cv.put(63, 2, C("#4a485c"))
    return cv


def gen_walls():
    cv = Canvas(64 * 4, 64 * 4)
    for mask in range(16):
        t = wall_tile(mask, 500 + mask * 3)
        cv.blit(t, (mask % 4) * 64, (mask // 4) * 64)
    cv.save("tiles/wall.png")


# ------------------------------------------------------------------ decor (64x64 x 4)

def gen_decor():
    cv = Canvas(64 * 4, 64)

    # 0: bones
    c = Canvas(64, 64)
    rng = random.Random(5)
    bone = C("#b0a892"); bone_l = C("#e2dbc2"); bone_d = C("#6a6454"); bone_s = C("#918a78")
    # ground shadow
    c.ell(30, 46, 24, 7, (10, 8, 14, 90))
    # three long bones + knobs
    for (x, y, dx, dy, ln) in ((10, 24, 0.95, 0.35, 22), (18, 40, 0.9, -0.42, 20), (8, 48, 1.0, 0.05, 18)):
        for k in range(ln):
            px, py = int(x + dx * k), int(y + dy * k)
            c.put(px, py, bone)
            c.put(px, py + 1, bone_s)
            c.put(px, py + 2, bone_d)
            if k in (2, ln - 4):
                c.put(px, py, bone_l)
        # knob ends
        for ex, ey in ((x, y), (x + dx * (ln - 1), y + dy * (ln - 1))):
            c.ell(ex, ey, 2.4, 2.0, bone)
            c.put(int(ex) - 1, int(ey) - 1, bone_l)
            c.put(int(ex), int(ey) + 2, bone_d)
    # small skull-ish piece
    c.ell(46, 22, 6.5, 5.6, bone)
    c.rect(43, 26, 49, 30, bone_s)
    c.ell(43.6, 21, 1.8, 2.0, (36, 32, 44, 255))
    c.ell(48.6, 21, 1.8, 2.0, (36, 32, 44, 255))
    c.put(45, 19, bone_l); c.put(46, 19, bone_l)
    c.hline(45, 47, 26, bone_d)
    c.put(45, 28, bone_d); c.put(47, 28, bone_d)
    # crumbs
    for _ in range(18):
        x, y = rng.randint(4, 60), rng.randint(6, 58)
        c.put(x, y, rng.choice((bone, bone_d, bone_s)))
    c.outline(OUTLINE)
    cv.blit(c, 0, 0)

    # 1: rubble
    c = Canvas(64, 64)
    rng = random.Random(7)
    c.ell(32, 46, 24, 9, (10, 8, 14, 85))
    for _ in range(18):
        x, y = rng.randint(10, 50), rng.randint(16, 50)
        w, h = rng.randint(4, 10), rng.randint(3, 7)
        basec = rng.choice((C("#434153"), C("#4e4c60"), C("#3a3848"), C("#57556b")))
        c.rect(x, y, x + w, y + h, basec)
        c.hline(x + 1, x + w - 1, y, shade(basec, 1.25))
        c.vline(x, y + 1, y + h - 1, shade(basec, 1.15))
        c.hline(x, x + w - 1, y + h, shade(basec, 0.62))
        c.vline(x + w, y + 1, y + h, shade(basec, 0.68))
        c.put(x + 1, y + 1, mixc(basec, (200, 200, 220, 255), 0.35))
        if rng.random() < 0.4:
            c.hline(x + 2, x + w - 2, y + h // 2, shade(basec, 0.8))
    for _ in range(14):
        x, y = rng.randint(8, 56), rng.randint(24, 56)
        c.put(x, y, rng.choice((C("#5c5a70"), C("#2a2835"), C("#434153"))))
    c.outline(OUTLINE)
    cv.blit(c, 64, 0)

    # 2: blood splat
    c = Canvas(64, 64)
    rng = random.Random(11)
    # coherent splat body with ragged edge (denser core, thinned rim)
    for y in range(2, 62):
        for x in range(2, 62):
            ang = math.atan2(y - 32, x - 32)
            wob = 1.0 + 0.16 * math.sin(ang * 3 + 1.2) + 0.1 * math.sin(ang * 5 + 0.4)
            d = math.hypot((x - 32) / 25.0, (y - 32) / 20.0) / wob
            if d >= 1.0:
                continue
            p = min(1.0, (1.12 - d) * 2.4)
            if rng.random() > p:
                continue
            if d < 0.42:
                col = rng.choice((C("#651a1e"), C("#5e181c"), C("#521419"), C("#6e1a1e")))
            elif d < 0.78:
                col = rng.choice((C("#5e181c"), C("#4a1116"), C("#521419")))
            else:
                col = rng.choice((C("#421014"), C("#3d0f13")))
            c.put(x, y, col)
    # satellite droplets
    for _ in range(34):
        a = rng.random() * math.tau
        rr = rng.uniform(0.85, 1.28)
        x, y = int(32 + math.cos(a) * rr * 25), int(32 + math.sin(a) * rr * 20)
        if 3 <= x <= 60 and 3 <= y <= 60:
            r2 = rng.randint(0, 1)
            c.put(x, y, C("#5e181c"))
            if r2:
                c.put(x + 1, y, C("#421014"))
            if rng.random() < 0.4:
                c.put(x, y + 1, C("#3d0f13"))
    # glossy highlights
    for _ in range(26):
        a = rng.random() * math.tau
        rr = rng.uniform(0.08, 0.6)
        x, y = int(32 + math.cos(a) * rr * 24), int(32 + math.sin(a) * rr * 19)
        if 3 <= x <= 59 and 3 <= y <= 59 and c.get(x, y)[3] > 0:
            c.put(x, y, C("#7a2024"))
            c.put(x + 1, y, C("#6a1b1f"))
    cv.blit(c, 128, 0)

    # 3: moss patch
    c = Canvas(64, 64)
    rng = random.Random(13)
    # clumpy moss: density follows a noise field so it reads as patches, not noise
    for y in range(2, 62):
        for x in range(2, 62):
            ang = math.atan2(y - 32, x - 32)
            wob = 1.0 + 0.15 * math.sin(ang * 4 + 0.7)
            d = math.hypot((x - 32) / 24.0, (y - 32) / 20.0) / wob
            if d >= 1.0:
                continue
            field = 0.5 + 0.5 * math.sin(x * 0.55 + math.sin(y * 0.4) * 1.6) * math.cos(y * 0.5 - x * 0.18)
            p = (1.0 - d) ** 0.8 * field * 1.75
            if rng.random() > p:
                continue
            col = rng.choice((MOSS, MOSS, MOSS_D, C("#4a6c44"), MOSS_L if field > 0.62 else MOSS_D))
            c.put(x, y, col)
            if field > 0.72 and rng.random() < 0.16:
                c.put(x, y - 1, mixc(MOSS_L, (196, 230, 160, 255), 0.4))
    for _ in range(30):
        x, y = 32 + rng.randint(-21, 21), 32 + rng.randint(-17, 17)
        if 2 <= x <= 61 and 2 <= y <= 61 and c.get(x, y)[3] > 0:
            c.put(x, y, C("#7aa868"))
    cv.blit(c, 192, 0)
    cv.save("tiles/decor.png")


# ------------------------------------------------------------------ stairs (64x64)

def gen_stairs():
    cv = Canvas(64, 64)
    stone = C("#4a4859"); stone_l = C("#6a6884"); stone_d = C("#2a2835"); darkc = (8, 6, 12, 255)
    # outer frame
    cv.rect(2, 4, 61, 63, stone)
    cv.rect(3, 5, 60, 62, shade(stone, 1.05))
    cv.rect_outline(2, 4, 61, 63, stone_l)
    cv.hline(3, 60, 5, shade(stone_l, 1.15))
    cv.hline(3, 60, 6, stone_d)
    cv.hline(2, 61, 63, (6, 4, 10, 255))
    cv.vline(62, 5, 62, shade(stone_d, 0.85))
    # 5 descending steps with crisp 2px edges
    for i in range(5):
        inset = 5 + i * 5
        y0 = 8 + i * 8
        shade_f = 1.0 - i * 0.2
        col = (int(stone[0] * shade_f), int(stone[1] * shade_f), int(stone[2] * shade_f), 255)
        col_l = (int(stone_l[0] * shade_f), int(stone_l[1] * shade_f), int(stone_l[2] * shade_f), 255)
        cv.rect(inset, y0, 63 - inset, y0 + 6, col)
        cv.hline(inset, 63 - inset, y0, col_l)
        cv.hline(inset, 63 - inset, y0 + 1, mixc(col_l, col, 0.4))
        cv.hline(inset, 63 - inset, y0 + 6, (min(255, int(darkc[0] * 1.5)), darkc[1], darkc[2], 255))
        cv.vline(inset, y0 + 1, y0 + 5, mixc(col, col_l, 0.5))
        cv.vline(63 - inset, y0 + 1, y0 + 6, shade(col, 0.55))
        # fine step texture
        rng = random.Random(80 + i)
        for _ in range(8):
            sx, sy = rng.randint(inset + 2, max(inset + 2, 61 - inset)), rng.randint(y0 + 2, y0 + 5)
            cv.put(sx, sy, rng.choice((shade(col, 0.86), mixc(col, col_l, 0.5))))
    # dark pit
    cv.rect(25, 40, 38, 55, darkc)
    cv.rect(27, 43, 36, 53, (4, 3, 7, 255))
    # warm ember glow at the bottom (finer pixels)
    glow = [("#ff9a3c", (29, 44)), ("#ffd45a", (31, 46)), ("#b8400e", (32, 42)), ("#fff6c8", (30, 45)),
            ("#ff8a2c", (33, 47)), ("#ffb040", (28, 48)), ("#ffe066", (34, 44)), ("#8a2c08", (31, 50)),
            ("#ffd45a", (32, 52)), ("#c85a14", (35, 50))]
    for hx, (px, py) in glow:
        cv.put(px, py, C(hx))
    # moss on frame
    rng = random.Random(22)
    for _ in range(26):
        x = rng.choice((rng.randint(3, 12), rng.randint(51, 60)))
        y = rng.randint(6, 60)
        cv.put(x, y, rng.choice((MOSS, MOSS_D, MOSS_L)))
    # hairline cracks on stone
    for (x, y, n) in ((10, 12, 7), (52, 40, 8), (14, 54, 5)):
        for k in range(n):
            cv.put(x + k, y + (k // 2), shade(stone_d, 0.6))
    cv.outline(OUTLINE)
    cv.save("tiles/stairs.png")


# ------------------------------------------------------------------ brazier (32x64 per frame x4 -> 128x64)

def gen_brazier():
    cv = Canvas(32 * 4, 64)
    iron = C("#454357"); iron_l = C("#6a6884"); iron_d = C("#262432"); iron_m = C("#34323f")
    for f in range(4):
        c = Canvas(32, 64)
        # ground shadow
        c.ell(16, 59, 11, 3.2, (8, 6, 12, 95))
        # stand: foot + stem + bowl (with 1px highlights)
        c.rect(11, 50, 20, 57, iron_d)
        c.hline(11, 20, 50, iron_m)
        c.hline(9, 22, 57, iron_d)
        c.rect(8, 56, 23, 59, iron_m)
        c.hline(8, 23, 56, iron_l)
        c.hline(8, 23, 59, (12, 10, 18, 255))
        c.put(9, 57, iron_l); c.put(22, 57, iron_d)
        c.rect(13, 42, 18, 50, iron_m)
        c.vline(13, 42, 50, iron_l)
        c.vline(18, 42, 50, iron_d)
        c.vline(15, 43, 49, mixc(iron_m, iron_l, 0.35))
        # bowl
        c.rect(6, 36, 25, 43, iron)
        c.hline(6, 25, 36, iron_l)
        c.hline(7, 24, 37, mixc(iron_l, iron_m, 0.5))
        c.hline(6, 25, 43, iron_d)
        c.vline(6, 37, 42, mixc(iron, iron_l, 0.6))
        c.vline(25, 37, 43, iron_d)
        c.put(8, 38, iron_l); c.put(23, 38, iron_d)
        # embers bed
        c.rect(8, 34, 23, 36, C("#7a2606"))
        c.hline(9, 22, 34, C("#b8400e"))
        c.put(11, 35, C("#ff8a2c")); c.put(18, 35, C("#ffb020")); c.put(15, 34, C("#ff9a3c"))
        # flames (layered, finer tongues)
        rng = random.Random(40 + f)
        cols = [C("#a8340c"), C("#f06a10"), C("#ff9a28"), C("#ffc44a"), C("#ffe38a"), C("#fff8d8")]
        base_y = 35
        heights = [22, 19, 15, 11, 7, 3]
        for k, col in enumerate(cols):
            h = heights[k] + rng.randint(-2, 2)
            maxw = max(1, 5 - k) + (1 if k == 0 else 0)
            for y in range(base_y - h, base_y):
                t = (y - (base_y - h)) / float(max(1, h))
                shape = math.sin(math.pi * (0.12 + 0.78 * t))
                half = maxw * shape
                wob = math.sin((y + f * 4) * 0.45 + k * 1.7) * (1.0 if k < 3 else 0.35)
                x0 = int(round(15.5 + wob - half))
                x1 = int(round(15.5 + wob + half))
                c.hline(x0, x1, y, col)
        # detached flame tongues
        for _ in range(6):
            tx, ty = 16 + rng.randint(-8, 8), rng.randint(8, 24)
            col = rng.choice((C("#ff9a28"), C("#ffc44a"), C("#ff6a10"), C("#ffe38a")))
            c.put(tx, ty, col)
            if rng.random() < 0.4:
                c.put(tx, ty - 1, col)
        # sparks
        for _ in range(5):
            sx, sy = 16 + rng.randint(-10, 10), rng.randint(2, 18)
            c.put(sx, sy, C("#ffd45a") if rng.random() < 0.5 else C("#fff6c8"))
        c.outline(OUTLINE)
        cv.blit(c, f * 32, 0)
    cv.save("props/brazier.png")


# ------------------------------------------------------------------ chest (48x48 per frame x2)

def gen_chest():
    cv = Canvas(48 * 2, 48)
    wood = C("#6b4a2e"); wood_l = C("#906a44"); wood_hi = C("#b08a5e"); wood_d = C("#3f2a1a")
    metal = C("#9a8a5a"); metal_l = C("#d8c47a"); metal_hi = C("#f4e6a8"); metal_d = C("#5c5030")
    for f in range(2):
        c = Canvas(48, 48)
        c.ell(24, 44, 20, 4, (8, 6, 10, 90))
        if f == 0:
            # closed chest: wood body with planks
            c.rect(6, 22, 41, 43, wood)
            c.rect(6, 15, 41, 22, wood_l)
            for y in range(17, 42, 6):
                c.hline(8, 39, y, wood_d if y > 22 else shade(wood_l, 0.8))
                c.hline(8, 39, y + 1, mixc(wood, wood_l, 0.35) if y > 22 else wood_l)
            for x in range(10, 40, 7):
                c.vline(x, 24, 42, mixc(wood, wood_d, 0.4))
            # lid curved top
            c.rect(6, 15, 41, 21, wood_l)
            c.hline(7, 40, 15, wood_hi)
            c.hline(7, 40, 16, wood_l)
            c.hline(6, 41, 22, wood_d)
            c.hline(6, 41, 23, (24, 15, 10, 255))
            # metal bands with rivets
            for bx in (13, 30):
                c.rect(bx, 15, bx + 4, 42, metal)
                c.vline(bx, 15, 42, metal_l)
                c.vline(bx + 1, 15, 42, metal_l)
                c.vline(bx + 4, 15, 42, metal_d)
                c.hline(bx, bx + 4, 15, metal_hi)
                for ry in (19, 26, 33, 39):
                    c.put(bx + 2, ry, metal_hi)
                    c.put(bx + 2, ry + 1, metal_d)
            c.hline(6, 41, 30, wood_d)
            c.hline(6, 41, 31, mixc(wood, wood_d, 0.5))
            # corners
            c.vline(6, 22, 43, wood_d); c.vline(41, 22, 43, wood_d)
            c.hline(6, 41, 43, wood_d)
            # lock
            c.rect(21, 24, 27, 31, metal_l)
            c.vline(21, 24, 31, metal_hi); c.vline(27, 25, 31, metal_d)
            c.hline(21, 27, 24, metal_hi); c.hline(21, 27, 31, metal_d)
            c.rect(23, 27, 25, 30, (28, 20, 12, 255))
            c.put(24, 28, metal_hi)
        else:
            # open chest: body, dark interior, flipped lid, gold glints
            c.rect(6, 27, 41, 43, wood)
            c.hline(6, 41, 43, wood_d)
            c.vline(6, 27, 43, wood_d); c.vline(41, 27, 43, wood_d)
            for y in (33, 39):
                c.hline(8, 39, y, mixc(wood, wood_d, 0.45))
            c.rect(8, 27, 39, 32, (18, 14, 26, 255))
            c.hline(8, 39, 27, (44, 36, 58, 255))
            for bx in (13, 30):
                c.rect(bx, 27, bx + 4, 42, metal)
                c.vline(bx, 27, 42, metal_l); c.vline(bx + 4, 27, 42, metal_d)
                c.put(bx + 2, 36, metal_hi); c.put(bx + 2, 39, metal_d)
            # opened lid leaning back
            c.rect(8, 8, 39, 18, wood_l)
            c.hline(8, 39, 8, wood_hi)
            c.hline(8, 39, 9, wood_l)
            c.hline(8, 39, 18, wood_d)
            c.hline(8, 39, 17, mixc(wood, wood_l, 0.3))
            c.vline(8, 9, 17, wood_d); c.vline(39, 9, 17, wood_d)
            for y in (12, 15):
                c.hline(10, 37, y, mixc(wood_l, wood_d, 0.35))
            for bx in (13, 30):
                c.rect(bx, 8, bx + 4, 18, metal)
                c.vline(bx, 8, 18, metal_l); c.vline(bx + 4, 8, 18, metal_d)
                c.hline(bx, bx + 4, 8, metal_hi)
                c.put(bx + 2, 12, metal_hi); c.put(bx + 2, 15, metal_d)
            # gold pile glimmers
            for (gx, gy, gc) in ((11, 30, "#ffe066"), (15, 31, "#ffd45a"), (20, 30, "#fff6c8"),
                                 (24, 31, "#ffe066"), (29, 30, "#ffd45a"), (33, 31, "#fff6c8"),
                                 (17, 29, "#ffb020"), (27, 29, "#ffb020"), (36, 30, "#ffe066")):
                c.put(gx, gy, C(gc))
                c.put(gx, gy + 1, C("#c88a20"))
        c.outline(OUTLINE)
        cv.blit(c, f * 48, 0)
    cv.save("props/chest.png")


# ------------------------------------------------------------------ altar (64x64)

def gen_altar():
    cv = Canvas(64, 64)
    stone = C("#4a4859"); stone_l = C("#6c6a86"); stone_hi = C("#8a88a4")
    stone_d = C("#2a2835"); stone_dd = C("#1a1824"); dark = C("#100e18")
    # ground shadow
    cv.ell(32, 61, 24, 3.2, (8, 6, 12, 95))
    # base (two tiers)
    cv.rect(10, 50, 53, 61, stone_d)
    cv.rect(12, 52, 51, 60, stone)
    cv.hline(12, 51, 52, stone_l)
    cv.hline(12, 51, 60, stone_dd)
    cv.vline(12, 53, 59, stone_l)
    cv.vline(51, 53, 60, stone_d)
    cv.hline(10, 53, 50, shade(stone_d, 1.35))
    cv.hline(10, 53, 61, (6, 4, 10, 255))
    cv.put(14, 54, stone_hi); cv.put(15, 54, stone_hi)
    # shaft with beveled edges + cracks
    cv.rect(18, 34, 45, 49, stone)
    cv.vline(18, 34, 49, stone_l); cv.vline(19, 35, 48, mixc(stone_l, stone, 0.5))
    cv.vline(45, 34, 49, stone_d); cv.vline(44, 35, 48, mixc(stone_d, stone, 0.4))
    cv.vline(21, 37, 47, mixc(stone, stone_l, 0.35))
    cv.hline(18, 45, 49, stone_d)
    cv.hline(19, 44, 48, mixc(stone, stone_d, 0.45))
    # engraved runes with warm glow halo
    rng = random.Random(63)
    rune_pos = [(26, 38), (32, 42), (36, 38), (30, 46), (34, 46), (30, 38), (34, 42), (40, 44), (24, 44)]
    for (rx, ry) in rune_pos:
        cv.put(rx, ry, C("#ffd45a"))
        cv.put(rx, ry + 1, C("#c8801e"))
        if rng.random() < 0.5:
            cv.put(rx + 1, ry, C("#ffe88a"))
    for (gx, gy) in ((29, 39), (33, 43), (31, 45), (27, 41)):
        cv.put(gx, gy, C("#5a3c1e"))
    cv.put(32, 40, C("#fff6c8")); cv.put(32, 44, C("#ff9a3c"))
    # bowl
    cv.rect(12, 24, 51, 34, stone)
    cv.hline(12, 51, 24, stone_hi)
    cv.hline(12, 51, 25, stone_l)
    cv.hline(12, 51, 34, stone_d)
    cv.hline(13, 50, 33, mixc(stone, stone_d, 0.5))
    cv.vline(12, 25, 33, stone_l); cv.vline(13, 26, 32, mixc(stone_l, stone, 0.4))
    cv.vline(51, 25, 34, stone_d); cv.vline(50, 26, 33, mixc(stone_d, stone, 0.45))
    cv.put(15, 26, stone_hi); cv.put(48, 27, stone_d)
    # bowl interior embers
    cv.rect(16, 24, 47, 27, C("#6e2206"))
    cv.rect(19, 23, 44, 26, C("#b8400e"))
    cv.rect(22, 22, 41, 25, C("#f07818"))
    cv.hline(25, 38, 22, C("#ff9a2c"))
    cv.hline(27, 36, 21, C("#ffc048"))
    # layered flame
    flames = [(32, 26, 16, 5, "#a8340c"), (32, 26, 13, 4, "#f06a10"), (32, 26, 10, 3, "#ff9a28"),
              (32, 26, 7, 2, "#ffc44a"), (32, 26, 4, 1.4, "#ffe38a"), (32, 25, 2, 0.8, "#fff8d8")]
    for (fx, fy, hh, hw, hx) in flames:
        col = C(hx)
        for dy in range(hh):
            t = dy / float(max(1, hh - 1))
            half = hw * (1.0 - t) ** 0.85 * math.sin(math.pi * (0.16 + 0.72 * (1 - t)))
            wob = math.sin(dy * 0.7 + fseed(63)) * (0.6 if t < 0.6 else 0.9)
            y = fy - dy
            cv.hline(int(round(fx + wob - half)), int(round(fx + wob + half)), y, col)
    # glowing embers + sparks around the flame
    rng = random.Random(64)
    for _ in range(16):
        ex, ey = 32 + rng.randint(-13, 13), rng.randint(4, 22)
        cv.put(ex, ey, rng.choice((C("#ffb040"), C("#ffd45a"), C("#ff8a2c"), C("#fff6c8"))))
    cv.outline(OUTLINE)
    cv.save("props/altar.png")


def fseed(_):
    return 0.0


# ------------------------------------------------------------------ light (unchanged) / icon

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
    hood = C("#39496b"); hood_l = C("#566d96"); hood_d = C("#232d46")
    for y in range(7, 26):
        half = 6 if y > 9 else (4 if y == 8 else 2)
        cv.hline(16 - half, 16 + half, y, hood)
    cv.hline(13, 18, 6, hood)
    cv.vline(9, 10, 24, hood_l); cv.vline(10, 9, 25, hood_l)
    cv.vline(22, 10, 24, hood_d); cv.vline(21, 9, 25, hood_d)
    cv.rect(12, 11, 19, 21, (12, 9, 18, 255))
    cv.rect(13, 15, 15, 16, C("#ffb020")); cv.rect(16, 15, 18, 16, C("#ffb020"))
    cv.put(13, 15, C("#fff6c8")); cv.put(18, 15, C("#fff6c8"))
    cv.put(6, 27, C("#ff9a3c")); cv.put(25, 6, C("#ffd45a")); cv.put(24, 27, C("#b8400e"))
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
    from PIL import Image
    for rel, name, sc in (("tiles/floor.png", "tiles_floor.png", 2), ("tiles/wall.png", "tiles_wall.png", 2),
                          ("tiles/decor.png", "tiles_decor.png", 2), ("tiles/stairs.png", "tiles_stairs.png", 3),
                          ("props/brazier.png", "props_brazier.png", 3), ("props/chest.png", "props_chest.png", 3),
                          ("props/altar.png", "props_altar.png", 3)):
        save_preview(Image.open(os.path.join(ART, rel)), name, sc)


if __name__ == "__main__":
    main()
