"""Generate VFX sprites (slashes, fireball, explosion, hit sparks, light helpers)."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa


def arc_frame(cv, cx, cy, r, a0, a1, head_angle, cols, thickness=3.0, ry_scale=1.0):
    """Draw a trailing arc from a0..head_angle (degrees, 0 = +x, clockwise on screen)."""
    if head_angle <= a0:
        return
    a = a0
    while a <= head_angle:
        t = (a - a0) / max(0.001, (head_angle - a0))  # 0 tail -> 1 head
        rr = r - (1 - t) * 2.0
        th = max(1, int(round(1 + thickness * t)))
        x = cx + math.cos(math.radians(a)) * rr
        y = cy + math.sin(math.radians(a)) * rr * ry_scale
        col = cols[min(len(cols) - 1, int(t * len(cols)))]
        col = (col[0], col[1], col[2], int(col[3] * (0.35 + 0.65 * t)))
        for k in range(th):
            cv.put(int(round(x + (k - th // 2) * math.cos(math.radians(a)))), int(round(y + (k - th // 2) * math.sin(math.radians(a)))), col)
        a += 2.0


def gen_slash():
    cols = [(120, 160, 220, 190), (180, 215, 250, 230), (235, 245, 255, 250), (255, 255, 255, 255)]
    cv = Canvas(48 * 4, 48)
    for f in range(4):
        c = Canvas(48, 48)
        p = (f + 1) / 4.0
        head = -70 + 140 * p
        tail = max(-70, head - 110 * (0.55 + 0.45 * p))
        arc_frame(c, 24, 24, 18, tail, head, head, cols, thickness=3.0)
        if f == 3:
            # fading residue
            arc_frame(c, 24, 24, 18, -70, head, head, [(140, 170, 210, 90), (170, 200, 230, 120)], thickness=2.0)
        cv.blit(c, f * 48, 0)
    cv.save("fx/slash.png")


def gen_cleave():
    cols = [(190, 110, 50, 170), (240, 170, 80, 220), (255, 225, 150, 240), (255, 250, 230, 255)]
    cv = Canvas(64 * 4, 64)
    for f in range(4):
        c = Canvas(64, 64)
        p = (f + 1) / 4.0
        head = -80 + 160 * p
        tail = max(-80, head - 130 * (0.5 + 0.5 * p))
        arc_frame(c, 32, 32, 25, tail, head, head, cols, thickness=4.5)
        arc_frame(c, 32, 32, 20, tail, head, head, [(255, 240, 200, 200), (255, 255, 255, 255)], thickness=2.0)
        if f == 3:
            arc_frame(c, 32, 32, 25, -80, head, head, [(200, 130, 70, 70), (230, 170, 100, 100)], thickness=2.0)
        cv.blit(c, f * 64, 0)
    cv.save("fx/cleave.png")


def gen_whirlwind():
    cols = [(130, 150, 190, 150), (190, 205, 230, 200), (240, 245, 255, 240), (255, 255, 255, 255)]
    cv = Canvas(64 * 6, 64)
    for f in range(6):
        c = Canvas(64, 64)
        rot = f * 60.0
        for base in (rot, rot + 180):
            head = base + 100
            arc_frame(c, 32, 32, 25, base, head, head, cols, thickness=4.0, ry_scale=0.82)
            arc_frame(c, 32, 32, 20, base + 20, head, head, [(200, 215, 240, 170), (255, 255, 255, 230)], thickness=2.0, ry_scale=0.82)
        # faint inner ring
        for a in range(0, 360, 3):
            if (a + f * 20) % 30 < 12:
                r = math.radians(a)
                c.put(int(round(32 + math.cos(r) * 14)), int(round(32 + math.sin(r) * 11)), (160, 175, 205, 90))
        cv.blit(c, f * 64, 0)
    cv.save("fx/whirlwind.png")


def gen_fireball():
    cv = Canvas(16 * 2, 16)
    for f in range(2):
        c = Canvas(16, 16)
        cx, cy = 8 + (1 if f else 0), 8
        c.ell(cx, cy, 6.0, 6.0, (170, 50, 12, 150))
        c.ell(cx, cy, 5.0, 5.0, (230, 90, 10, 230))
        c.ell(cx, cy, 3.8, 3.8, (255, 150, 30, 255))
        c.ell(cx - 0.5, cy - 0.5, 2.4, 2.4, (255, 220, 90, 255))
        c.ell(cx - 0.8, cy - 0.8, 1.1, 1.1, (255, 255, 230, 255))
        # trailing sparks
        for (dx, dy) in ((-6, -2), (-5, 3), (-7, 1)):
            c.put(cx + dx + (f * 1), cy + dy, (255, 170, 50, 200) if f else (255, 120, 30, 200))
        cv.blit(c, f * 16, 0)
    cv.save("fx/fireball.png")


def gen_explosion():
    cv = Canvas(48 * 6, 48)
    for f in range(6):
        c = Canvas(48, 48)
        rng = random.Random(900 + f)
        cx, cy = 24, 24
        r = [5, 10, 15, 19, 21, 22][f]
        fade = [1.0, 1.0, 1.0, 0.92, 0.75, 0.5][f]
        for y in range(48):
            for x in range(48):
                d = math.hypot(x - cx, y - cy)
                if d > r:
                    continue
                n = (rng.random() - 0.5) * 3.0
                dd = d + n
                if f >= 4:
                    # smoke phase
                    if dd < r - 3:
                        col = (70, 62, 66, int(160 * fade)) if dd < r - 8 else (100, 90, 86, int(150 * fade))
                        if rng.random() < 0.25:
                            col = (130, 120, 110, int(130 * fade))
                        c.put(x, y, col)
                    continue
                if dd < r * 0.35:
                    col = (255, 255, 220)
                elif dd < r * 0.6:
                    col = (255, 220, 90)
                elif dd < r * 0.8:
                    col = (255, 140, 30)
                elif dd < r * 0.93:
                    col = (220, 80, 16)
                else:
                    col = (150, 44, 14)
                if rng.random() < 0.12:
                    col = (int(col[0] * 0.85), int(col[1] * 0.85), int(col[2] * 0.85))
                c.put(x, y, (col[0], col[1], col[2], int(255 * fade)))
        # hot sparks flying out
        if f in (1, 2, 3):
            for _ in range(8):
                a = rng.random() * math.tau
                rr = r + rng.uniform(1, 5)
                c.put(int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr), (255, 210, 110, int(230 * fade)))
        cv.blit(c, f * 48, 0)
    cv.save("fx/explosion.png")


def gen_bolt():
    cv = Canvas(12 * 2, 12)
    for f in range(2):
        c = Canvas(12, 12)
        cx, cy = 6, 6
        c.ell(cx, cy, 5.2, 5.2, (60, 20, 80, 150))
        c.ell(cx, cy, 4.0, 4.0, (130, 50, 190, 230))
        c.ell(cx, cy, 2.8, 2.8, (190, 110, 240, 255))
        c.ell(cx, cy, 1.6, 1.6, (150, 240, 160, 255))
        c.put(cx - 1, cy - 1, (240, 255, 240, 255))
        if f:
            c.put(cx + 4, cy - 3, (190, 110, 240, 200)); c.put(cx - 4, cy + 3, (130, 50, 190, 200))
        cv.blit(c, f * 12, 0)
    cv.save("fx/bolt.png")


def gen_arrow():
    c = Canvas(16, 8)
    wood = (150, 110, 70, 255)
    c.line(3, 4, 11, 4, wood, 1)
    c.line(3, 4, 11, 4, (190, 150, 100, 255), 1)
    # head
    c.poly([(11, 2), (15, 4), (11, 6), (12, 4)], (220, 225, 240, 255))
    c.put(13, 4, (255, 255, 255, 255))
    # fletching
    c.line(2, 2, 4, 4, (210, 70, 60, 255), 1)
    c.line(2, 6, 4, 4, (210, 70, 60, 255), 1)
    c.line(1, 2, 3, 4, (240, 230, 220, 255), 1)
    c.line(1, 6, 3, 4, (240, 230, 220, 255), 1)
    c.outline((14, 10, 22, 255))
    c.save("fx/arrow.png")


def gen_hit():
    cv = Canvas(24 * 4, 24)
    for f in range(4):
        c = Canvas(24, 24)
        rng = random.Random(300 + f)
        cx, cy = 12, 12
        if f == 0:
            c.ell(cx, cy, 4.5, 4.5, (255, 255, 240, 255))
            c.ell(cx, cy, 3.0, 3.0, (255, 240, 180, 255))
            for a in range(0, 360, 45):
                r = math.radians(a + 10)
                c.put(int(cx + math.cos(r) * 7), int(cy + math.sin(r) * 7), (255, 230, 150, 255))
        elif f == 1:
            for a in range(0, 360, 45):
                r = math.radians(a + 10)
                c.line(cx + math.cos(r) * 3, cy + math.sin(r) * 3, cx + math.cos(r) * 10, cy + math.sin(r) * 10, (255, 245, 200, 255), 1)
                c.put(int(cx + math.cos(r) * 11), int(cy + math.sin(r) * 11), (255, 200, 110, 255))
            c.ell(cx, cy, 2.2, 2.2, (255, 255, 255, 255))
        elif f == 2:
            for a in range(0, 360, 45):
                r = math.radians(a + 10)
                c.put(int(cx + math.cos(r) * 9), int(cy + math.sin(r) * 9), (255, 210, 130, 220))
                c.put(int(cx + math.cos(r) * 7), int(cy + math.sin(r) * 7), (255, 240, 190, 180))
        else:
            for _ in range(6):
                a = rng.random() * math.tau
                rr = rng.uniform(4, 10)
                c.put(int(cx + math.cos(a) * rr), int(cy + math.sin(a) * rr), (255, 190, 100, 120))
        cv.blit(c, f * 24, 0)
    cv.save("fx/hit.png")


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

    # ring 64x64 (telegraph / levelup)
    c = Canvas(64, 64)
    for y in range(64):
        for x in range(64):
            d = math.hypot(x - 31.5, y - 31.5)
            if 26.0 <= d <= 29.5:
                a = 255 if d < 28.5 else 180
                c.put(x, y, (255, 255, 255, a))
            elif 22.0 <= d < 26.0:
                c.put(x, y, (255, 255, 255, int(70 * (d - 22) / 4.0)))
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
    for n in ("slash", "cleave", "whirlwind", "explosion"):
        from PIL import Image
        save_preview(Image.open(os.path.join(ART, "fx", n + ".png")), f"fx_{n}.png", 3, bg=(24, 22, 32, 255))


if __name__ == "__main__":
    main()
