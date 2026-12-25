"""Generate VFX sprites (slashes, fireballs, explosions, hits, element novas, projectiles).

All combat FX are authored at 2x resolution with fine 1-2px strokes so they render
roughly 1:1 against the 1280x720 window (canvas_items stretch), while keeping the
same on-screen footprint as the original 1x sheets.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa


# ---------------------------------------------------------------------------
# Shared hi-res drawing helpers
# ---------------------------------------------------------------------------

def _ease(t):
    return 1.0 - (1.0 - t) ** 2


def _ring(c, cx, cy, r, thick, rgb, a):
    """Filled soft ring (all pixels whose distance is within [r-thick, r])."""
    if r <= 0 or a <= 0:
        return
    ai = int(max(0, min(255, 255 * a)))
    ri = max(0.0, r - thick)
    for y in range(int(math.floor(cy - r)) - 1, int(math.ceil(cy + r)) + 2):
        for x in range(int(math.floor(cx - r)) - 1, int(math.ceil(cx + r)) + 2):
            d = math.hypot(x - cx, y - cy)
            if ri <= d <= r:
                c.put(x, y, (rgb[0], rgb[1], rgb[2], ai))


def _soft_disc(c, cx, cy, r, rgb, a_max, power=1.6, ry_scale=1.0):
    if r <= 0 or a_max <= 0:
        return
    for y in range(int(cy - r * ry_scale) - 1, int(cy + r * ry_scale) + 2):
        for x in range(int(cx - r) - 1, int(cx + r) + 2):
            d = math.hypot(x - cx, (y - cy) / ry_scale) / max(r, 0.01)
            if d < 1.0:
                a = int(a_max * ((1.0 - d) ** power))
                if a > 1:
                    c.put(x, y, (rgb[0], rgb[1], rgb[2], a))


def _orb(c, cx, cy, layers):
    """Concentric radial orb; layers = [(radius, rgba), ...] small -> large."""
    R = max(r for r, _ in layers)
    for y in range(int(cy - R) - 1, int(cy + R) + 2):
        for x in range(int(cx - R) - 1, int(cx + R) + 2):
            d = math.hypot(x - cx, y - cy)
            col = None
            for r, rgba in layers:
                if d <= r:
                    col = rgba
            if col is not None:
                c.put(x, y, col)


def arc_hd(c, cx, cy, r, a0, a1, cols, thickness=5.0, ry_scale=1.0, edge=True):
    """Trailing blade arc from a0..a1 degrees; finer/denser than the old 48px version."""
    if a1 <= a0:
        return
    a = a0
    while a <= a1:
        t = (a - a0) / max(0.001, (a1 - a0))
        rr = r - (1 - t) * 3.0
        th = max(1.0, 1.0 + thickness * t)
        rad = math.radians(a)
        ca, sa = math.cos(rad), math.sin(rad)
        x = cx + ca * rr
        y = cy + sa * rr * ry_scale
        col = cols[min(len(cols) - 1, int(t * len(cols)))]
        if len(col) == 3:
            col = (col[0], col[1], col[2], 255)
        steps = int(round(th))
        for k in range(steps):
            off = (k - (steps - 1) / 2.0)
            c.put(int(round(x + off * ca)), int(round(y + off * sa * ry_scale)), col)
        if edge:
            # thin bright outer rim
            c.put(int(round(x + ca * (th * 0.6))), int(round(y + sa * (th * 0.6) * ry_scale)),
                  (min(255, col[0] + 60), min(255, col[1] + 60), min(255, col[2] + 60), col[3]))
        a += 0.55


# ---------------------------------------------------------------------------
# Weapon arts (2x resolution cells)
# ---------------------------------------------------------------------------

def gen_slash():
    pal = [(105, 145, 210, 175), (165, 205, 248, 225), (222, 238, 255, 246), (255, 255, 255, 255)]
    cv = Canvas(96 * 4, 96)
    for f in range(4):
        c = Canvas(96, 96)
        p = (f + 1) / 4.0
        head = -75 + 150 * p
        tail = max(-75.0, head - 115 * (0.55 + 0.45 * p))
        arc_hd(c, 48, 48, 37, tail, head, pal, thickness=6.0)
        # inner echo arc
        arc_hd(c, 48, 48, 29, min(head, tail + 22), head - 5, [(140, 180, 230), (205, 228, 255)], thickness=2.5, edge=False)
        # bright leading tip
        hr = math.radians(head)
        tx, ty = 48 + math.cos(hr) * 37, 48 + math.sin(hr) * 37
        c.ell(tx, ty, 3.0, 3.0, (255, 255, 255, 255))
        c.ell(tx, ty, 1.4, 1.4, (255, 255, 255, 255))
        # motion flecks
        rg = random.Random(11 + f)
        for _ in range(9):
            rr = rg.uniform(22, 44)
            a = math.radians(rg.uniform(-70, head))
            c.put(int(48 + math.cos(a) * rr), int(48 + math.sin(a) * rr),
                  (222, 238, 255, rg.randint(90, 190)))
        if f == 3:
            # fading crescent residue
            arc_hd(c, 48, 48, 37, -75, head, [(150, 180, 220, 95), (185, 212, 242, 140)], thickness=2.5, edge=False)
        cv.blit(c, f * 96, 0)
    cv.save("fx/slash.png")


def gen_cleave():
    pal = [(185, 105, 45, 170), (238, 168, 78, 220), (255, 224, 148, 242), (255, 250, 230, 255)]
    cv = Canvas(128 * 4, 128)
    for f in range(4):
        c = Canvas(128, 128)
        p = (f + 1) / 4.0
        head = -82 + 164 * p
        tail = max(-82.0, head - 138 * (0.5 + 0.5 * p))
        arc_hd(c, 64, 64, 51, tail, head, pal, thickness=9.0)
        arc_hd(c, 64, 64, 40, min(head, tail + 26), head - 3, [(255, 238, 195), (255, 255, 250)], thickness=3.5, edge=False)
        # head flare
        hr = math.radians(head)
        tx, ty = 64 + math.cos(hr) * 51, 64 + math.sin(hr) * 51
        _soft_disc(c, tx, ty, 6.0, (255, 236, 180), 150, 1.7)
        c.ell(tx, ty, 2.6, 2.6, (255, 255, 255, 255))
        # embers
        rg = random.Random(37 + f)
        for _ in range(14):
            rr = rg.uniform(28, 62)
            a = math.radians(rg.uniform(-80, head))
            c.put(int(64 + math.cos(a) * rr), int(64 + math.sin(a) * rr),
                  (255, rg.randint(170, 230), rg.randint(70, 130), rg.randint(140, 230)))
        if f == 3:
            arc_hd(c, 64, 64, 51, -82, head, [(200, 130, 70, 75), (232, 172, 102, 110)], thickness=3.0, edge=False)
        cv.blit(c, f * 128, 0)
    cv.save("fx/cleave.png")


def gen_whirlwind():
    pal = [(130, 150, 190, 155), (190, 205, 230, 205), (240, 245, 255, 242), (255, 255, 255, 255)]
    cv = Canvas(128 * 6, 128)
    for f in range(6):
        c = Canvas(128, 128)
        rot = f * 60.0
        for base in (rot, rot + 180):
            head = base + 105
            arc_hd(c, 64, 64, 50, base, head, pal, thickness=7.0, ry_scale=0.82)
            arc_hd(c, 64, 64, 40, base + 22, head, [(200, 215, 240, 165), (255, 255, 255, 235)], thickness=3.0, ry_scale=0.82, edge=False)
        # faint inner swirling ring
        for a in range(0, 360, 2):
            if (a + f * 20) % 30 < 12:
                r = math.radians(a)
                x = int(round(64 + math.cos(r) * 28))
                y = int(round(64 + math.sin(r) * 22))
                c.put(x, y, (160, 175, 205, 95))
                c.put(x, y - 1, (190, 205, 228, 55))
        # wind flecks
        rg = random.Random(70 + f)
        for _ in range(10):
            a = rg.random() * math.tau
            rr = rg.uniform(18, 52)
            c.put(int(64 + math.cos(a) * rr), int(64 + math.sin(a) * rr * 0.82), (226, 236, 252, rg.randint(90, 180)))
        cv.blit(c, f * 128, 0)
    cv.save("fx/whirlwind.png")


# ---------------------------------------------------------------------------
# Projectiles (32x32 cells, 2 frames; arrow is 32x16 single frame)
# ---------------------------------------------------------------------------

def gen_fireball():
    cv = Canvas(32 * 2, 32)
    for f in range(2):
        c = Canvas(32, 32)
        cx, cy = 17 + (0.6 if f else 0.0), 16
        # outer heat halo + layered fire core
        _soft_disc(c, cx, cy, 15.5, (255, 110, 20), 90, 1.7)
        _orb(c, cx, cy, [
            (12.5, (140, 38, 8, 130)),
            (11.0, (208, 72, 10, 225)),
            (8.8, (248, 138, 26, 250)),
            (6.2, (255, 190, 64, 255)),
            (3.8, (255, 232, 150, 255)),
            (2.2, (255, 252, 226, 255)),
            (1.1, (255, 255, 255, 255)),
        ])
        # flickering flame tongues to the left / top
        off = 1 if f else 0
        for (px, py, rx, ry, col) in (
            (12 - off, 11, 5.5, 2.4, (255, 150, 40, 210)),
            (10 - off, 16, 6.5, 2.2, (248, 120, 24, 205)),
            (12 - off, 21, 5.0, 2.0, (225, 86, 16, 190)),
            (16, 7 + off * 0.4, 2.0, 3.6, (255, 196, 80, 200)),
        ):
            c.ell(px, py, rx, ry, col)
        # sparks
        rg = random.Random(210 + f)
        for _ in range(7):
            a = rg.random() * math.tau
            rr = rg.uniform(9, 15)
            c.put(int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr), (255, rg.randint(190, 240), 110, 200))
        cv.blit(c, f * 32, 0)
    cv.save("fx/fireball.png")


def gen_bolt():
    # arcane/legacy orb: violet shell with pale green core + crackles
    cv = Canvas(32 * 2, 32)
    for f in range(2):
        c = Canvas(32, 32)
        cx, cy = 16 + (0.8 if f else 0.0), 16
        _soft_disc(c, cx, cy, 14.5, (110, 60, 190), 80, 1.7)
        _orb(c, cx, cy, [
            (12.0, (48, 20, 84, 140)),
            (10.4, (92, 40, 156, 230)),
            (7.6, (138, 68, 212, 250)),
            (5.0, (188, 122, 246, 255)),
            (2.8, (196, 244, 190, 255)),
            (1.4, (244, 255, 244, 255)),
        ])
        # crackling arcs
        rg = random.Random(310 + f)
        for i in range(4):
            a0 = rg.random() * math.tau
            x0, y0 = cx + math.cos(a0) * 7, cy + math.sin(a0) * 7
            x1, y1 = cx + math.cos(a0) * 13, cy + math.sin(a0) * 13
            c.line(x0, y0, (x0 + x1) / 2 + rg.uniform(-2, 2), (y0 + y1) / 2 + rg.uniform(-2, 2),
                   (204, 150, 255, 210), 1)
            c.line((x0 + x1) / 2, (y0 + y1) / 2, x1, y1, (236, 214, 255, 220), 1)
        c.put(int(cx - 4), int(cy + 5), (224, 190, 255, 210))
        c.put(int(cx + 5), int(cy - 4), (244, 232, 255, 230))
        cv.blit(c, f * 32, 0)
    cv.save("fx/bolt.png")


def gen_arrow():
    c = Canvas(32, 16)
    wood = (150, 110, 72, 255)
    wood_l = (208, 168, 116, 255)
    steel = (208, 216, 234, 255)
    # shaft
    c.line(5, 8, 23, 8, wood, 3)
    c.line(5, 7, 23, 7, wood_l, 1)
    # arrow head
    c.poly([(22, 3), (31, 8), (22, 13), (24, 8)], steel)
    c.line(24, 8, 30, 8, (255, 255, 255, 255), 1)
    c.line(22, 3, 25, 8, (240, 244, 255, 255), 1)
    # fletching feathers
    c.line(3, 3, 8, 8, (204, 62, 54, 255), 2)
    c.line(3, 13, 8, 8, (204, 62, 54, 255), 2)
    c.line(1, 4, 6, 8, (238, 226, 214, 255), 1)
    c.line(1, 12, 6, 8, (238, 226, 214, 255), 1)
    c.put(8, 8, (60, 44, 30, 255))
    c.outline((14, 10, 22, 255))
    c.save("fx/arrow.png")


def gen_hit():
    cv = Canvas(48 * 4, 48)
    for f in range(4):
        c = Canvas(48, 48)
        cx = cy = 24
        if f == 0:
            _soft_disc(c, cx, cy, 13, (255, 238, 180), 120, 1.8)
            _soft_disc(c, cx, cy, 7.5, (255, 250, 224), 235, 1.4)
            c.ell(cx, cy, 4.0, 4.0, (255, 255, 255, 255))
            for a in range(0, 360, 45):
                rad = math.radians(a + 8)
                for rr in range(6, 14):
                    aa = int(240 - (rr - 6) * 16)
                    c.put(int(round(cx + math.cos(rad) * rr)), int(round(cy + math.sin(rad) * rr)), (255, 238, 176, aa))
        elif f == 1:
            rg = random.Random(300 + f)
            for a in range(0, 360, 30):
                rad = math.radians(a + 8)
                ln = 21 if a % 90 == 0 else 14 + rg.randint(-2, 2)
                c.line(cx + math.cos(rad) * 5, cy + math.sin(rad) * 5,
                       cx + math.cos(rad) * ln, cy + math.sin(rad) * ln, (255, 246, 202, 255), 2)
                c.line(cx + math.cos(rad) * 5, cy + math.sin(rad) * 5,
                       cx + math.cos(rad) * ln, cy + math.sin(rad) * ln, (255, 255, 240, 255), 1)
                c.put(int(round(cx + math.cos(rad) * (ln + 1))), int(round(cy + math.sin(rad) * (ln + 1))),
                      (255, 206, 118, 240))
            _soft_disc(c, cx, cy, 6.0, (255, 250, 220), 220, 1.5)
            c.ell(cx, cy, 2.2, 2.2, (255, 255, 255, 255))
        elif f == 2:
            rg = random.Random(302)
            for a in range(0, 360, 30):
                rad = math.radians(a + 8)
                rr = 15 + rg.uniform(-2, 1)
                c.put(int(round(cx + math.cos(rad) * rr)), int(round(cy + math.sin(rad) * rr)), (255, 212, 132, 215))
                c.put(int(round(cx + math.cos(rad) * (rr - 3))), int(round(cy + math.sin(rad) * (rr - 3))), (255, 240, 192, 170))
        else:
            rg = random.Random(303)
            for _ in range(11):
                a = rg.random() * math.tau
                rr = rg.uniform(7, 20)
                c.put(int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr), (255, 192, 104, 125))
        cv.blit(c, f * 48, 0)
    cv.save("fx/hit.png")


# ---------------------------------------------------------------------------
# Element novas (6 frames, 96x96 cells)
# ---------------------------------------------------------------------------

def gen_frost_nova():
    cv = Canvas(96 * 6, 96)
    for f in range(6):
        c = Canvas(96, 96)
        t = (f + 1) / 6.0
        fade = [1.0, 1.0, 0.95, 0.82, 0.6, 0.34][f]
        cx = cy = 48.0
        r = 8.0 + 36.0 * _ease(t)
        _soft_disc(c, cx, cy, r * 0.92, (120, 195, 250), int(70 * fade), 1.6)
        # thin triple-tone rim
        _ring(c, cx, cy, r, 4.0 + (1.0 - t) * 2.0, (105, 180, 245), fade * 0.8)
        _ring(c, cx, cy, r - 2.2, 2.0, (165, 225, 255), fade)
        _ring(c, cx, cy, r - 4.2, 1.0, (232, 248, 255), fade)
        # crystal shards with side barbs
        rng = random.Random(1200)
        for i in range(14):
            a = math.radians(i * (360.0 / 14.0) + f * 4 + rng.uniform(-5, 5))
            ln = r * (0.82 + 0.42 * min(1.0, t * 1.15)) * (1.0 if i % 2 == 0 else 0.7)
            ca, sa = math.cos(a), math.sin(a)
            x0, y0 = cx + ca * r * 0.45, cy + sa * r * 0.45
            x1, y1 = cx + ca * ln, cy + sa * ln
            c.line(x0, y0, x1, y1, (150, 215, 255, int(235 * fade)), 3 if i % 2 == 0 else 2)
            c.line(x0, y0, x1, y1, (238, 250, 255, int(220 * fade)), 1)
            mx, my = cx + ca * ln * 0.78, cy + sa * ln * 0.78
            for s in (-1, 1):
                ba = a + s * 0.7
                c.line(mx, my, mx + math.cos(ba) * 6, my + math.sin(ba) * 6, (200, 238, 255, int(210 * fade)), 1)
            c.put(int(round(x1)), int(round(y1)), (255, 255, 255, int(255 * fade)))
            c.put(int(round(x1 - sa)), int(round(y1 + ca)), (225, 245, 255, int(230 * fade)))
            c.put(int(round(x1 + sa)), int(round(y1 - ca)), (225, 245, 255, int(230 * fade)))
        # snowflake sparkles (plus-shaped)
        rg = random.Random(1300 + f)
        for _ in range(14 if f < 5 else 7):
            a = rg.random() * math.tau
            rr = rg.uniform(0.15, 0.95) * r
            sx, sy = int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr)
            c.put(sx, sy, (245, 253, 255, int(230 * fade)))
            if rg.random() < 0.45:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    c.put(sx + dx, sy + dy, (190, 230, 255, int(170 * fade)))
        cv.blit(c, f * 96, 0)
    cv.save("fx/frost_nova.png")


def gen_lightning():
    W = 96
    cv = Canvas(W * 6, W)

    def bolt_path(seed, x_start=48, y_end=78):
        rng = random.Random(seed)
        pts = [(x_start, 4)]
        y = 4
        x = float(x_start)
        while y < y_end:
            y += rng.randint(5, 10)
            x += rng.randint(-7, 7)
            x = max(20, min(76, x))
            pts.append((int(x), min(y, y_end)))
        pts[-1] = (int(round(x)), y_end)
        return pts

    for f in range(6):
        c = Canvas(W, W)
        fade = [0.65, 1.0, 1.0, 0.85, 0.55, 0.28][f]
        rng = random.Random(505 + (f if f < 3 else 2))
        pts = bolt_path(505 + f % 2)
        # aura, outer bolt, hot core
        for i in range(len(pts) - 1):
            c.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], (120, 140, 255, int(75 * fade)), 9)
        for i in range(len(pts) - 1):
            c.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], (255, 228, 120, int(230 * fade)), 5)
        for i in range(len(pts) - 1):
            c.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], (255, 255, 246, int(255 * fade)), 2)
        # forked branches
        for (bx, by) in pts[1:-1]:
            if rng.random() < 0.7:
                side = rng.choice((-1, 1))
                ex, ey = bx + side * rng.randint(10, 20), by + rng.randint(8, 16)
                mx, my = (bx + ex) / 2 + rng.randint(-3, 3), (by + ey) / 2 + rng.randint(-2, 2)
                c.line(bx, by, mx, my, (255, 238, 148, int(215 * fade)), 3)
                c.line(mx, my, ex, ey, (255, 238, 148, int(190 * fade)), 2)
                c.line(bx, by, mx, my, (255, 255, 238, int(220 * fade)), 1)
                c.line(mx, my, ex, ey, (255, 255, 238, int(200 * fade)), 1)
        # impact flash + expanding ground ring
        ix, iy = pts[-1]
        ir = 5.0 + 17.0 * (f / 5.0)
        if f >= 1:
            _ring(c, ix, iy, ir, 4.0, (255, 226, 120), fade * 0.9)
            _ring(c, ix, iy, ir - 2.0, 2.0, (255, 250, 220), fade)
            _ring(c, ix, iy, max(1.5, ir * 0.55), 2.0, (255, 244, 190), fade * 0.7)
        if f in (1, 2):
            _soft_disc(c, ix, iy, 13, (255, 246, 190), int(190 * fade), 1.6, ry_scale=0.62)
            _soft_disc(c, ix, iy, 6.5, (255, 255, 255), int(240 * fade), 1.3, ry_scale=0.62)
        # scattered sparks + tiny crackles
        rg = random.Random(700 + f)
        for _ in range(18 if f < 4 else 9):
            a = rg.random() * math.tau
            rr = rg.uniform(5, 32)
            c.put(int(48 + math.cos(a) * rr), int(42 + math.sin(a) * rr), (255, 240, 160, int(190 * fade)))
        cv.blit(c, f * W, 0)
    cv.save("fx/lightning.png")


def gen_arcane_nova():
    cv = Canvas(96 * 6, 96)
    for f in range(6):
        c = Canvas(96, 96)
        t = (f + 1) / 6.0
        fade = [1.0, 1.0, 0.95, 0.8, 0.58, 0.32][f]
        cx = cy = 48.0
        r = 8.0 + 37.0 * _ease(t)
        _soft_disc(c, cx, cy, r * 0.9, (170, 110, 240), int(58 * fade), 1.6)
        _ring(c, cx, cy, r, 5.0, (150, 90, 230), fade * 0.9)
        _ring(c, cx, cy, r - 2.4, 2.4, (198, 150, 255), fade)
        _ring(c, cx, cy, r - 4.6, 1.2, (245, 225, 255), fade)
        # rotating rune glyphs sitting on the rim
        for i in range(10):
            a = math.radians(i * 36 + f * 9)
            ca, sa = math.cos(a), math.sin(a)
            px0, py0 = cx + ca * (r - 11), cy + sa * (r - 11)
            px1, py1 = cx + ca * (r - 2), cy + sa * (r - 2)
            c.line(px0, py0, px1, py1, (226, 190, 255, int(240 * fade)), 2)
            # small rune tick perpendicular near the inner end
            c.put(int(round(px0 - sa * 3)), int(round(py0 + ca * 3)), (245, 226, 255, int(230 * fade)))
            c.put(int(round(px0 + sa * 3)), int(round(py0 - ca * 3)), (245, 226, 255, int(230 * fade)))
        # 4-point star core
        sr = 11.0 - abs(t - 0.42) * 12.0
        if sr > 2.0:
            for k in range(-int(sr), int(sr) + 1):
                a = int(245 * fade * (1.0 - abs(k) / (sr + 1.0) * 0.55))
                c.put(int(cx) + k, int(cy), (255, 245, 255, a))
                c.put(int(cx), int(cy) + k, (255, 245, 255, a))
            _soft_disc(c, cx, cy, max(2.0, sr * 0.5), (255, 250, 255), int(235 * fade), 1.3)
        # orbiting 4-point sparkles
        rg = random.Random(1700 + f)
        for _ in range(9):
            a = rg.random() * math.tau
            rr = rg.uniform(0.3, 0.95) * r
            sx, sy = int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr)
            c.put(sx, sy, (245, 230, 255, int(225 * fade)))
            c.put(sx + 1, sy, (210, 170, 255, int(160 * fade)))
            c.put(sx, sy + 1, (210, 170, 255, int(160 * fade)))
        cv.blit(c, f * 96, 0)
    cv.save("fx/arcane_nova.png")


def gen_poison_cloud():
    cv = Canvas(96 * 6, 96)
    for f in range(6):
        c = Canvas(96, 96)
        t = (f + 1) / 6.0
        fade = [0.9, 1.0, 1.0, 0.9, 0.72, 0.45][f]
        rng = random.Random(2100)
        cx, cy = 48.0, 52.0
        r = 14.0 + 26.0 * _ease(t)
        # bubbling puffs drifting upward
        for i in range(16):
            a = i * (math.tau / 16.0) + rng.uniform(-0.22, 0.22)
            rr = r * (0.5 + 0.45 * rng.random())
            px = cx + math.cos(a) * rr
            py = cy + math.sin(a) * rr * 0.8 - f * 2.8
            pr = 7.0 + 4.2 * math.sin(math.pi * min(1.0, t * 1.2)) + rng.uniform(-1.0, 1.6)
            _soft_disc(c, px, py, pr * 1.25, (58, 116, 44), int(105 * fade), 1.5)
            c.ell(px, py, pr, pr * 0.9, (62, 120, 46, int(120 * fade)))
            c.ell(px - 0.8, py - 1.0, pr * 0.72, pr * 0.62, (110, 180, 66, int(168 * fade)))
            c.ell(px - 1.6, py - 2.0, pr * 0.42, pr * 0.34, (176, 232, 104, int(205 * fade)))
            if rng.random() < 0.65:
                c.ell(px - 2.2, py - 2.8, 1.8, 1.4, (228, 255, 176, int(225 * fade)))
        # glossy toxic bubbles
        rg = random.Random(2200 + f)
        for _ in range(14):
            a = rg.random() * math.tau
            rr = rg.uniform(0.12, 0.88) * r
            bx, by = cx + math.cos(a) * rr, cy + math.sin(a) * rr * 0.8 - f * 2.4
            br = rg.uniform(2.6, 4.6)
            _ring(c, bx, by, br, 1.6, (206, 250, 156), fade * 0.8)
            c.put(int(round(bx - br * 0.3)), int(round(by - br * 0.4)), (244, 255, 216, int(235 * fade)))
            c.put(int(round(bx - br * 0.3)) + 1, int(round(by - br * 0.4)), (244, 255, 216, int(200 * fade)))
        # dripping droplets
        if f >= 1:
            rg2 = random.Random(2300 + f)
            for _ in range(8):
                dx = cx + rg2.randint(-27, 27)
                dy = cy + 14 + f * 3.0 + rg2.randint(0, 14)
                c.ell(dx, dy, 1.8, 2.8, (150, 220, 90, int(200 * fade)))
                c.ell(dx, dy + 2.4, 1.2, 1.6, (96, 170, 60, int(185 * fade)))
        cv.blit(c, f * 96, 0)
    cv.save("fx/poison_cloud.png")


def gen_shockwave():
    cv = Canvas(96 * 6, 96)
    for f in range(6):
        c = Canvas(96, 96)
        t = (f + 1) / 6.0
        fade = [1.0, 1.0, 0.92, 0.78, 0.55, 0.3][f]
        cx, cy = 48.0, 60.0
        r = 10.0 + 38.0 * _ease(t)
        ry = 0.52
        # flattened ground perspective rings (fine strokes)
        for y in range(96):
            for x in range(96):
                dx = (x - cx)
                dy = (y - cy) / ry
                d = math.hypot(dx, dy)
                if r - 4.6 <= d <= r:
                    c.put(x, y, (246, 232, 198, int(236 * fade)))
                elif r - 2.4 <= d < r - 0.2:
                    c.put(x, y, (255, 250, 232, int(255 * fade)))
                elif r - 8.4 <= d < r - 4.6:
                    c.put(x, y, (206, 170, 122, int(175 * fade)))
                elif d < r - 8.4 and f <= 3:
                    c.put(x, y, (120, 100, 80, int(34 * fade)))
        # second inner ring
        if f >= 1:
            r2 = r * 0.56
            for y in range(96):
                for x in range(96):
                    dx = (x - cx)
                    dy = (y - cy) / ry
                    d = math.hypot(dx, dy)
                    if r2 - 2.6 <= d <= r2:
                        c.put(x, y, (255, 246, 222, int(190 * fade)))
                    elif r2 - 4.2 <= d < r2 - 2.6:
                        c.put(x, y, (214, 188, 146, int(95 * fade)))
        # flying debris specks (2-3px)
        rg = random.Random(2600 + f)
        for _ in range(22):
            a = rg.random() * math.tau
            rr = r * rg.uniform(0.9, 1.38)
            px = int(cx + math.cos(a) * rr)
            py = int(cy + math.sin(a) * rr * ry - rg.uniform(0, 12) * t)
            c.put(px, py, (226, 206, 170, int(225 * fade)))
            c.put(px + 1, py, (176, 148, 110, int(195 * fade)))
            if rg.random() < 0.4:
                c.put(px, py - 1, (246, 232, 204, int(200 * fade)))
        cv.blit(c, f * 96, 0)
    cv.save("fx/shockwave.png")


def gen_explosion():
    cv = Canvas(96 * 6, 96)
    for f in range(6):
        c = Canvas(96, 96)
        rng = random.Random(900 + f)
        cx, cy = 48.0, 48.0
        r = [10, 20, 30, 38, 42, 45][f]
        fade = [1.0, 1.0, 1.0, 0.92, 0.78, 0.52][f]
        # soft outer heat bloom
        _soft_disc(c, cx, cy, r * 1.06, (255, 130, 40), int(70 * fade), 1.7)
        for y in range(96):
            for x in range(96):
                d = math.hypot(x - cx, y - cy)
                if d > r:
                    continue
                n = (rng.random() - 0.5) * 2.4
                dd = d + n
                if f >= 4:
                    # smoke phase
                    if dd < r - 5:
                        if rng.random() < 0.25:
                            col = (136, 126, 116, int(140 * fade))
                        elif dd < r - 16:
                            col = (72, 64, 68, int(170 * fade))
                        else:
                            col = (104, 94, 90, int(155 * fade))
                        c.put(x, y, col)
                    continue
                if dd < r * 0.32:
                    col = (255, 255, 228)
                elif dd < r * 0.56:
                    col = (255, 224, 104)
                elif dd < r * 0.76:
                    col = (255, 146, 36)
                elif dd < r * 0.9:
                    col = (224, 86, 18)
                else:
                    col = (154, 48, 14)
                if rng.random() < 0.12:
                    col = (int(col[0] * 0.86), int(col[1] * 0.86), int(col[2] * 0.86))
                c.put(x, y, (col[0], col[1], col[2], int(255 * fade)))
        # hot sparks flying out
        if f in (1, 2, 3):
            for _ in range(18):
                a = rng.random() * math.tau
                rr = r + rng.uniform(2, 11)
                px, py = int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr)
                c.put(px, py, (255, 214, 116, int(235 * fade)))
                c.put(px + 1, py, (255, 178, 70, int(180 * fade)))
        cv.blit(c, f * 96, 0)
    cv.save("fx/explosion.png")


def gen_dust():
    cv = Canvas(64 * 5, 64)
    for f in range(5):
        c = Canvas(64, 64)
        t = (f + 1) / 5.0
        fade = [1.0, 0.95, 0.8, 0.58, 0.32][f]
        cx, cy = 32.0, 42.0
        r = 8.0 + 22.0 * _ease(t)
        rg = random.Random(3000)
        for i in range(9):
            a = -math.pi * 0.1 - i * (math.pi * 0.8 / 8.0)
            px = cx + math.cos(a) * r * (1.0 + 0.15 * rg.uniform(-1, 1))
            py = cy + math.sin(a) * r * 0.52
            pr = 5.2 + 3.4 * t + rg.uniform(-1.2, 1.4)
            _soft_disc(c, px, py, pr * 1.3, (120, 106, 88), int(105 * fade), 1.5)
            c.ell(px, py, pr, pr * 0.85, (154, 136, 112, int(150 * fade)))
            c.ell(px - 0.8, py - 0.9, pr * 0.62, pr * 0.5, (198, 180, 152, int(170 * fade)))
        # ground line puff
        for x in range(int(cx - r * 0.95), int(cx + r * 0.95) + 1):
            k = 1.0 - abs(x - cx) / max(1.0, r * 0.95)
            if k > 0:
                c.put(x, int(cy), (172, 154, 128, int(145 * fade * k)))
                c.put(x, int(cy) - 1, (200, 184, 158, int(90 * fade * k)))
        # pebbles
        rg2 = random.Random(3100 + f)
        for _ in range(7):
            a = rg2.uniform(-math.pi, 0)
            rr = r * rg2.uniform(0.6, 1.2)
            c.put(int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr * 0.52 - t * 3), (168, 148, 120, int(190 * fade)))
        cv.blit(c, f * 64, 0)
    cv.save("fx/dust.png")


def gen_element_projectiles():
    # ice shard (32x32 x2)
    cv = Canvas(32 * 2, 32)
    for f in range(2):
        c = Canvas(32, 32)
        ox = -2 if f else 0
        _soft_disc(c, 16, 16, 14, (130, 205, 255), 70, 1.8)
        c.poly([(4 + ox, 16), (18 + ox, 8), (29 + ox, 16), (18 + ox, 24)], (146, 212, 250, 255))
        c.poly([(8 + ox, 16), (19 + ox, 10), (27 + ox, 16), (18 + ox, 21)], (208, 240, 255, 255))
        c.line(11 + ox, 16, 24 + ox, 16, (255, 255, 255, 255), 1)
        c.line(8 + ox, 16, 18 + ox, 10, (236, 250, 255, 255), 1)
        c.line(8 + ox, 16, 18 + ox, 22, (170, 220, 252, 255), 1)
        c.line(3 + ox, 13, 0 + ox, 9, (130, 200, 245, 190), 1)
        c.line(4 + ox, 16, 1 + ox, 16, (172, 224, 252, 180), 1)
        c.line(3 + ox, 19, 0 + ox, 23, (130, 200, 245, 170), 1)
        c.put(29 + ox, 16, (255, 255, 255, 255))
        if f:
            c.put(9, 8, (238, 250, 255, 235)); c.put(6, 25, (238, 250, 255, 205))
            c.put(24, 6, (205, 240, 255, 220))
        else:
            c.put(11, 25, (238, 250, 255, 225)); c.put(6, 9, (205, 240, 255, 190))
            c.put(23, 26, (205, 240, 255, 200))
        cv.blit(c, f * 32, 0)
    cv.save("fx/ice_shard.png")

    # toxic orb (32x32 x2)
    cv = Canvas(32 * 2, 32)
    for f in range(2):
        c = Canvas(32, 32)
        cx, cy = 17 + (1.6 if f else 0.0), 16
        _soft_disc(c, cx, cy, 14.5, (110, 190, 70), 85, 1.7)
        _orb(c, cx, cy, [
            (12.0, (52, 108, 38, 140)),
            (10.4, (106, 176, 62, 235)),
            (7.8, (160, 222, 94, 250)),
            (5.2, (210, 246, 154, 255)),
            (2.8, (244, 255, 222, 255)),
            (1.3, (255, 255, 250, 255)),
        ])
        # bubbles
        for (bx, by, br) in ((cx + 5, cy + 4, 2.6), (cx - 6, cy + 5, 2.2), (cx + 2, cy - 6, 1.8)):
            _ring(c, bx, by, br, 1.2, (222, 252, 170), 235 / 255.0)
            c.put(int(round(bx - br * 0.3)), int(round(by - br * 0.35)), (250, 255, 234, 240))
        # trailing droplets
        for (dx, dy) in ((-12, -2), (-14, 3), (-11, 7), (-15, -4)):
            c.put(int(round(cx + dx + (f * 2))), int(round(cy + dy)), (136, 202, 78, 200))
            c.put(int(round(cx + dx + (f * 2))) + 1, int(round(cy + dy)), (100, 168, 58, 170))
        cv.blit(c, f * 32, 0)
    cv.save("fx/toxic_orb.png")

    # arcane orb (32x32 x2)
    cv = Canvas(32 * 2, 32)
    for f in range(2):
        c = Canvas(32, 32)
        cx, cy = 17 + (1.6 if f else 0.0), 16
        _soft_disc(c, cx, cy, 14.5, (160, 100, 235), 85, 1.7)
        _orb(c, cx, cy, [
            (12.0, (70, 34, 114, 150)),
            (10.2, (138, 82, 214, 235)),
            (7.6, (194, 142, 250, 250)),
            (5.0, (232, 204, 255, 255)),
            (2.6, (255, 250, 255, 255)),
        ])
        # orbiting 4-point sparkles
        for (px, py, s, a) in ((cx + 8, cy - 7, 2, 235), (cx - 9, cy + 6, 2, 205), (cx + 3, cy + 9, 1, 200)):
            c.put(int(px), int(py), (238, 218, 255, a))
            if s >= 2:
                c.put(int(px) + 1, int(py), (206, 160, 255, a - 40))
                c.put(int(px) - 1, int(py), (206, 160, 255, a - 40))
                c.put(int(px), int(py) + 1, (206, 160, 255, a - 40))
                c.put(int(px), int(py) - 1, (206, 160, 255, a - 40))
        for (dx, dy) in ((-13, 0), (-15, -4), (-12, 5)):
            c.put(int(round(cx + dx + (f * 2))), int(round(cy + dy)), (168, 116, 238, 195))
            c.put(int(round(cx + dx + (f * 2))) + 1, int(round(cy + dy)), (128, 82, 200, 160))
        cv.blit(c, f * 32, 0)
    cv.save("fx/arcane_orb.png")

    # spark orb / lightning (32x32 x2)
    cv = Canvas(32 * 2, 32)
    for f in range(2):
        c = Canvas(32, 32)
        cx, cy = 17 + (1.6 if f else 0.0), 16
        _soft_disc(c, cx, cy, 14.5, (250, 220, 100), 80, 1.7)
        _orb(c, cx, cy, [
            (12.0, (146, 118, 38, 125)),
            (10.0, (242, 210, 92, 238)),
            (7.4, (255, 244, 168, 252)),
            (4.8, (255, 253, 228, 255)),
            (2.4, (255, 255, 255, 255)),
        ])
        rg = random.Random(4100 + f)
        # jagged arcs around the orb
        for k in range(2):
            pts = []
            a = rg.random() * math.tau
            for s in range(5):
                rr = 6.5 + s * 1.7
                aa = a + s * 0.55 * (1 if k == 0 else -1)
                pts.append((cx + math.cos(aa) * rr, cy + math.sin(aa) * rr))
            for i in range(len(pts) - 1):
                c.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], (255, 252, 216, 235), 1)
                c.put(int(round(pts[i + 1][0])), int(round(pts[i + 1][1])), (255, 255, 255, 250))
        c.put(int(cx + 8), int(cy - 8), (255, 250, 200, 225))
        c.put(int(cx - 9), int(cy + 8), (255, 240, 150, 215))
        cv.blit(c, f * 32, 0)
    cv.save("fx/spark_orb.png")


def gen_misc_fx():
    # loot beam 16x48
    c = Canvas(16, 48)
    for y in range(48):
        t = 1 - y / 47.0
        a = int(200 * (t ** 1.6))
        for x in range(16):
            edge = 1 - abs(x - 7.5) / 8.0
            aa = int(a * (edge ** 1.2))
            if aa > 4:
                c.put(x, y, (255, 255, 255, aa))
    c.save("fx/beam.png")

    # glow 32x32
    c = Canvas(32, 32)
    for y in range(32):
        for x in range(32):
            d = math.hypot(x - 15.5, y - 15.5) / 15.5
            a = max(0.0, 1 - d)
            c.put(x, y, (255, 255, 255, int(255 * a * a)))
    c.save("fx/glow.png")

    # ember 8x8
    c = Canvas(8, 8)
    for y in range(8):
        for x in range(8):
            d = math.hypot(x - 3.5, y - 3.5) / 3.5
            a = max(0.0, 1 - d)
            c.put(x, y, (255, 240, 200, int(255 * a ** 1.5)))
    c.save("fx/ember.png")

    # shadow 24x10
    c = Canvas(24, 10)
    for y in range(10):
        for x in range(24):
            if ((x - 11.5) / 11.0) ** 2 + ((y - 4.5) / 4.2) ** 2 <= 1.0:
                c.put(x, y, (0, 0, 0, 105))
    c.save("fx/shadow.png")

    # ring 128x128 (telegraph / levelup / altar pulse) - finer 2px rim
    c = Canvas(128, 128)
    for y in range(128):
        for x in range(128):
            d = math.hypot(x - 63.5, y - 63.5)
            if 55.5 <= d <= 61.0:
                a = 255 if d < 59.5 else 185
                c.put(x, y, (255, 255, 255, a))
            elif 50.0 <= d < 55.5:
                c.put(x, y, (255, 255, 255, int(72 * (d - 50.0) / 5.5)))
            elif 61.0 < d <= 62.5:
                c.put(x, y, (255, 255, 255, 130))
    c.save("fx/ring.png")

    # soft smoke puff 24x24
    c = Canvas(24, 24)
    for y in range(24):
        for x in range(24):
            d = math.hypot(x - 11.5, y - 11.5) / 11.5
            a = max(0.0, 1 - d)
            c.put(x, y, (190, 180, 190, int(120 * a * a)))
    c.save("fx/smoke.png")


def main():
    gen_slash()
    gen_cleave()
    gen_whirlwind()
    gen_fireball()
    gen_explosion()
    gen_bolt()
    gen_arrow()
    gen_hit()
    gen_misc_fx()
    gen_frost_nova()
    gen_lightning()
    gen_arcane_nova()
    gen_poison_cloud()
    gen_shockwave()
    gen_dust()
    gen_element_projectiles()
    from PIL import Image
    for n in ("slash", "cleave", "whirlwind", "explosion", "frost_nova", "lightning", "arcane_nova", "poison_cloud", "shockwave", "dust", "hit", "fireball", "bolt", "ice_shard", "toxic_orb", "arcane_orb", "spark_orb", "arrow", "ring"):
        img = Image.open(os.path.join(ART, "fx", n + ".png"))
        scale = 2 if img.size[0] > 200 else 4
        save_preview(img, f"fx_{n}.png", scale, bg=(24, 22, 32, 255))


if __name__ == "__main__":
    main()
