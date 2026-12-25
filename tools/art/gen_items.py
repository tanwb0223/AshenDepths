"""Generate item icons (atlas), skill icons."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa
import numpy as np

OUTLINE = (14, 10, 22, 255)

STEEL = C("#b8c0d0"); STEEL_L = C("#eef2ff"); STEEL_D = C("#6a7288")
STEEL_DD = C("#4a5064")
GOLD = C("#c99a2e"); GOLD_L = C("#f2d16b"); GOLD_D = C("#7a5a1a")
WOOD = C("#6b4a2e"); WOOD_L = C("#96704a"); WOOD_D = C("#3f2a1a")
LEATHER = C("#8a5a34"); LEATHER_L = C("#b07a48"); LEATHER_D = C("#4e3220")
IRON = C("#7a8096"); IRON_L = C("#b0b6cc"); IRON_D = C("#454a5c")
RED = C("#c23030"); RED_L = C("#f05a4a"); RED_D = C("#7a1a1e")
BLUE = C("#3a6ad0"); BLUE_L = C("#6a9af0"); BLUE_D = C("#1e3a80")
PURPLE = C("#8a4ac0"); PURPLE_L = C("#b87ae8"); PURPLE_D = C("#4a2470")
CLOTH = C("#8a2a2e"); CLOTH_L = C("#bc4448"); CLOTH_D = C("#4c161c")
BONE = C("#d6cfb6"); BONE_L = C("#f2ecd8"); BONE_D = C("#8e8670")


class HiCv:
    """Native 2x drawing surface for 24x24 item icons -> 48x48 texture.

    Fills/rects/pixels map to 2x blocks (preserving pixel-art fills) while lines,
    ellipses and outlines are rasterised at 48px so curves/diagonals are smooth and
    outlines become 1px hairlines; outline() also adds 1px rim shading.
    """
    K = 2

    def __init__(self):
        self.w, self.h = 24, 24
        self.buf = Canvas(48, 48)

    def put(self, x, y, c):
        x, y = int(round(x)), int(round(y))
        for dy in range(2):
            for dx in range(2):
                self.buf.put(x * 2 + dx, y * 2 + dy, c)

    def clear_px(self, x, y):
        for dy in range(2):
            for dx in range(2):
                self.buf.clear_px(x * 2 + dx, y * 2 + dy)

    def rect(self, x0, y0, x1, y1, c):
        x0, y0, x1, y1 = int(round(x0)), int(round(y0)), int(round(x1)), int(round(y1))
        if x0 > x1:
            x0, x1 = x1, x0
        if y0 > y1:
            y0, y1 = y1, y0
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.put(x, y, c)

    def hline(self, x0, x1, y, c):
        hx0, hx1 = int(round(min(x0, x1) * 2)), int(round(max(x0, x1) * 2)) + 1
        hy = int(round(y * 2))
        for yy in (hy, hy + 1):
            for x in range(hx0, hx1 + 1):
                self.buf.put(x, yy, c)

    def vline(self, x, y0, y1, c):
        vx = int(round(x * 2))
        hy0, hy1 = int(round(min(y0, y1) * 2)), int(round(max(y0, y1) * 2)) + 1
        for xx in (vx, vx + 1):
            for y in range(hy0, hy1 + 1):
                self.buf.put(xx, y, c)

    def rect_outline(self, x0, y0, x1, y1, c):
        ax, ay, bx, by = int(round(min(x0, x1) * 2)), int(round(min(y0, y1) * 2)), int(round(max(x0, x1) * 2)) + 1, int(round(max(y0, y1) * 2)) + 1
        for x in range(ax, bx + 1):
            self.buf.put(x, ay, c); self.buf.put(x, by, c)
        for y in range(ay, by + 1):
            self.buf.put(ax, y, c); self.buf.put(bx, y, c)

    def line(self, x0, y0, x1, y1, c, thick=1):
        ax, ay, bx, by = x0 * 2.0, y0 * 2.0, x1 * 2.0, y1 * 2.0
        ht = 1 if thick <= 1 else max(2, int(round(thick * 1.6)))
        dx, dy = bx - ax, by - ay
        steps = max(1, int(math.ceil(max(abs(dx), abs(dy)) / 0.45)))
        half = (ht - 1) // 2
        for i in range(steps + 1):
            t = i / float(steps)
            hx = int(round(ax + dx * t)); hy = int(round(ay + dy * t))
            for oy in range(ht):
                for ox in range(ht):
                    self.buf.put(hx - half + ox, hy - half + oy, c)

    def ell(self, cx, cy, rx, ry, c):
        self.buf.ell(cx * 2, cy * 2, rx * 2, ry * 2, c)

    def ell_outline(self, cx, cy, rx, ry, c):
        self.buf.ell_outline(cx * 2, cy * 2, rx * 2, ry * 2, c)

    def poly(self, pts, c):
        self.buf.poly([(x * 2, y * 2) for (x, y) in pts], c)

    def get(self, x, y):
        return self.buf.get(int(x * 2), int(y * 2))

    def outline(self, color):
        # 1px rim shading (light top/left, shadow bottom/right) then 1px hairline outline
        a = self.buf.a
        op = a[:, :, 3] > 128
        m = np.ones(a.shape[:2], dtype=np.float32)
        up = np.zeros_like(op); up[1:, :] = op[:-1, :]
        dn = np.zeros_like(op); dn[:-1, :] = op[1:, :]
        lf = np.zeros_like(op); lf[:, 1:] = op[:, :-1]
        rt = np.zeros_like(op); rt[:, :-1] = op[:, 1:]
        m[op & ~up] += 0.14
        m[op & ~lf] += 0.06
        m[op & ~dn] -= 0.18
        m[op & ~rt] -= 0.09
        for ch in range(3):
            a[:, :, ch] = np.clip(a[:, :, ch].astype(np.float32) * m, 0, 255).astype(np.uint8)
        self.buf.outline(color)


def clear_ell(cv, cx, cy, rx, ry):
    for y in range(cv.h):
        for x in range(cv.w):
            if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0:
                cv.clear_px(x, y)


def weapon_icon(cv, H, T, blade=STEEL, blade_l=STEEL_L, blade_d=STEEL_D, bw=2, guard_len=3, grip=3, guard=GOLD):
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    px_, py_ = -uy, ux
    cv.line(H[0] + ux * 1.5, H[1] + uy * 1.5, T[0], T[1], blade, thick=bw)
    cv.line(H[0] + ux * 1.5 - px_ * 0.6, H[1] + uy * 1.5 - py_ * 0.6, T[0] - px_ * 0.6, T[1] - py_ * 0.6, blade_l, thick=1)
    cv.line(H[0] + ux * 2.5 + px_ * (bw * 0.6), H[1] + uy * 2.5 + py_ * (bw * 0.6), T[0] + px_ * (bw * 0.6), T[1] + py_ * (bw * 0.6), blade_d, thick=1)
    cv.put(int(round(T[0])), int(round(T[1])), blade_l)
    # crossguard
    cv.line(H[0] - px_ * guard_len, H[1] - py_ * guard_len, H[0] + px_ * guard_len, H[1] + py_ * guard_len, guard, thick=2)
    cv.line(H[0] - px_ * guard_len, H[1] - py_ * guard_len - 1, H[0] + px_ * guard_len, H[1] + py_ * guard_len - 1, light(guard, 1.3), thick=1)
    # grip + pommel
    cv.line(H[0] - ux * 0.5, H[1] - uy * 0.5, H[0] - ux * grip, H[1] - uy * grip, WOOD_D, thick=2)
    cv.put(int(round(H[0] - ux * (grip + 0.8))), int(round(H[1] - uy * (grip + 0.8))), GOLD_L)
    cv.put(int(round(H[0] - ux * (grip + 0.8))) + 1, int(round(H[1] - uy * (grip + 0.8))), GOLD)


def ic_sword_short(cv):
    weapon_icon(cv, (8, 16), (18, 6), bw=2, guard_len=3, grip=3)


def ic_sword_long(cv):
    weapon_icon(cv, (6, 18), (20, 3), bw=2, guard_len=4, grip=4)


def ic_greatsword(cv):
    weapon_icon(cv, (5, 19), (21, 2), bw=3, guard_len=5, grip=5, blade=STEEL, blade_l=STEEL_L, blade_d=STEEL_D)


def ic_dagger(cv):
    weapon_icon(cv, (10, 14), (19, 4), bw=2, guard_len=2, grip=3, blade=STEEL_L, blade_d=STEEL)


def ic_axe(cv, big=False):
    H = (6, 18) if big else (7, 17)
    T = (17, 5) if big else (17, 6)
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    px_, py_ = -uy, ux
    # handle
    cv.line(H[0] - ux * 2, H[1] - uy * 2, T[0], T[1], WOOD, thick=2)
    cv.line(H[0] - ux * 2, H[1] - uy * 2, T[0], T[1], WOOD_L, thick=1)
    # head near the top
    hx, hy = H[0] + ux * (L - (5 if big else 4)), H[1] + uy * (L - (5 if big else 4))
    if big:
        for sgn in (-1, 1):
            tx, ty = hx + px_ * sgn * 6, hy + py_ * sgn * 6
            pts = [(hx - ux * 2, hy - uy * 2), (hx + ux * 3, hy + uy * 3), (tx + ux * 2.5, ty + uy * 2.5), (tx - ux * 1.5, ty - uy * 1.5)]
            cv.poly(pts, STEEL)
            cv.line(tx + ux * 2.2, ty + uy * 2.2, tx - ux * 1.5, ty - uy * 1.5, STEEL_L, 1)
            cv.line(hx - ux * 1.6, hy - uy * 1.6, hx + ux * 2.6, hy + uy * 2.6, STEEL_D, 1)
    else:
        tx, ty = hx + px_ * 6, hy + py_ * 6
        pts = [(hx - ux * 2, hy - uy * 2), (hx + ux * 3, hy + uy * 3), (tx + ux * 2.5, ty + uy * 2.5), (tx - ux * 1.5, ty - uy * 1.5)]
        cv.poly(pts, STEEL)
        cv.line(tx + ux * 2.2, ty + uy * 2.2, tx - ux * 1.5, ty - uy * 1.5, STEEL_L, 1)
        cv.line(hx - ux * 1.6, hy - uy * 1.6, hx + ux * 2.6, hy + uy * 2.6, STEEL_D, 1)
    cv.put(int(round(H[0] - ux * 3)), int(round(H[1] - uy * 3)), GOLD_L)


def ic_mace(cv):
    H, T = (6, 19), (14, 9)
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    cv.line(H[0], H[1], T[0], T[1], WOOD, thick=2)
    cv.line(H[0], H[1], T[0], T[1], WOOD_L, thick=1)
    cx, cy = 15, 8
    # spikes
    for a in range(0, 360, 45):
        r = math.radians(a)
        cv.line(cx + math.cos(r) * 3, cy + math.sin(r) * 3, cx + math.cos(r) * 5.5, cy + math.sin(r) * 5.5, STEEL_L, 1)
    cv.ell(cx, cy, 4.2, 4.2, STEEL)
    cv.ell(cx - 1, cy - 1, 2.2, 2.2, STEEL_L)
    cv.ell(cx + 1, cy + 1, 1.6, 1.6, STEEL_D)
    cv.put(7, 18, GOLD_L)


def ic_wand(cv):
    # gnarled staff
    pts = [(5, 20), (8, 16), (9, 13), (12, 11), (14, 8), (17, 7)]
    for i in range(len(pts) - 1):
        cv.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], WOOD, thick=2)
        cv.line(pts[i][0] - 1, pts[i][1], pts[i + 1][0] - 1, pts[i + 1][1], WOOD_L, thick=1)
    cv.put(7, 15, WOOD_D); cv.put(12, 12, WOOD_D)
    # orb
    cv.ell(17.5, 6, 3.2, 3.2, PURPLE)
    cv.ell(17, 5.5, 1.8, 1.8, PURPLE_L)
    cv.put(16, 5, (255, 255, 255, 255))
    cv.put(20, 3, PURPLE_L); cv.put(21, 6, PURPLE_L); cv.put(15, 2, PURPLE_L)


def ic_shield(cv):
    outer = [(4, 4), (19, 4), (19, 11), (17, 16), (12, 21), (7, 16), (5, 11)]
    inner = [(6, 6), (17, 6), (17, 11), (15, 15), (12, 18), (9, 15), (7, 11)]
    cv.poly(outer, IRON)
    cv.poly(inner, WOOD)
    # highlight & shading
    for y in range(6, 18):
        cv.put(6, y, WOOD_L)
    cv.line(6, 6, 17, 6, IRON_L, 1)
    cv.line(17, 6, 17, 11, IRON_D, 1)
    cv.line(4, 4, 19, 4, IRON_L, 1)
    # cross band
    cv.rect(11, 6, 12, 17, IRON_D)
    cv.rect(11, 6, 11, 17, IRON)
    cv.rect(7, 10, 16, 11, IRON_D)
    cv.rect(7, 10, 16, 10, IRON)
    # boss
    cv.ell(12, 11, 2.0, 2.0, GOLD)
    cv.put(11, 10, GOLD_L)


def ic_helm(cv):
    # dome
    cv.hline(9, 14, 5, IRON)
    for y in range(6, 13):
        cv.hline(6, 17, y, IRON)
    cv.rect(6, 12, 8, 17, IRON_D)
    cv.rect(15, 12, 17, 17, IRON_D)
    cv.rect(9, 13, 14, 17, (0, 0, 0, 0))
    for y in range(13, 18):
        cv.put(8, y, IRON_D); cv.put(15, y, IRON_D)
    # highlight
    cv.hline(9, 13, 5, IRON_L)
    cv.vline(7, 7, 11, IRON_L); cv.vline(8, 6, 11, IRON_L)
    cv.vline(17, 7, 11, IRON_D); cv.vline(16, 6, 11, IRON_D)
    # visor
    cv.rect(7, 10, 16, 11, (14, 10, 20, 255))
    cv.put(9, 10, C("#ff9a3c")); cv.put(14, 10, C("#ff9a3c"))
    # nose bar
    cv.rect(11, 8, 12, 15, IRON_L)
    cv.vline(12, 9, 15, IRON_D)
    # crest
    cv.rect(10, 3, 13, 5, CLOTH)
    cv.hline(10, 12, 3, CLOTH_L)


def ic_armor_plate(cv):
    # shoulders
    cv.hline(6, 17, 4, IRON)
    cv.hline(4, 19, 5, IRON)
    cv.rect(4, 6, 19, 7, IRON)
    # torso
    cv.rect(7, 8, 16, 18, IRON)
    cv.rect(8, 18, 15, 20, IRON_D)
    # shading
    cv.rect(7, 8, 8, 18, IRON_L)
    cv.rect(15, 8, 16, 18, IRON_D)
    cv.hline(4, 8, 5, IRON_L); cv.hline(15, 19, 7, IRON_D)
    # collar
    cv.rect(10, 5, 13, 7, (14, 10, 20, 255))
    cv.put(11, 5, IRON_D); cv.put(12, 5, IRON_D)
    # chest ridge + gold trim
    cv.vline(12, 8, 17, IRON_D)
    cv.vline(11, 9, 16, IRON_L)
    cv.rect(9, 10, 14, 11, GOLD)
    cv.hline(9, 13, 10, GOLD_L)
    cv.rect(8, 15, 15, 15, IRON_D)
    cv.put(12, 15, GOLD_L)


def ic_armor_leather(cv):
    cv.hline(6, 17, 4, LEATHER)
    cv.hline(4, 19, 5, LEATHER)
    cv.rect(4, 6, 19, 7, LEATHER)
    cv.rect(7, 8, 16, 19, LEATHER)
    cv.rect(8, 19, 15, 20, LEATHER_D)
    cv.rect(7, 8, 8, 19, LEATHER_L)
    cv.rect(15, 8, 16, 19, LEATHER_D)
    cv.hline(4, 8, 5, LEATHER_L)
    cv.rect(10, 5, 13, 7, (14, 10, 20, 255))
    # strap
    cv.line(8, 9, 15, 17, LEATHER_D, 2)
    cv.line(8, 9, 15, 17, GOLD_D, 1)
    # stitches
    for y in range(9, 18, 2):
        cv.put(10, y, LEATHER_L)
    cv.rect(11, 12, 12, 13, GOLD_L)
    cv.hline(8, 15, 18, LEATHER_D)


def ic_robe(cv):
    # hood
    cv.hline(9, 14, 3, CLOTH)
    cv.rect(8, 4, 15, 8, CLOTH)
    cv.rect(10, 5, 13, 8, (14, 10, 20, 255))
    cv.put(11, 6, GOLD_L); cv.put(13, 6, GOLD_L)
    cv.vline(8, 5, 8, CLOTH_L); cv.vline(15, 5, 8, CLOTH_D)
    # body
    for y in range(8, 22):
        half = 4 + (y - 8) * 4 // 13
        cv.hline(12 - half, 12 + half, y, CLOTH)
        cv.put(12 - half, y, CLOTH_L)
        cv.put(12 + half, y, CLOTH_D)
    cv.hline(6, 18, 21, CLOTH_D)
    # trim
    cv.vline(12, 9, 21, GOLD)
    cv.vline(11, 9, 21, GOLD_D)
    cv.rect(8, 13, 16, 13, GOLD)
    cv.hline(8, 15, 13, GOLD_L)
    cv.rect(10, 15, 14, 20, CLOTH_D)


def ic_gloves(cv):
    # cuff
    cv.rect(6, 16, 17, 20, LEATHER)
    cv.hline(6, 17, 16, LEATHER_L)
    cv.hline(6, 17, 20, LEATHER_D)
    cv.rect(6, 17, 6, 20, LEATHER_D)
    # fingers
    for i, x in enumerate((8, 10, 12, 14)):
        cv.rect(x, 8, x + 1, 15, LEATHER if i < 3 else LEATHER_D)
        cv.vline(x, 8, 15, LEATHER_L)
        cv.put(x, 8, LEATHER_L)
    # thumb
    cv.rect(6, 11, 7, 15, LEATHER)
    cv.vline(6, 11, 15, LEATHER_L)
    # knuckle plate
    cv.rect(8, 13, 15, 15, IRON)
    cv.hline(8, 15, 13, IRON_L)
    cv.hline(8, 15, 15, IRON_D)


def ic_boots(cv):
    # shaft
    cv.rect(7, 5, 13, 14, LEATHER)
    cv.rect(7, 5, 8, 14, LEATHER_L)
    cv.rect(12, 5, 13, 14, LEATHER_D)
    cv.hline(6, 14, 5, LEATHER_L)
    cv.hline(6, 14, 6, LEATHER)
    # foot
    cv.rect(7, 15, 18, 19, LEATHER)
    cv.rect(7, 15, 8, 19, LEATHER_L)
    cv.hline(15, 18, 15, LEATHER_L)
    cv.rect(16, 16, 18, 19, LEATHER_D)
    cv.hline(6, 19, 20, LEATHER_D)
    cv.hline(6, 19, 21, (14, 10, 20, 255))
    # buckle
    cv.rect(9, 8, 11, 10, GOLD)
    cv.put(10, 9, GOLD_D)
    cv.put(14, 6, GOLD_L)


def ic_belt(cv):
    cv.rect(3, 10, 20, 14, LEATHER)
    cv.hline(3, 20, 10, LEATHER_L)
    cv.hline(3, 20, 14, LEATHER_D)
    cv.hline(3, 20, 11, LEATHER_D)
    # buckle
    cv.rect(9, 8, 14, 16, GOLD)
    cv.rect_outline(9, 8, 14, 16, GOLD_L)
    cv.rect(11, 11, 12, 13, GOLD_D)
    # holes
    cv.put(5, 12, LEATHER_D); cv.put(6, 12, LEATHER_D)
    cv.put(17, 12, LEATHER_D); cv.put(18, 12, LEATHER_D)
    cv.put(4, 12, GOLD_L)


def ic_amulet(cv):
    # chain
    cv.line(4, 3, 12, 12, GOLD_D, 1)
    cv.line(19, 3, 12, 12, GOLD_D, 1)
    cv.put(6, 5, GOLD_L); cv.put(17, 5, GOLD_L)
    cv.put(9, 9, GOLD); cv.put(15, 9, GOLD)
    # setting
    cv.poly([(12, 10), (17, 14), (12, 21), (7, 14)], GOLD)
    cv.poly([(12, 12), (15, 14), (12, 19), (9, 14)], RED)
    cv.put(11, 13, RED_L); cv.put(12, 13, RED_L); cv.put(11, 14, RED_L)
    cv.put(13, 16, RED_D); cv.put(12, 17, RED_D)
    cv.put(10, 13, GOLD_L); cv.put(11, 11, GOLD_L)


def ic_ring(cv):
    cv.ell(12, 15, 6.5, 5.5, GOLD)
    clear_ell(cv, 12, 15, 3.6, 2.8)
    cv.ell(10, 11, 1.6, 1.4, GOLD_L)
    # gem
    cv.poly([(12, 4), (16, 8), (12, 12), (8, 8)], BLUE)
    cv.put(11, 6, BLUE_L); cv.put(12, 6, BLUE_L); cv.put(11, 7, BLUE_L)
    cv.put(13, 9, BLUE_D); cv.put(12, 10, BLUE_D)
    cv.line(8, 8, 16, 8, GOLD_L, 1)
    cv.put(12, 3, GOLD_L)


def ic_potion(cv, liquid=RED, liquid_l=RED_L, liquid_d=RED_D):
    # cork
    cv.rect(10, 2, 13, 4, WOOD)
    cv.hline(10, 13, 2, WOOD_L)
    # neck
    cv.rect(10, 5, 13, 8, (180, 210, 220, 255))
    cv.vline(10, 5, 8, (230, 240, 250, 255))
    cv.vline(13, 5, 8, (110, 140, 160, 255))
    # body
    cv.ell(12, 14, 6.0, 6.5, (150, 180, 200, 255))
    cv.ell(12, 14, 5.0, 5.5, liquid)
    cv.ell(12, 16, 4.2, 3.6, liquid_d)
    cv.ell(12, 14.5, 4.0, 3.4, liquid)
    # highlight
    cv.put(9, 11, (255, 255, 255, 255)); cv.put(10, 10, (255, 255, 255, 255))
    cv.put(9, 12, liquid_l); cv.put(10, 11, liquid_l)
    cv.put(14, 17, liquid_l)
    cv.rect(10, 8, 13, 8, (210, 230, 240, 255))


def ic_gold(cv):
    for (cx, cy) in ((8, 17), (16, 17), (12, 14)):
        cv.ell(cx, cy, 4.0, 2.2, GOLD)
        cv.ell(cx - 0.5, cy - 0.6, 2.6, 1.2, GOLD_L)
        cv.hline(cx - 3, cx + 3, cy + 2, GOLD_D)
        cv.put(cx, cy, GOLD_D)
    cv.put(19, 8, GOLD_L); cv.put(20, 10, GOLD_L); cv.put(5, 9, GOLD_L)
    cv.put(18, 5, GOLD); cv.put(4, 6, GOLD)


def ic_gem(cv):
    cv.poly([(12, 3), (19, 9), (12, 21), (5, 9)], C("#4ac8e0"))
    cv.poly([(12, 3), (19, 9), (12, 9)], C("#9af0ff"))
    cv.poly([(12, 3), (5, 9), (12, 9)], C("#d8ffff"))
    cv.poly([(5, 9), (12, 9), (12, 21)], C("#2a8ab0"))
    cv.line(5, 9, 19, 9, C("#e8ffff"), 1)
    cv.put(11, 5, (255, 255, 255, 255)); cv.put(12, 5, (255, 255, 255, 255))


def ic_skull(cv):
    cv.ell(12, 10, 5.5, 5.0, BONE)
    cv.rect(9, 13, 14, 18, BONE)
    cv.ell(10, 9, 1.8, 1.8, (14, 10, 20, 255))
    cv.ell(14, 9, 1.8, 1.8, (14, 10, 20, 255))
    cv.put(12, 11, (14, 10, 20, 255)); cv.put(12, 12, (14, 10, 20, 255))
    cv.vline(10, 16, 18, (14, 10, 20, 255)); cv.vline(12, 16, 18, (14, 10, 20, 255)); cv.vline(14, 16, 18, (14, 10, 20, 255))
    cv.put(9, 6, BONE_L); cv.put(10, 5, BONE_L); cv.put(11, 5, BONE_L)
    cv.put(16, 11, BONE_D); cv.put(15, 13, BONE_D)


def ic_unknown(cv):
    cv.rect(4, 4, 19, 19, C("#2a2838"))
    cv.rect_outline(4, 4, 19, 19, C("#4a4860"))
    cv.rect(10, 7, 14, 8, GOLD); cv.rect(13, 9, 14, 12, GOLD); cv.rect(11, 12, 13, 13, GOLD)
    cv.rect(11, 15, 12, 16, GOLD)
    cv.put(10, 8, GOLD_L)



# ------------------------------------------------------------ ranged / polearm icons

def ic_bow(cv, long=False):
    """Curved bow with taut string and a nocked arrow (short bow vs long bow)."""
    wood = WOOD if not long else C("#7a4a26")
    wood_l = WOOD_L if not long else C("#a67240")
    wood_d = WOOD_D
    string = C("#d8d0c0")
    # curved limbs: upper + lower arcs around x=7..8 at y=12
    steps = 22 if long else 17
    h = 9.6 if long else 7.8
    for i in range(steps + 1):
        t = i / float(steps)          # 0 top -> 1 bottom
        y = 2.5 + t * (19.0 if long else 17.0)
        u = (t - 0.5) * 2.0           # -1..1
        x = 7.0 + (1.0 - u * u) * (5.0 if long else 3.8)
        col = wood_l if i % 3 == 0 else wood
        cv.put(x, y, col)
        cv.put(x + 1, y, wood)
        cv.put(x - 0.4, y, wood_d) if i % 4 == 0 else None
    # grip wrap in the middle
    gy = 12.0 if long else 11.0
    cv.rect(10, gy - 2, 12, gy + 2, LEATHER_D)
    cv.vline(11, gy - 2, gy + 2, LEATHER_L)
    cv.put(11, gy - 1, GOLD_L)
    # taut bowstring from tips to nock
    top_y, bot_y = 2.5, (21.5 if long else 19.5)
    cv.line(7.0, top_y, 15.0, gy, string, 1)
    cv.line(15.0, gy, 7.0, bot_y, string, 1)
    # nocked arrow (steel point + red fletching)
    cv.line(8, gy, 21, gy - (1.0 if long else 0.4), WOOD_L, 2)
    cv.line(9, gy, 20, gy - (1.0 if long else 0.4), WOOD_D, 1)
    cv.poly([(19, gy - 3), (22, gy - 0.5), (19, gy + 2)], STEEL_L)
    cv.line(20, gy - 1, 22, gy - 0.5, (255, 255, 255, 255), 1)
    cv.line(7, gy - 3, 10, gy, (204, 62, 54, 255), 2)
    cv.line(7, gy + 3, 10, gy, (204, 62, 54, 255), 2)
    cv.put(6, gy - 3, C("#f0e4d8"))
    cv.put(6, gy + 3, C("#f0e4d8"))
    # longbow: ornate gold limb tips
    if long:
        for ty in (top_y, bot_y):
            cv.ell(7.0, ty, 1.4, 1.2, GOLD)
            cv.put(7, ty - 1, GOLD_L)


def ic_javelin(cv):
    """Light throwing javelin: slim shaft, leaf-shaped head, feathered tail."""
    H = (4, 19)
    T = (20, 4)
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    px_, py_ = -uy, ux
    # shaft
    cv.line(H[0], H[1], T[0] - ux * 4, T[1] - uy * 4, WOOD, 2)
    cv.line(H[0], H[1], T[0] - ux * 4, T[1] - uy * 4, WOOD_L, 1)
    cv.put(int(round(H[0] - ux)), int(round(H[1] - uy)), GOLD_L)
    # leaf head
    bx, by = T[0] - ux * 5, T[1] - uy * 5
    cv.poly([(bx - px_ * 2.4, by - py_ * 2.4), (T[0], T[1]),
             (bx + px_ * 2.4, by + py_ * 2.4), (bx + ux * 1.2, by + uy * 1.2)], STEEL)
    cv.line(bx, by, T[0], T[1], STEEL_L, 1)
    cv.put(int(round(T[0])), int(round(T[1])), (255, 255, 255, 255))
    # throwing cord / fletching
    cv.line(H[0] + ux * 2, H[1] + uy * 2, H[0] + ux * 2 - px_ * 3, H[1] + uy * 2 - py_ * 3, C("#d0c4a8"), 1)
    cv.line(H[0] + ux * 2, H[1] + uy * 2, H[0] + ux * 2 + px_ * 3, H[1] + uy * 2 + py_ * 3, C("#d0c4a8"), 1)
    cv.put(int(round(H[0] + ux * 3 - px_ * 3)), int(round(H[1] + uy * 3 - py_ * 3)), C("#e85a4a"))


def ic_spear(cv):
    """War spear: long shaft, broad winged spearhead, leather grip & butt spike."""
    H = (3, 20)
    T = (20, 3)
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    px_, py_ = -uy, ux
    # shaft
    cv.line(H[0] + ux * 2, H[1] + uy * 2, T[0] - ux * 5, T[1] - uy * 5, WOOD, 3)
    cv.line(H[0] + ux * 2, H[1] + uy * 2, T[0] - ux * 5, T[1] - uy * 5, WOOD_L, 1)
    cv.line(H[0] + ux * 2 + px_ * 1.2, H[1] + uy * 2 + py_ * 1.2, T[0] - ux * 5 + px_ * 1.2, T[1] - uy * 5 + py_ * 1.2, WOOD_D, 1)
    # leather grip near middle
    gx, gy = H[0] + ux * 7, H[1] + uy * 7
    cv.line(gx - ux * 2, gy - uy * 2, gx + ux * 2, gy + uy * 2, LEATHER, 3)
    cv.put(int(round(gx)), int(round(gy)), GOLD_L)
    # butt spike
    cv.line(H[0], H[1], H[0] + ux * 2.5, H[1] + uy * 2.5, IRON_L, 2)
    # winged spearhead
    bx, by = T[0] - ux * 6, T[1] - uy * 6
    cv.poly([(bx - px_ * 3.6, by - py_ * 3.6), (bx + ux * 2.0, by + uy * 2.0),
             (T[0], T[1]), (bx + px_ * 3.6, by + py_ * 3.6), (bx + ux * 1.0, by + uy * 1.0)], STEEL)
    cv.line(bx, by, T[0], T[1], STEEL_L, 1)
    cv.line(bx - px_ * 3.2, by - py_ * 3.2, bx, by, GOLD_L, 1)
    cv.line(bx + px_ * 3.2, by + py_ * 3.2, bx, by, GOLD_L, 1)
    cv.put(int(round(T[0])), int(round(T[1])), (255, 255, 255, 255))


def ic_glaive(cv):
    """Crescent glaive: polearm shaft topped with a sweeping crescent blade."""
    H = (5, 21)
    T = (14, 3)
    # shaft
    cv.line(H[0], H[1], T[0], T[1] + 3, WOOD, 3)
    cv.line(H[0], H[1], T[0], T[1] + 3, WOOD_L, 1)
    cv.line(H[0] + 1, H[1], T[0] + 1, T[1] + 3, WOOD_D, 1)
    # butt cap & grip rings
    cv.put(H[0], H[1], IRON_L)
    cv.line(9, 14, 11, 13, LEATHER, 3)
    cv.line(11, 11, 13, 10, LEATHER, 3)
    # socket collar
    cv.rect(12, 7, 16, 9, GOLD)
    cv.hline(12, 15, 7, GOLD_L)
    # crescent blade (two curved edges)
    pts_outer = [(14, 3), (18, 3), (21, 6), (22, 10), (20, 14), (17, 16), (16, 12), (18, 9), (16, 6), (13, 5)]
    cv.poly(pts_outer, STEEL)
    pts_inner = [(15, 4), (18, 4), (20, 6), (21, 10), (19, 13), (17, 14), (17, 11), (18, 9), (16, 6), (14, 5)]
    cv.poly(pts_inner, STEEL_L)
    # bright cutting edge highlight
    cv.line(18, 3, 21, 6, (255, 255, 255, 255), 1)
    cv.line(21, 6, 22, 10, (255, 255, 255, 255), 1)
    cv.line(22, 10, 20, 14, STEEL_L, 1)
    cv.put(15, 5, GOLD_L)


def ic_shield_wood(cv):
    """Wooden round/leaf shield with iron rim and boss."""
    outer = [(5, 4), (18, 4), (19, 11), (17, 16), (12, 21), (7, 16), (5, 11)]
    cv.poly(outer, WOOD)
    cv.line(6, 6, 17, 6, WOOD_L, 2)
    cv.line(7, 7, 7, 15, WOOD_L, 1)
    cv.line(18, 6, 17, 16, WOOD_D, 2)
    for y in (9, 13, 17):
        cv.hline(7, 17, y, WOOD_D)
    for x0, y0 in ((9, 8), (14, 10), (9, 14), (13, 15)):
        cv.put(x0, y0, IRON_L)
    cv.line(5, 4, 19, 4, IRON_L, 1)
    cv.line(4, 5, 5, 11, IRON, 1)
    cv.line(19, 5, 18, 11, IRON_D, 1)
    cv.ell(12, 12, 2.6, 2.6, IRON)
    cv.put(11, 11, IRON_L)


def ic_helm_leather(cv):
    """Leather cap with stitched brim and brass studs."""
    cv.ell(12, 11, 6.8, 6.6, LEATHER)
    cv.rect(6, 11, 18, 16, LEATHER)
    cv.hline(7, 17, 15, LEATHER_D)
    cv.ell(11, 9, 3.8, 3.6, LEATHER_L)
    cv.ell(10, 8, 1.8, 1.6, light(LEATHER_L, 1.2))
    cv.hline(5, 19, 16, LEATHER_D)
    cv.hline(6, 18, 17, LEATHER)
    for x in (7, 10, 14, 17):
        cv.put(x, 13, GOLD_L)
        cv.put(x, 14, GOLD_D)
    cv.vline(12, 5, 10, LEATHER_D)


def ic_armor_chain(cv):
    """Chainmail hauberk with fine ring texture over leather trim."""
    cv.hline(6, 17, 4, IRON_D)
    cv.hline(4, 19, 5, IRON)
    cv.rect(4, 6, 19, 8, IRON_D)
    cv.rect(7, 8, 16, 19, IRON_D)
    for y in range(8, 19, 3):
        for x in range(8, 16, 3):
            cv.put(x, y, IRON_L)
            cv.put(x + 1, y + 1, IRON)
            cv.put(x + 2, y, IRON_D)
    cv.vline(7, 9, 18, IRON_L)
    cv.vline(16, 9, 18, IRON_D)
    cv.hline(6, 17, 8, GOLD)
    cv.hline(8, 15, 19, LEATHER_D)
    cv.rect(10, 5, 13, 7, (14, 10, 20, 255))
    cv.put(11, 6, IRON)

ICONS = [
    ("sword_short", ic_sword_short), ("sword_long", ic_sword_long), ("axe_hand", lambda c: ic_axe(c, False)), ("axe_battle", lambda c: ic_axe(c, True)),
    ("mace", ic_mace), ("dagger", ic_dagger), ("wand", ic_wand), ("greatsword", ic_greatsword),
    ("shield", ic_shield), ("helm", ic_helm), ("armor_plate", ic_armor_plate), ("armor_leather", ic_armor_leather),
    ("robe", ic_robe), ("gloves", ic_gloves), ("boots", ic_boots), ("belt", ic_belt),
    ("amulet", ic_amulet), ("ring", ic_ring), ("potion_red", lambda c: ic_potion(c)), ("potion_blue", lambda c: ic_potion(c, BLUE, BLUE_L, BLUE_D)),
    ("gold", ic_gold), ("gem", ic_gem), ("skull", ic_skull), ("unknown", ic_unknown),
    ("bow_short", lambda c: ic_bow(c, False)), ("bow_long", lambda c: ic_bow(c, True)),
    ("javelin", ic_javelin), ("spear", ic_spear), ("glaive", ic_glaive),
    ("shield_wood", ic_shield_wood), ("helm_leather", ic_helm_leather), ("armor_chain", ic_armor_chain),
]


def gen_item_atlas():
    cols = 4
    rows = (len(ICONS) + cols - 1) // cols
    # native 2x atlas: 48x48 cells, drawn 1:1 against 720p screen
    atlas = Canvas(48 * cols, 48 * rows)
    index = {}
    for i, (name, fn) in enumerate(ICONS):
        c = HiCv()
        fn(c)
        c.outline(OUTLINE)
        atlas.blit(c.buf, (i % cols) * 48, (i // cols) * 48)
        index[name] = i
    atlas.save("items/items.png")
    import json
    with open(os.path.join(ART, "items", "items.json"), "w", encoding="utf-8") as f:
        json.dump(index, f, indent=2)
    save_preview(atlas.to_image(), "items.png", 3)


# ------------------------------------------------------------ skill icons

def gen_skill_icons():
    # cleave: sword with a bright arc
    c = Canvas(24, 24)
    # arc
    for a in range(-70, 71, 3):
        r = math.radians(a)
        x = 12 + math.cos(r) * 9.5
        y = 14 + math.sin(r) * 9.5
        col = (255, 245, 220, 255) if abs(a) < 45 else (255, 190, 110, 255)
        c.put(int(round(x)), int(round(y)), col)
        c.put(int(round(x)), int(round(y)) + 1, (200, 140, 80, 255) if abs(a) > 30 else (255, 220, 170, 255))
    weapon_icon(c, (9, 16), (17, 6), bw=2, guard_len=3, grip=2)
    c.outline(OUTLINE)
    c.save("ui/skill_cleave.png")

    # fireball
    c = Canvas(24, 24)
    # tail flames
    for i, (x, y, r, col) in enumerate([(6, 18, 4.2, C("#b8400e")), (8, 16, 4.6, C("#ff6a00")), (10, 15, 4.0, C("#ff9a20")), (12, 13, 3.4, C("#ffc040"))]):
        c.ell(x, y, r, r, col)
    c.ell(14, 11, 5.4, 5.4, C("#b8400e"))
    c.ell(14, 11, 4.4, 4.4, C("#ff6a00"))
    c.ell(14, 11, 3.2, 3.2, C("#ffb020"))
    c.ell(13.5, 10.5, 1.9, 1.9, C("#ffe066"))
    c.ell(13, 10, 0.9, 0.9, (255, 255, 255, 255))
    c.put(3, 13, C("#ff9a20")); c.put(19, 17, C("#ff9a20")); c.put(20, 6, C("#ffd45a")); c.put(5, 8, C("#ff6a00"))
    c.outline(OUTLINE)
    c.save("ui/skill_fireball.png")

    # whirlwind
    c = Canvas(24, 24)
    for k, (rr, col) in enumerate([(10.0, (140, 170, 210, 255)), (9.0, (220, 230, 245, 255)), (7.5, (255, 255, 255, 255))]):
        for a in range(0, 360, 4):
            if (a // 60 + k) % 2 == 0:
                continue
            r = math.radians(a)
            x = 12 + math.cos(r) * rr
            y = 12 + math.sin(r) * rr * 0.85
            c.put(int(round(x)), int(round(y)), col)
    # two blades
    for ang in (30, 210):
        r = math.radians(ang)
        hx, hy = 12 + math.cos(r) * 2, 12 + math.sin(r) * 2
        tx, ty = 12 + math.cos(r) * 9, 12 + math.sin(r) * 9
        c.line(hx, hy, tx, ty, STEEL_L, 2)
        c.line(hx, hy, tx, ty, STEEL, 1)
    c.ell(12, 12, 1.6, 1.6, GOLD_L)
    c.outline(OUTLINE)
    c.save("ui/skill_whirlwind.png")

    # froststep dash skill icon (boots)
    c = Canvas(24, 24)
    ic_boots(c)
    c.outline(OUTLINE)
    c.save("ui/skill_passive.png")


def main():
    gen_item_atlas()
    gen_skill_icons()


if __name__ == "__main__":
    main()
