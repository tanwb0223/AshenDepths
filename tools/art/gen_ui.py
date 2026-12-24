"""Generate UI 9-patch textures, cursors, title background."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa


def noise_fill(cv, x0, y0, x1, y1, base, rng, amount=0.05):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            r = rng.random()
            if r < amount / 2:
                col = dark(base, 0.92)
            elif r < amount:
                col = light(base, 1.08)
            else:
                col = base
            cv.put(x, y, col)


def panel(style="normal"):
    cv = Canvas(24, 24)
    rng = random.Random(1)
    if style == "normal":
        outer = C("#0b0912"); b1 = C("#6e5a30"); b1l = C("#b08a3e"); b1d = C("#4a3a1e")
        b2 = C("#2a2638"); b2l = C("#403c58"); b2d = C("#16141f"); fill = C("#1a1725")
    elif style == "light":
        outer = C("#0b0912"); b1 = C("#8a7440"); b1l = C("#d8b45a"); b1d = C("#5a4626")
        b2 = C("#34304a"); b2l = C("#4e4a6a"); b2d = C("#1c1a2a"); fill = C("#221f30")
    else:  # dark tooltip
        outer = C("#08070d"); b1 = C("#4a4058"); b1l = C("#6a6088"); b1d = C("#2c2638")
        b2 = C("#1e1b2c"); b2l = C("#2e2a42"); b2d = C("#100e18"); fill = C("#13111d")
    cv.rect(0, 0, 23, 23, fill)
    noise_fill(cv, 3, 3, 20, 20, fill, rng, 0.08)
    # outer frame
    cv.rect_outline(0, 0, 23, 23, outer)
    cv.rect_outline(1, 1, 22, 22, b1)
    cv.hline(1, 22, 1, b1l); cv.vline(1, 1, 22, b1l)
    cv.hline(1, 22, 22, b1d); cv.vline(22, 1, 22, b1d)
    cv.rect_outline(2, 2, 21, 21, b2)
    cv.hline(2, 21, 2, b2l); cv.vline(2, 2, 21, b2l)
    cv.hline(2, 21, 21, b2d); cv.vline(21, 2, 21, b2d)
    # corner ornaments
    for (x, y) in ((1, 1), (22, 1), (1, 22), (22, 22)):
        cv.put(x, y, C("#e8c46a") if style != "dark" else b1l)
    return cv


def slot(hover=False):
    cv = Canvas(20, 20)
    rng = random.Random(2)
    outer = C("#0b0912")
    if hover:
        tl = C("#e8c46a"); br = C("#c9a24a"); fill = C("#262238"); inner = C("#3a3454")
    else:
        tl = C("#14111e"); br = C("#4a4560"); fill = C("#131120"); inner = C("#1a1728")
    cv.rect(0, 0, 19, 19, fill)
    noise_fill(cv, 2, 2, 17, 17, fill, rng, 0.07)
    cv.rect_outline(0, 0, 19, 19, outer)
    # inset bevel
    cv.hline(1, 18, 1, tl); cv.vline(1, 1, 18, tl)
    cv.hline(1, 18, 18, br); cv.vline(18, 1, 18, br)
    cv.rect_outline(2, 2, 17, 17, inner)
    return cv


def button(state="normal"):
    cv = Canvas(24, 24)
    rng = random.Random(3)
    if state == "normal":
        outer = C("#0b0912"); b1 = C("#7a6838"); b1l = C("#b89a50"); b1d = C("#4e3f22")
        fill = C("#1f1c2e"); top = C("#34304a"); bot = C("#15131f")
    elif state == "hover":
        outer = C("#0b0912"); b1 = C("#a88a44"); b1l = C("#f0cc70"); b1d = C("#6a5528")
        fill = C("#2b2742"); top = C("#4a4468"); bot = C("#1c1930")
    else:  # pressed
        outer = C("#0b0912"); b1 = C("#5a4c2a"); b1l = C("#3e331c"); b1d = C("#8a7440")
        fill = C("#171424"); top = C("#0e0c16"); bot = C("#262238")
    cv.rect(0, 0, 23, 23, fill)
    noise_fill(cv, 3, 3, 20, 20, fill, rng, 0.07)
    cv.rect_outline(0, 0, 23, 23, outer)
    cv.rect_outline(1, 1, 22, 22, b1)
    cv.hline(1, 22, 1, b1l); cv.vline(1, 1, 22, b1l)
    cv.hline(1, 22, 22, b1d); cv.vline(22, 1, 22, b1d)
    # inner bevel
    cv.hline(2, 21, 2, top); cv.vline(2, 2, 21, top)
    cv.hline(2, 21, 21, bot); cv.vline(21, 2, 21, bot)
    return cv


def cursor(kind="arrow"):
    cv = Canvas(16, 16)
    if kind == "arrow":
        pts = [(1, 1), (1, 12), (4, 9), (6, 14), (8, 13), (6, 8), (11, 8)]
        cv.poly(pts, (240, 238, 230, 255))
        # shading
        cv.line(2, 3, 2, 9, (200, 198, 190, 255), 1)
        cv.put(1, 1, (255, 255, 255, 255))
    else:  # target sword
        # crosshair
        col = (240, 220, 150, 255)
        cv.line(8, 1, 8, 5, col, 1); cv.line(8, 10, 8, 14, col, 1)
        cv.line(1, 8, 5, 8, col, 1); cv.line(10, 8, 14, 8, col, 1)
        cv.put(8, 8, (255, 255, 255, 255))
        cv.put(7, 8, col); cv.put(9, 8, col); cv.put(8, 7, col); cv.put(8, 9, col)
    cv.outline((12, 9, 18, 255))
    return cv


def gen_title_bg():
    W, H = 640, 360
    cv = Canvas(W, H)
    rng = random.Random(77)

    def lerp(a, b, t):
        return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3)) + (255,)

    top = (7, 6, 13); hor = (30, 24, 42); bot = (7, 6, 12)
    for y in range(H):
        if y < 262:
            col = lerp(top, hor, (y / 262.0) ** 1.3)
        else:
            col = lerp((22, 17, 32), bot, ((y - 262) / 98.0) ** 0.8)
        cv.hline(0, W - 1, y, col)

    # ---- back wall bricks (subtle) ----
    for by in range(0, 262, 18):
        cv.hline(0, W - 1, by, (16, 13, 24, 255))
        off = 0 if (by // 18) % 2 == 0 else 22
        for bx in range(-off, W, 44):
            cv.vline(bx, by, by + 17, (16, 13, 24, 255))

    # ---- floor perspective ----
    floor_y = 262
    vp = (320, 190)
    for i in range(-14, 15):
        x0 = 320 + i * 70
        # line from vp to bottom
        t = (H - floor_y) / float(H - vp[1]) if False else 0
        xb = 320 + (x0 - 320) * 3.2
        cv.line(320 + i * 12, floor_y, xb, H - 1, (20, 16, 30, 255), 1)
    for k in range(9):
        yy = floor_y + int((H - floor_y) * (k / 8.0) ** 1.7)
        cv.hline(0, W - 1, yy, (22, 18, 34, 255))

    # ---- arch opening glow (portal) ----
    ax, ay = 320, 262
    arch_w, arch_top, arch_r = 86, 176, 86
    def in_arch(x, y):
        if y > ay or y < arch_top - arch_r:
            return False
        if y >= arch_top:
            return abs(x - ax) <= arch_w
        return (x - ax) ** 2 + (y - arch_top) ** 2 <= arch_r ** 2
    for y in range(arch_top - arch_r, ay + 1):
        for x in range(ax - arch_w - 2, ax + arch_w + 3):
            if in_arch(x, y):
                d = math.hypot((x - ax) / 1.0, (y - 222) * 0.95) / 120.0
                d = min(1.0, d)
                if d < 0.25:
                    col = lerp((255, 220, 130), (255, 150, 50), d / 0.25)
                elif d < 0.5:
                    col = lerp((255, 150, 50), (200, 80, 20), (d - 0.25) / 0.25)
                elif d < 0.75:
                    col = lerp((200, 80, 20), (84, 30, 22), (d - 0.5) / 0.25)
                else:
                    col = lerp((84, 30, 22), (24, 14, 26), (d - 0.75) / 0.25)
                # subtle vertical light shafts
                if rng.random() < 0.05:
                    col = light(col, 1.12)
                cv.put(x, y, col)
    # ---- arch frame (stone) ----
    for y in range(arch_top - arch_r - 12, ay + 1):
        for x in range(ax - arch_w - 12, ax + arch_w + 13):
            inside_outer = (y <= ay) and (
                (y >= arch_top and abs(x - ax) <= arch_w + 11) or
                (y < arch_top and (x - ax) ** 2 + (y - arch_top) ** 2 <= (arch_r + 11) ** 2))
            if inside_outer and not in_arch(x, y):
                # ring position
                if (y >= arch_top and abs(x - ax) > arch_w) or (y < arch_top and (x - ax) ** 2 + (y - arch_top) ** 2 > arch_r ** 2):
                    edge_dark = False
                    col = (26, 22, 38, 255)
                    if y >= arch_top:
                        if abs(x - ax) > arch_w + 9:
                            col = (15, 12, 23, 255)
                        elif abs(x - ax) < arch_w + 2:
                            col = (58, 50, 82, 255) if x < ax else (40, 34, 58, 255)
                        elif abs(x - ax) > arch_w + 7:
                            col = (40, 34, 58, 255) if x < ax else (22, 18, 34, 255)
                    else:
                        rr = math.hypot(x - ax, y - arch_top)
                        if rr > arch_r + 9:
                            col = (15, 12, 23, 255)
                        elif rr < arch_r + 2:
                            col = (64, 56, 90, 255) if x < ax + 20 else (44, 38, 62, 255)
                        elif rr > arch_r + 7:
                            col = (44, 38, 62, 255) if x < ax + 20 else (22, 18, 34, 255)
                    # stone joints
                    if (y % 14 == 0) or ((x + (y // 14) * 9) % 22 == 0):
                        col = dark(col, 0.72)
                    cv.put(x, y, col)
    # keystone
    cv.rect(ax - 10, arch_top - arch_r - 20, ax + 10, arch_top - arch_r - 2, (40, 34, 58, 255))
    cv.rect_outline(ax - 10, arch_top - arch_r - 20, ax + 10, arch_top - arch_r - 2, (18, 14, 28, 255))
    cv.hline(ax - 8, ax + 4, arch_top - arch_r - 18, (70, 62, 96, 255))
    cv.rect(ax - 3, arch_top - arch_r - 15, ax + 3, arch_top - arch_r - 7, (200, 120, 40, 255))
    cv.rect(ax - 2, arch_top - arch_r - 14, ax + 1, arch_top - arch_r - 9, (255, 200, 90, 255))

    # ---- floor glow reflection ----
    for y in range(floor_y, 350):
        t = (y - floor_y) / 88.0
        half = int(arch_w * (1.0 - t * 0.35))
        for x in range(ax - half, ax + half + 1):
            edge = 1 - abs(x - ax) / float(half)
            a = (1 - t) ** 2.2 * edge ** 1.3
            if a > 0.02:
                col = blend(tuple(int(v) for v in cv.a[y, x]), (255, 150, 60, int(a * 150)))
                cv.a[y, x] = col

    # ---- pillars ----
    for px in (64, 540):
        pw = 42
        for y in range(58, 272):
            for x in range(px, px + pw):
                col = (18, 15, 28, 255)
                if x < px + 4:
                    col = (34, 28, 50, 255)
                elif x < px + 7:
                    col = (26, 22, 40, 255)
                elif x > px + pw - 6:
                    col = (11, 9, 18, 255)
                if (y % 24 == 0) or ((x - px + (y // 24) * 7) % 16 == 0):
                    col = dark(col, 0.78)
                cv.put(x, y, col)
        # capital & base
        for (by, bh) in ((50, 12), (262, 14)):
            cv.rect(px - 8, by, px + pw + 7, by + bh, (24, 20, 38, 255))
            cv.hline(px - 8, px + pw + 7, by, (46, 40, 66, 255))
            cv.hline(px - 8, px + pw + 7, by + bh, (10, 8, 16, 255))
            cv.vline(px - 8, by, by + bh, (40, 34, 58, 255))

    # ---- fog band ----
    for y in range(236, 300):
        t = 1 - abs(y - 266) / 32.0
        if t <= 0:
            continue
        for x in range(W):
            a = int(34 * t * (0.6 + 0.4 * math.sin(x * 0.02 + y * 0.05)))
            if a > 0:
                cv.a[y, x] = blend(tuple(int(v) for v in cv.a[y, x]), (60, 50, 86, a))

    # ---- embers ----
    for _ in range(150):
        x = rng.randint(0, W - 1)
        y = rng.randint(40, 355)
        if abs(x - ax) > 190 and y > 250:
            continue
        col = rng.choice(((255, 200, 90, 255), (255, 150, 50, 255), (255, 230, 160, 255), (220, 110, 40, 255)))
        cv.put(x, y, col)
        if rng.random() < 0.3:
            cv.put(x + 1, y, col)
        if rng.random() < 0.15:
            cv.put(x, y - 1, col)
        if rng.random() < 0.12:
            for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                cv.a[y + dy, x + dx] = blend(tuple(int(v) for v in cv.a[y + dy, x + dx]), (255, 140, 50, 50))

    # ---- vignette ----
    for y in range(H):
        for x in range(W):
            nx = (x - W / 2) / (W / 2)
            ny = (y - H / 2) / (H / 2)
            d = min(1.0, math.hypot(nx * 0.9, ny * 0.9))
            f = 1.0 - 0.62 * (d ** 2.2)
            r, g, b, a = [int(v) for v in cv.a[y, x]]
            cv.a[y, x] = (int(r * f), int(g * f), int(b * f), 255)
    # darken top for title
    for y in range(0, 110):
        f = 1.0 - 0.55 * (1 - y / 110.0) ** 1.5
        for x in range(W):
            r, g, b, a = [int(v) for v in cv.a[y, x]]
            cv.a[y, x] = (int(r * f), int(g * f), int(b * f), 255)

    cv.save("ui/title_bg.png")


def main():
    panel("normal").save("ui/panel.png")
    panel("light").save("ui/panel_light.png")
    panel("dark").save("ui/panel_dark.png")
    slot(False).save("ui/slot.png")
    slot(True).save("ui/slot_hover.png")
    button("normal").save("ui/button.png")
    button("hover").save("ui/button_hover.png")
    button("pressed").save("ui/button_pressed.png")
    cursor("arrow").save("ui/cursor.png")
    cursor("target").save("ui/cursor_target.png")
    gen_title_bg()
    from PIL import Image
    save_preview(Image.open(os.path.join(ART, "ui/title_bg.png")), "title_bg.png", 1)
    save_preview(Image.open(os.path.join(ART, "ui/panel.png")), "ui_panel.png", 6)
    save_preview(Image.open(os.path.join(ART, "ui/button.png")), "ui_button.png", 6)


if __name__ == "__main__":
    main()
