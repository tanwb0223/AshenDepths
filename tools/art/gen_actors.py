"""Generate all actor sprite sheets (hero + monsters) procedurally.

Sheet conventions (see actors.json):
  rows: 0=down, 1=up, 2=side(right)   [left = flipH in game]
  cols: 0..3 walk cycle, 4..6 attack (windup, strike, recover)
  cell: 32x32 (boss 64x64, bat 24x24 single row)
"""
import math
import json
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from artkit import *  # noqa

OUTLINE = (14, 10, 22, 255)

import numpy as _np


def edge_shade(cv):
    """Native-2x rim shading: 1px top/left light edges, bottom/right shadows + sparse woven speckle."""
    a = cv.a
    op = a[:, :, 3] > 128
    m = _np.ones(a.shape[:2], dtype=_np.float32)
    up = _np.zeros_like(op); up[1:, :] = op[:-1, :]
    dn = _np.zeros_like(op); dn[:-1, :] = op[1:, :]
    lf = _np.zeros_like(op); lf[:, 1:] = op[:, :-1]
    rt = _np.zeros_like(op); rt[:, :-1] = op[:, 1:]
    m[op & ~up] += 0.16
    m[op & ~lf] += 0.07
    m[op & ~dn] -= 0.20
    m[op & ~rt] -= 0.10
    interior = op & up & dn & lf & rt
    yy, xx = _np.indices(op.shape[:2])
    h = (xx * 7 + yy * 13 + (xx // 3) * 5) % 64
    m[interior & (h == 0)] = 0.93
    m[interior & (h == 21)] = 1.06
    for ch in range(3):
        a[:, :, ch] = _np.clip(a[:, :, ch].astype(_np.float32) * m, 0, 255).astype(_np.uint8)
    return cv

BASE_PAL = dict(
    cloth=C("#3d4a66"), cloth_l=C("#5a6d94"), cloth_d=C("#252e45"),
    armor=C("#7a5a38"), armor_l=C("#a67c4c"), armor_d=C("#4b3421"),
    skin=C("#d8a078"), skin_l=C("#f2c49c"), skin_d=C("#9a6a50"),
    metal=C("#9aa0b4"), metal_l=C("#d8dce8"), metal_d=C("#5c6278"),
    wood=C("#6b4a2e"), wood_l=C("#8f6a44"), wood_d=C("#3f2a1a"),
    blade=C("#b8c0d0"), blade_l=C("#eef2ff"), blade_d=C("#707890"),
    eye=C("#ffd45a"),
    boot=C("#3a2a20"), boot_l=C("#5c4232"),
    bone=C("#d6cfb6"), bone_l=C("#f2ecd8"), bone_d=C("#8e8670"),
    hair=C("#3a2a20"),
    cape=C("#5a1a1e"), cape_d=C("#33100f"),
)


def mkpal(**kw):
    p = dict(BASE_PAL)
    p.update(kw)
    return p


class Pen:
    def __init__(self, cv, cx, feet, s):
        self.cv, self.cx, self.feet, self.s = cv, cx, feet, s

    def X(self, v):
        return self.cx + int(round(v * self.s))

    def Y(self, v):
        return self.feet + int(round(v * self.s))

    def rect(self, x0, y0, x1, y1, c):
        self.cv.rect(self.X(x0), self.Y(y0), self.X(x1), self.Y(y1), c)

    def hline(self, x0, x1, y, c):
        self.cv.hline(self.X(x0), self.X(x1), self.Y(y), c)

    def vline(self, x, y0, y1, c):
        self.cv.vline(self.X(x), self.Y(y0), self.Y(y1), c)

    def put(self, x, y, c):
        self.cv.put(self.X(x), self.Y(y), c)

    def line(self, x0, y0, x1, y1, c, thick=1):
        # 2x native redraw: coordinates scale with s, strokes stay fine (thickness scales slower)
        tf = 1.0 + (self.s - 1.0) * 0.32
        self.cv.line(self.X(x0), self.Y(y0), self.X(x1), self.Y(y1), c, thick=max(1, int(round(thick * tf))))

    def ell(self, cx, cy, rx, ry, c):
        self.cv.ell(self.X(cx), self.Y(cy), rx * self.s, ry * self.s, c)

    def ell_outline(self, cx, cy, rx, ry, c):
        self.cv.ell_outline(self.X(cx), self.Y(cy), rx * self.s, ry * self.s, c)


# ---------------------------------------------------------------- weapons

def draw_blade(P, pal, H, T, kind="sword", s=1.0):
    """Draw a bladed weapon from hand H to tip T."""
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    if L < 0.001:
        return
    ux, uy = dx / L, dy / L
    px_, py_ = -uy, ux  # perpendicular

    if kind == "greatsword":
        blade_w = 3
    else:
        blade_w = 2

    # blade: dark edge, main, light edge
    P.line(H[0] + ux * 2, H[1] + uy * 2, T[0], T[1], pal["blade"], thick=blade_w)
    P.line(H[0] + ux * 2 - px_ * 0.5, H[1] + uy * 2 - py_ * 0.5, T[0] - px_ * 0.5, T[1] - py_ * 0.5,
           pal["blade_l"], thick=1)
    P.line(H[0] + ux * 2 + px_ * 0.9, H[1] + uy * 2 + py_ * 0.9, T[0] + px_ * 0.9, T[1] + py_ * 0.9,
           pal["blade_d"], thick=1)
    # tip highlight
    P.put(round(T[0]), round(T[1]), pal["blade_l"])

    # crossguard
    g = 2.6 if kind != "greatsword" else 4.0
    P.line(H[0] - px_ * g, H[1] - py_ * g, H[0] + px_ * g, H[1] + py_ * g, pal["metal_l"], thick=1)
    # grip behind hand
    P.line(H[0] - ux * 0.5, H[1] - uy * 0.5, H[0] - ux * 3.2, H[1] - uy * 3.2, pal["wood_d"], thick=1)
    # pommel
    P.put(round(H[0] - ux * 3.6), round(H[1] - uy * 3.6), pal["metal_l"])


def draw_axe(P, pal, H, T):
    dx, dy = T[0] - H[0], T[1] - H[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    px_, py_ = -uy, ux
    # handle from below hand to near tip
    P.line(H[0] - ux * 3, H[1] - uy * 3, H[0] + ux * (L - 2), H[1] + uy * (L - 2), pal["wood"], thick=2)
    P.line(H[0] - ux * 3, H[1] - uy * 3, H[0] + ux * (L - 2), H[1] + uy * (L - 2), pal["wood_l"], thick=1)
    # axe head: crescent near the tip, on one side
    hx, hy = H[0] + ux * (L - 4), H[1] + uy * (L - 4)
    tipx, tipy = hx + px_ * 5, hy + py_ * 5
    # filled head polygon
    pts = [
        (hx - ux * 1.5, hy - uy * 1.5),
        (hx + ux * 3.0, hy + uy * 3.0),
        (tipx + ux * 3.0, tipy + uy * 3.0),
        (tipx - ux * 1.0, tipy - uy * 1.0),
    ]
    P.cv.poly([(P.X(a), P.Y(b)) for a, b in pts], pal["metal"])
    # cutting edge
    P.line(tipx + ux * 2.6, tipy + uy * 2.6, tipx - ux * 1.2, tipy - uy * 1.2, pal["metal_l"], thick=1)
    # inner shadow
    P.line(hx - ux * 1.0, hy - uy * 1.0, hx + ux * 2.6, hy + uy * 2.6, pal["metal_d"], thick=1)
    P.put(round(H[0] - ux * 3.4), round(H[1] - uy * 3.4), pal["metal_l"])


def draw_staff(P, pal, H, T, bottom=(0, 0)):
    # shaft from bottom to T
    P.line(bottom[0], bottom[1], T[0], T[1], pal["wood"], thick=2)
    P.line(bottom[0] - 0.5, bottom[1], T[0] - 0.5, T[1], pal["wood_l"], thick=1)
    # orb at tip
    ox, oy = T[0], T[1]
    P.ell(ox, oy, 2.2, 2.2, pal["eye"])
    P.ell(ox - 0.4, oy - 0.4, 1.0, 1.0, pal["blade_l"] if "blade_l" in pal else pal["metal_l"])
    # claw prongs
    P.put(round(ox - 2.4), round(oy + 1), pal["metal_d"])
    P.put(round(ox + 2.4), round(oy + 1), pal["metal_d"])
    P.put(round(ox), round(oy - 2.6), pal["metal_d"])


def draw_bow(P, pal, H, T, frame_pull=0, side=True):
    """Bow held in front. H = hand, T = tip (upper)."""
    # bow limbs: vertical arc bulging forward (+x)
    top = (H[0] + 1.5, H[1] - 10)
    bot = (H[0] + 1.5, H[1] + 7)
    mid = (H[0] + 5.0, H[1] - 1.5)
    P.line(top[0], top[1], mid[0], mid[1], pal["wood_l"], thick=1)
    P.line(mid[0], mid[1], bot[0], bot[1], pal["wood"], thick=1)
    # string
    P.line(top[0], top[1], bot[0], bot[1], (200, 200, 210, 255), thick=1)
    if frame_pull:
        # arrow nocked
        P.line(H[0] - 1, H[1] - 2, H[0] + 6, H[1] - 2, pal["wood_l"], thick=1)
        P.put(round(H[0] + 7), round(H[1] - 2), pal["metal_l"])


# ---------------------------------------------------------------- head

def draw_head(P, pal, cfg, facing, hy):
    """facing: 0 down, 1 up, 2 side(right). hy = top row (local)."""
    head = cfg["head"]
    eye = pal["eye"]
    dark_face = (14, 10, 20, 255)

    if head == "hood":
        rows = [(hy, -3, 3), (hy + 1, -4, 4)] + [(hy + k, -5, 5) for k in range(2, 10)] + [(hy + 10, -4, 4)]
        for yy, x0, x1 in rows:
            P.hline(x0, x1, yy, pal["cloth"])
        # shading
        for yy in range(hy + 2, hy + 10):
            P.put(-5, yy, pal["cloth_l"])
            P.put(5, yy, pal["cloth_d"])
            P.put(4, yy, pal["cloth_d"])
        P.hline(-2, 1, hy, pal["cloth_l"])
        P.hline(-3, 0, hy + 1, pal["cloth_l"])
        if facing == 0:
            P.rect(-3, hy + 3, 3, hy + 9, dark_face)
            ey = hy + 6
            P.rect(-2, ey, -1, ey, eye)
            P.rect(1, ey, 2, ey, eye)
            # hood rim highlight around face
            P.vline(-4, hy + 3, hy + 9, pal["cloth_l"])
        elif facing == 1:
            P.vline(0, hy + 2, hy + 9, pal["cloth_d"])
            P.vline(-1, hy + 3, hy + 8, pal["cloth_l"])
        else:
            P.rect(1, hy + 3, 4, hy + 9, dark_face)
            P.rect(2, hy + 6, 3, hy + 6, eye)
            P.vline(0, hy + 3, hy + 9, pal["cloth_l"])

    elif head == "skull":
        # cranium
        P.hline(-3, 3, hy, pal["bone"])
        for yy in range(hy + 1, hy + 7):
            P.hline(-4, 4, yy, pal["bone"])
        P.hline(-3, 3, hy + 7, pal["bone_d"])
        # shading
        P.hline(-2, 0, hy, pal["bone_l"])
        for yy in range(hy + 1, hy + 6):
            P.put(-4, yy, pal["bone_l"])
            P.put(4, yy, pal["bone_d"])
            P.put(3, yy, pal["bone_d"])
        # jaw
        P.rect(-3, hy + 8, 3, hy + 10, pal["bone"])
        P.hline(-3, 3, hy + 10, pal["bone_d"])
        if facing != 1:
            if facing == 0:
                # eye sockets
                P.rect(-3, hy + 3, -1, hy + 5, dark_face)
                P.rect(1, hy + 3, 3, hy + 5, dark_face)
                P.put(-2, hy + 5, eye)
                P.put(2, hy + 5, eye)
                P.put(0, hy + 6, dark_face)
                # teeth
                P.vline(-2, hy + 8, hy + 9, dark_face)
                P.vline(0, hy + 8, hy + 9, dark_face)
                P.vline(2, hy + 8, hy + 9, dark_face)
            else:
                P.rect(1, hy + 3, 3, hy + 5, dark_face)
                P.put(3, hy + 5, eye)
                P.rect(-1, hy + 8, 3, hy + 9, dark_face)
                P.put(3, hy + 8, pal["bone_l"])
                P.put(3, hy + 9, pal["bone_l"])
        else:
            # back of skull: crack
            P.line(-1, hy + 2, 1, hy + 5, pal["bone_d"], thick=1)

    elif head == "helm":
        P.hline(-3, 3, hy, pal["metal"])
        for yy in range(hy + 1, hy + 8):
            P.hline(-5, 5, yy, pal["metal"])
        P.hline(-4, 4, hy + 8, pal["metal_d"])
        P.rect(-4, hy + 9, 4, hy + 10, pal["metal_d"])
        # shading
        P.hline(-2, 1, hy, pal["metal_l"])
        for yy in range(hy + 1, hy + 7):
            P.put(-5, yy, pal["metal_l"])
            P.put(-4, yy, pal["metal_l"])
            P.put(5, yy, pal["metal_d"])
            P.put(4, yy, pal["metal_d"])
        # crest
        P.rect(-1, hy - 1, 0, hy + 6, pal.get("trim", pal["armor"]))
        P.put(-1, hy - 1, pal.get("trim_l", pal["armor_l"]))
        if facing == 0:
            P.rect(-4, hy + 4, 4, hy + 5, dark_face)
            P.rect(-3, hy + 4, -2, hy + 4, eye)
            P.rect(2, hy + 4, 3, hy + 4, eye)
            P.vline(0, hy + 6, hy + 10, pal["metal_d"])
            P.put(-3, hy + 7, dark_face)
            P.put(3, hy + 7, dark_face)
        elif facing == 2:
            P.rect(1, hy + 4, 4, hy + 5, dark_face)
            P.rect(2, hy + 4, 3, hy + 4, eye)
            P.vline(0, hy + 6, hy + 10, pal["metal_d"])
        else:
            P.vline(0, hy + 1, hy + 10, pal["metal_d"])

    elif head == "horned":
        draw_head(P, pal, dict(cfg, head="helm"), facing, hy)
        # horns
        for sgn in (-1, 1):
            bx = sgn * 5
            P.line(bx, hy + 3, sgn * 7, hy + 1, pal["bone"], thick=2)
            P.line(sgn * 7, hy + 1, sgn * 7, hy - 2, pal["bone_l"], thick=1)
            P.put(sgn * 8, hy - 2, pal["bone_l"])

    elif head == "golem":
        # blocky stone head
        P.rect(-4, hy + 1, 4, hy + 9, pal["metal"])
        P.rect(-4, hy + 1, -4, hy + 9, pal["metal_l"])
        P.rect(3, hy + 1, 4, hy + 9, pal["metal_d"])
        P.hline(-3, 2, hy + 1, pal["metal_l"])
        P.hline(-4, 4, hy, pal["metal_d"])
        if facing != 1:
            if facing == 0:
                P.rect(-3, hy + 4, -2, hy + 5, dark_face)
                P.rect(1, hy + 4, 2, hy + 5, dark_face)
                P.put(-3, hy + 5, eye)
                P.put(2, hy + 5, eye)
                P.hline(-2, 2, hy + 8, pal["metal_d"])
                P.put(-1, hy + 8, eye)
                P.put(1, hy + 8, eye)
                # cracks
                P.line(-4, hy + 2, -1, hy + 3, pal["metal_d"], thick=1)
            else:
                P.rect(1, hy + 4, 3, hy + 5, dark_face)
                P.put(3, hy + 5, eye)
                P.line(-4, hy + 2, -1, hy + 3, pal["metal_d"], thick=1)
        else:
            P.line(-2, hy + 3, 2, hy + 7, pal["metal_d"], thick=1)

    elif head == "bare":  # ghoul
        # head slightly forward/low
        P.rect(-4, hy + 2, 4, hy + 9, pal["skin"])
        P.hline(-3, 3, hy + 1, pal["skin"])
        P.rect(-4, hy + 2, -3, hy + 8, pal["skin_l"])
        P.rect(3, hy + 3, 4, hy + 9, pal["skin_d"])
        # hair tuft
        P.hline(-3, 2, hy + 1, pal["hair"])
        P.rect(-4, hy + 2, -3, hy + 3, pal["hair"])
        if facing != 1:
            if facing == 0:
                P.rect(-3, hy + 5, -2, hy + 5, dark_face)
                P.rect(1, hy + 5, 2, hy + 5, dark_face)
                P.put(-2, hy + 5, eye)
                P.put(2, hy + 5, eye)
                # mouth with fangs
                P.rect(-2, hy + 8, 2, hy + 9, dark_face)
                P.put(-2, hy + 8, pal["bone_l"])
                P.put(2, hy + 8, pal["bone_l"])
            else:
                P.rect(1, hy + 5, 3, hy + 5, dark_face)
                P.put(3, hy + 5, eye)
                P.rect(1, hy + 8, 4, hy + 9, dark_face)
                P.put(4, hy + 8, pal["bone_l"])
        else:
            P.line(-1, hy + 2, 1, hy + 5, pal["hair"], thick=1)


# ---------------------------------------------------------------- body

def draw_leg(P, pal, cfg, xc, lift, bob):
    style = cfg.get("leg_style", "pants")
    top = -8 + bob
    bot = -lift
    if style == "bone":
        P.rect(xc - 1, top, xc, bot - 2, pal["bone_d"])
        P.rect(xc - 1, top, xc, top + 1, pal["bone"])
        P.rect(xc - 2, bot - 2, xc + 1, bot, pal["bone"])
        P.rect(xc - 2, bot - 2, xc - 1, bot - 1, pal["bone_l"])
    elif style == "armor":
        P.rect(xc - 2, top, xc + 1, bot - 3, pal["metal_d"])
        P.rect(xc - 2, top, xc - 2, bot - 3, pal["metal"])
        P.rect(xc - 2, bot - 2, xc + 1, bot, pal["boot"])
        P.rect(xc - 2, bot - 2, xc - 1, bot - 1, pal["boot_l"])
    elif style == "skin":
        P.rect(xc - 2, top, xc + 1, bot - 2, pal["skin_d"])
        P.rect(xc - 2, top, xc - 2, bot - 2, pal["skin"])
        P.rect(xc - 2, bot - 1, xc + 1, bot, pal["skin_d"])
    else:
        P.rect(xc - 2, top, xc + 1, bot - 3, pal["cloth_d"])
        P.rect(xc - 2, top, xc - 2, bot - 3, pal["cloth"])
        P.rect(xc - 2, bot - 2, xc + 1, bot, pal["boot"])
        P.rect(xc - 2, bot - 2, xc - 1, bot - 1, pal["boot_l"])


def draw_torso(P, pal, cfg, top, bot, w, side):
    body = cfg["body"]
    if body == "robe":
        hem = -1
        for y in range(top, hem + 1):
            t = (y - top) / float(hem - top)
            half = int(round((5 + w) + t * 4))
            P.hline(-half, half, y, pal["cloth"])
            P.put(-half, y, pal["cloth_l"])
            P.put(-half + 1, y, pal["cloth_l"])
            P.put(half, y, pal["cloth_d"])
            P.put(half - 1, y, pal["cloth_d"])
        P.hline(-9 - w + w, 9, hem, pal["cloth_d"])
        # trim / belt
        P.hline(-6, 6, -11 + (top + 20), pal.get("trim", pal["armor"]))
        P.put(-1, -11 + (top + 20), pal["armor_l"])
        P.put(0, -11 + (top + 20), pal["armor_l"])
        if not side:
            P.rect(-1, -9 + (top + 20), 1, hem - 1, pal["cloth_d"])
            P.rect(-1, -9 + (top + 20), 0, hem - 1, pal["cloth"])
        else:
            P.vline(2, top + 2, hem - 2, pal["cloth_d"])
        # sleeves hint
        P.hline(-6, 6, top, pal["cloth_l"])
    elif body == "ribs":
        P.rect(-5 - w, top, 5 + w, bot, pal["bone_d"])
        P.vline(0, top, bot, pal["bone"])
        for ry in range(top + 2, bot - 1, 3):
            P.rect(-5 - w, ry, -1, ry + 1, pal["bone"])
            P.rect(1, ry, 5 + w, ry + 1, pal["bone"])
            P.put(-5 - w, ry, pal["bone_l"])
            P.put(5 + w, ry + 1, pal["bone_d"])
        P.rect(-6 - w, top - 1, 6 + w, top, pal["bone"])
        P.hline(-6 - w, -4, top - 1, pal["bone_l"])
        # rags on hips
        P.rect(-5 - w, bot - 2, 5 + w, bot, pal["cloth"])
        P.rect(-5 - w, bot - 2, -3, bot, pal["cloth_d"])
        P.rect(3, bot - 2, 5 + w, bot, pal["cloth_d"])
        if side:
            P.vline(2, top + 1, bot - 3, pal["bone_d"])
    elif body == "skin":
        P.rect(-5 - w, top, 5 + w, bot, pal["skin"])
        P.rect(-5 - w, top, -4 - w, bot, pal["skin_l"])
        P.rect(4 + w, top, 5 + w, bot, pal["skin_d"])
        for ry in (top + 4, top + 7):
            P.hline(-3, 2, ry, pal["skin_d"])
        P.rect(-5 - w, bot - 2, 5 + w, bot, pal["cloth_d"])
        P.rect(-2, bot - 2, 2, bot, pal["cloth"])
        if side:
            P.vline(3, top + 2, bot - 3, pal["skin_d"])
    else:  # armor / plate
        base = pal["armor"] if body == "armor" else pal["metal"]
        lt = pal["armor_l"] if body == "armor" else pal["metal_l"]
        dk = pal["armor_d"] if body == "armor" else pal["metal_d"]
        hw = 5 + w
        P.rect(-hw, top, hw, bot, base)
        P.rect(-hw, top, -hw, bot, lt)
        P.rect(-hw + 1, top, -hw + 1, bot, lt)
        P.rect(hw - 1, top, hw, bot, dk)
        P.hline(-hw + 1, hw - 1, bot, dk)
        if body == "plate":
            P.rect(-3, top + 2, 2, top + 2, lt)
            P.vline(0, top + 1, bot - 1, dk)
            P.hline(-hw + 1, hw - 1, top, lt)
            # rune glow on chest
            if cfg.get("rune"):
                P.put(-2, top + 4, pal["eye"])
                P.put(2, top + 4, pal["eye"])
                P.put(0, top + 5, pal["eye"])
        else:
            P.hline(-hw + 1, hw - 1, top, lt)
            P.vline(0, top + 1, bot - 2, dk)
        # belt
        P.rect(-hw, -11 + (top + 20), hw, -10 + (top + 20), pal["boot"])
        P.rect(-1, -11 + (top + 20), 1, -10 + (top + 20), pal["metal_l"])
        if cfg.get("tabard"):
            P.rect(-2, top, 2, bot - 2, pal["cloth"])
            P.rect(-2, top, -2, bot - 2, pal["cloth_l"])
            P.rect(2, top, 2, bot - 2, pal["cloth_d"])
            P.put(0, top + 3, pal["armor_l"])


# ---------------------------------------------------------------- full humanoid

def draw_humanoid(cv, cx, feet, cfg, dirn, pose, frame):
    s = cfg.get("s", 1.0)
    P = Pen(cv, cx, feet, s)
    pal = cfg["pal"]
    head = cfg["head"]
    weapon = cfg["weapon"]
    offhand = cfg.get("offhand", "none")
    hunch = cfg.get("hunch", False)
    bulky = cfg.get("bulky", False)
    side = (dirn == 2)
    facing = dirn

    bob = 0
    lift_l = lift_r = 0
    atk = -1
    if pose == "walk":
        if frame == 1:
            bob = -1
            lift_l = 2
        elif frame == 3:
            bob = -1
            lift_r = 2
    elif pose == "attack":
        atk = frame
        if frame == 1:
            bob = 1

    w = 2 if bulky else 0
    top = (-20 if not hunch else -18) + bob
    bot = -8 + bob

    # ---- cape ----
    if cfg.get("cape"):
        ct = -21 + bob
        for y in range(ct, 1):
            t = (y - ct) / float(1 - ct)
            half = int(round((6 + w) + t * 3))
            P.hline(-half, half, y, pal["cape"])
            P.put(-half, y, pal["cape_d"])
            P.put(half, y, pal["cape_d"])
        for y in range(ct + 2, 0, 4):
            P.hline(-4 - w, 4 + w, y, pal["cape_d"])
        P.hline(-(9 + w), 9 + w, 0, pal["cape_d"])

    # ---- legs ----
    if cfg.get("legs", True):
        if side:
            fx, bx, fl, bl = 2, -2, 0, 0
            if pose == "walk":
                if frame == 1:
                    fx, bx = 3, -2
                elif frame == 2:
                    fx, bx = 2, -1
                elif frame == 3:
                    fx, bx = 1, -3
                    bl = 2
            elif pose == "attack":
                fx = 3 if frame >= 1 else 2
                bx = -3 if frame >= 1 else -2
            draw_leg(P, pal, cfg, bx, bl, bob)
            draw_leg(P, pal, cfg, fx, fl, bob)
        else:
            draw_leg(P, pal, cfg, -3, lift_l, bob)
            draw_leg(P, pal, cfg, 3, lift_r, bob)

    # ---- torso ----
    draw_torso(P, pal, cfg, top, bot, w, side)

    # ---- pauldrons ----
    if cfg.get("pauldrons"):
        pw = 8 + w
        hw = 5 + w
        for sgn in (-1, 1):
            x0 = sgn * (hw + 1)
            x1 = sgn * pw
            P.rect(min(x0, x1), top - 1, max(x0, x1), top + 1, pal["metal"])
            P.rect(min(x0, x1), top - 1, max(x0, x1), top - 1, pal["metal_l"])
            P.rect(min(x0, x1), top + 1, max(x0, x1), top + 1, pal["metal_d"])
            P.put(sgn * pw, top, pal["metal_l"])

    # ---- back arm (non weapon) ----
    arm_dy = 0
    if pose == "walk":
        arm_dy = -1 if frame == 1 else (1 if frame == 3 else 0)
    if side:
        # far arm mostly hidden
        pass
    else:
        ax = -(8 + w)
        sleeve = pal["cloth_d"] if cfg.get("sleeves", True) else pal["armor"]
        P.rect(ax, top + 1 + arm_dy, ax + 2, -10 + bob + arm_dy, sleeve)
        P.vline(ax, top + 1 + arm_dy, -10 + bob + arm_dy, pal["cloth"] if cfg.get("sleeves", True) else pal["armor_l"])
        P.rect(ax, -9 + bob + arm_dy, ax + 2, -9 + bob + arm_dy, pal["metal_d"] if cfg.get("gauntlets", True) else pal["skin"])

    # ---- offhand (shield) ----
    if offhand == "shield":
        if side:
            sx, sy = -6, -14 + bob
            P.ell(sx, sy, 3.2, 5.5, pal["wood"])
            P.ell_outline(sx, sy, 3.2, 5.5, pal["metal_d"])
            P.ell(sx, sy, 1.0, 1.0, pal["metal"])
            P.put(round(sx - 1), round(sy - 3), pal["metal_l"])
        else:
            sx, sy = -(8 + w), -13 + bob
            P.ell(sx, sy, 3.6, 6.0, pal["wood"])
            P.ell_outline(sx, sy, 3.6, 6.0, pal["metal_d"])
            P.ell_outline(sx, sy, 2.6, 5.0, pal["wood_d"])
            P.ell(sx, sy, 1.1, 1.2, pal["metal"])
            P.put(round(sx - 1), round(sy - 4), pal["metal_l"])
            P.put(round(sx - 2), round(sy - 2), pal["wood_l"])
            P.put(round(sx + 1), round(sy + 2), pal["wood_d"])

    # ---- head ----
    hy = (-29 if not hunch else -25) + bob
    draw_head(P, pal, cfg, facing, hy)

    # ---- weapon + weapon arm ----
    hw = 5 + w
    if side:
        S = (2 + w, top + 2)
    else:
        S = (hw + 2, top + 2)
    rest_h = (4 if side else 9 + w, -12 + bob)
    rest_t = (5 if side else 9 + w, -26 + bob)
    H, T = rest_h, rest_t
    if atk == 0:  # windup
        if side:
            H, T = (1, -18 + bob), (-11, -27 + bob)
        else:
            H, T = (7 + w, -21 + bob), (-1, -34 + bob)
    elif atk == 1:  # strike
        if side:
            H, T = (3, -14 + bob), (21, -13 + bob)
        else:
            H, T = (5 + w, -13 + bob), (8 + w, 3)
    elif atk == 2:  # recover
        if side:
            H, T = (3, -12 + bob), (17, -4 + bob)
        else:
            H, T = (6 + w, -12 + bob), (12 + w, 0)

    # draw arm from shoulder to hand (weapon arm)
    sleeve = pal["cloth_d"] if cfg.get("sleeves", True) else pal["armor"]
    sleeve_l = pal["cloth"] if cfg.get("sleeves", True) else pal["armor_l"]
    arm_col = sleeve if not cfg.get("bare_arms") else pal["skin"]
    arm_col_l = sleeve_l if not cfg.get("bare_arms") else pal["skin_l"]
    if weapon == "none":
        # no weapon: draw a normal arm hanging at the side
        if side:
            P.line(S[0], S[1], H[0], H[1], arm_col, thick=2)
            P.line(S[0] - 0.5, S[1] - 0.5, H[0] - 0.5, H[1] - 0.5, arm_col_l, thick=1)
            P.rect(round(H[0]), round(H[1]), round(H[0]) + 1, round(H[1]) + 1, pal["metal_d"] if cfg.get("gauntlets", True) else pal["skin"])
        else:
            ax = hw + 3
            P.rect(ax, top + 1 + arm_dy, ax + 2, -10 + bob + arm_dy, arm_col)
            P.vline(ax, top + 1 + arm_dy, -10 + bob + arm_dy, arm_col_l)
            P.rect(ax, -9 + bob + arm_dy, ax + 2, -9 + bob + arm_dy, pal["metal_d"] if cfg.get("gauntlets", True) else pal["skin"])
    else:
        P.line(S[0], S[1], H[0], H[1], arm_col, thick=2)
        P.line(S[0] - 0.5, S[1] - 0.5, H[0] - 0.5, H[1] - 0.5, arm_col_l, thick=1)

    if weapon in ("sword", "greatsword"):
        draw_blade(P, pal, H, T, weapon)
    elif weapon == "axe":
        draw_axe(P, pal, H, T)
    elif weapon == "staff":
        draw_staff(P, pal, H, T, bottom=(H[0], 0))
    elif weapon == "bow":
        draw_bow(P, pal, H, T, frame_pull=(atk == 1), side=side)
    elif weapon == "claw":
        # claw fingers at hand
        P.line(H[0], H[1], H[0] + 2, H[1] + 2, pal["bone_l"], thick=1)
        P.line(H[0] + 1, H[1], H[0] + 3, H[1] + 1, pal["bone_l"], thick=1)
        P.line(H[0], H[1] + 1, H[0] + 1, H[1] + 3, pal["bone_l"], thick=1)

    # hand on top of grip
    if weapon != "none":
        P.rect(round(H[0]), round(H[1]), round(H[0]) + 1, round(H[1]) + 1,
               pal["metal_d"] if cfg.get("gauntlets", True) else pal["skin"])

    # side view: extra front arm for shield/bow
    if side and offhand == "shield":
        pass


# ---------------------------------------------------------------- configs

def hero_cfg():
    return dict(
        s=1.0, head="hood", body="armor", weapon="sword", offhand="shield",
        legs=True, leg_style="pants", pauldrons=True, tabard=True,
        pal=mkpal(
            cloth=C("#39496b"), cloth_l=C("#566d96"), cloth_d=C("#232d46"),
            armor=C("#7a5636"), armor_l=C("#a67c4c"), armor_d=C("#4b3421"),
            metal=C("#9aa0b4"), metal_l=C("#d8dce8"), metal_d=C("#5c6278"),
            eye=C("#ffd45a"),
        ),
    )


def skeleton_cfg(archer=False):
    pal = mkpal(
        bone=C("#d6cfb6"), bone_l=C("#f2ecd8"), bone_d=C("#8e8670"),
        cloth=C("#6a5642"), cloth_l=C("#8a7258"), cloth_d=C("#463628"),
        metal=C("#8f7f6a"), metal_l=C("#c2b092"), metal_d=C("#54483c"),
        blade=C("#9a8f80"), blade_l=C("#d0c4ae"), blade_d=C("#5c5348"),
        eye=C("#ff5a36"), boot=C("#4a3e30"), boot_l=C("#6a5a44"),
        wood=C("#6b4a2e"), wood_l=C("#8f6a44"), wood_d=C("#3f2a1a"),
    )
    return dict(
        s=1.0, head="skull", body="ribs", weapon="bow" if archer else "sword",
        offhand="none", legs=True, leg_style="bone", sleeves=False,
        gauntlets=False, hands_skin=False, pal=pal,
    )


def ghoul_cfg():
    pal = mkpal(
        skin=C("#7a9a62"), skin_l=C("#a6c486"), skin_d=C("#47603a"),
        cloth=C("#5a3a2a"), cloth_l=C("#7a5238"), cloth_d=C("#38241a"),
        hair=C("#2c211a"), eye=C("#ffe066"), bone=C("#e6dcbc"), bone_l=C("#fff6dc"),
        boot=C("#3a2a20"), boot_l=C("#4a3626"),
    )
    return dict(
        s=1.0, head="bare", body="skin", weapon="claw", offhand="none",
        legs=True, leg_style="skin", hunch=True, sleeves=False, bare_arms=True,
        gauntlets=False, pal=pal,
    )


def shaman_cfg():
    pal = mkpal(
        cloth=C("#8a2a2e"), cloth_l=C("#bc4448"), cloth_d=C("#4c161c"),
        armor=C("#c9a24a"), armor_l=C("#f0d27a"), armor_d=C("#7a5c22"),
        skin=C("#c9b8a6"), skin_l=C("#e8d8c6"), skin_d=C("#8c7a68"),
        eye=C("#ff8a3c"), wood=C("#5a3a22"), wood_l=C("#7e5636"), wood_d=C("#33200f"),
        metal=C("#8a8a9c"), metal_l=C("#c0c0d0"), metal_d=C("#4c4c5c"),
        blade_l=C("#ffe9a8"),
    )
    return dict(
        s=1.0, head="hood", body="robe", weapon="staff", offhand="none",
        legs=False, sleeves=True, gauntlets=False, hands_skin=True, pal=pal,
    )


def golem_cfg():
    pal = mkpal(
        metal=C("#6a6a7c"), metal_l=C("#9292aa"), metal_d=C("#3e3e4e"),
        armor=C("#4a4a5c"), armor_l=C("#6a6a80"), armor_d=C("#2e2e3a"),
        eye=C("#ff9a3c"), cloth=C("#3a3a4a"), cloth_l=C("#55556a"), cloth_d=C("#262632"),
        boot=C("#33333f"), boot_l=C("#4a4a58"),
        bone=C("#8a8a98"), bone_l=C("#b0b0c0"), bone_d=C("#55555f"),
        skin=C("#6a6a7c"), skin_l=C("#9292aa"), skin_d=C("#3e3e4e"),
    )
    return dict(
        s=1.32, head="golem", body="plate", weapon="none", offhand="none",
        legs=True, leg_style="armor", pauldrons=True, bulky=True, rune=True,
        sleeves=False, bare_arms=True, gauntlets=False, pal=pal,
    )


def boss_cfg():
    pal = mkpal(
        metal=C("#4c4c66"), metal_l=C("#7a7a98"), metal_d=C("#24243a"),
        armor=C("#3a3a52"), armor_l=C("#585878"), armor_d=C("#222236"),
        eye=C("#ff8a2c"), bone=C("#d8cfb8"), bone_l=C("#f4ecd8"), bone_d=C("#8a826c"),
        blade=C("#ff9a3c"), blade_l=C("#ffe066"), blade_d=C("#b8400e"),
        cape=C("#5c1a1e"), cape_d=C("#32100f"),
        boot=C("#2a2a3a"), boot_l=C("#44445a"),
        cloth=C("#6a1e22"), cloth_l=C("#8e2c30"), cloth_d=C("#3a1014"),
        trim=C("#ff9a3c"), trim_l=C("#ffe066"),
    )
    return dict(
        s=1.8, head="horned", body="plate", weapon="greatsword", offhand="none",
        legs=True, leg_style="armor", pauldrons=True, cape=True, bulky=True, rune=True,
        sleeves=False, gauntlets=True, pal=pal,
    )


# ---------------------------------------------------------------- bat

def draw_bat(frame, attack=False):
    """Hi-res (48x48) bat with membrane wings, ribs and shaded body."""
    cv = Canvas(48, 48)
    pal = dict(body=C("#4a3a5e"), body_l=C("#746090"), body_hi=C("#9a86b8"), body_d=C("#2a2038"),
               wing=C("#362a48"), wing_l=C("#5a4678"), wing_d=C("#221a30"),
               bone=C("#6e5a86"), eye=C("#ff5a36"), eye_l=C("#ffd0b0"), fang=C("#efeadf"))
    cx, cy = 24, 24
    # wings (membrane + ribs)
    if not attack:
        up = (frame == 0)
        for sgn in (-1, 1):
            if up:
                tip = (cx + sgn * 20, cy - 16)
                pts = [(cx + sgn * 4, cy - 2), tip, (cx + sgn * 18, cy - 4),
                       (cx + sgn * 15, cy + 1), (cx + sgn * 10, cy + 2)]
                cv.poly(pts, pal["wing"])
                cv.line(cx + sgn * 4, cy - 2, tip[0], tip[1], pal["wing_l"], 2)
                cv.line(cx + sgn * 4, cy - 1, tip[0], tip[1] + 1, pal["wing_d"], 1)
                cv.line(cx + sgn * 12, cy - 4, cx + sgn * 18, cy - 2, pal["bone"], 1)
                cv.line(cx + sgn * 10, cy + 1, cx + sgn * 14, cy - 3, pal["wing_d"], 1)
                cv.put(cx + sgn * 11, cy - 8, pal["wing_l"])
                cv.put(cx + sgn * 9, cy - 11, pal["wing_l"])
            else:
                tip = (cx + sgn * 20, cy + 8)
                pts = [(cx + sgn * 4, cy), tip, (cx + sgn * 16, cy + 14),
                       (cx + sgn * 11, cy + 12), (cx + sgn * 8, cy + 6)]
                cv.poly(pts, pal["wing"])
                cv.line(cx + sgn * 4, cy, tip[0], tip[1], pal["wing_l"], 2)
                cv.line(cx + sgn * 4, cy + 1, tip[0], tip[1] + 1, pal["wing_d"], 1)
                cv.line(cx + sgn * 12, cy + 6, cx + sgn * 17, cy + 12, pal["bone"], 1)
                cv.line(cx + sgn * 9, cy + 6, cx + sgn * 12, cy + 10, pal["wing_d"], 1)
    else:
        for sgn in (-1, 1):
            tip = (cx + sgn * 22, cy - 8)
            pts = [(cx + sgn * 4, cy - 2), tip, (cx + sgn * 20, cy + 4),
                   (cx + sgn * 12, cy + 5), (cx + sgn * 7, cy + 2)]
            cv.poly(pts, pal["wing"])
            cv.line(cx + sgn * 4, cy - 2, tip[0], tip[1], pal["wing_l"], 2)
            cv.line(cx + sgn * 4, cy - 1, tip[0], tip[1] + 1, pal["wing_d"], 1)
            cv.line(cx + sgn * 7, cy - 1, cx + sgn * 19, cy - 5, pal["bone"], 1)
            cv.line(pts[2][0], pts[2][1], cx + sgn * 14, cy + 2, pal["wing_d"], 1)
    # body: layered ellipses for round shading
    cv.ell(cx, cy, 8.2, 8.8, pal["body_d"])
    cv.ell(cx, cy, 7.2, 7.8, pal["body"])
    cv.ell(cx - 1.2, cy - 1.4, 5.2, 5.6, pal["body_l"])
    cv.ell(cx - 2.0, cy - 2.4, 2.8, 3.0, pal["body_hi"])
    # ears
    for sgn in (-1, 1):
        cv.poly([(cx + sgn * 4, cy - 5), (cx + sgn * 8, cy - 12), (cx + sgn * 8, cy - 4)], pal["body_d"])
        cv.line(cx + sgn * 5, cy - 6, cx + sgn * 7, cy - 10, pal["body_l"], 1)
    # eyes
    for sgn in (-1, 1):
        ex = cx + sgn * 3
        cv.rect(ex - 1, cy - 2, ex + 1, cy, pal["eye"])
        cv.put(ex, cy - 1, pal["eye_l"])
    # fangs
    if attack:
        cv.put(cx - 1, cy + 3, pal["fang"]); cv.put(cx + 1, cy + 3, pal["fang"])
        cv.put(cx - 1, cy + 4, pal["fang"]); cv.put(cx + 1, cy + 4, pal["fang"])
        cv.put(cx, cy + 4, (255, 255, 255, 255))
    else:
        cv.put(cx - 2, cy + 4, pal["fang"]); cv.put(cx + 2, cy + 4, pal["fang"])
    edge_shade(cv)
    cv.outline((14, 10, 22, 255))
    return cv


# ---------------------------------------------------------------- sheets

def build_sheet(cfg, cell=32, cx=None, feet=None, rows=3, walk_frames=4, attack_frames=3):
    cols = max(walk_frames, 0) + attack_frames
    cx = cell // 2 if cx is None else cx
    feet = cell - 2 if feet is None else feet
    frames = []
    for dirn in range(rows):
        for f in range(walk_frames):
            cv = Canvas(cell, cell)
            draw_humanoid(cv, cx, feet, cfg, dirn, "walk", f)
            edge_shade(cv)
            cv.outline(cfg.get("outline", OUTLINE))
            frames.append(cv)
        for f in range(attack_frames):
            cv = Canvas(cell, cell)
            draw_humanoid(cv, cx, feet, cfg, dirn, "attack", f)
            edge_shade(cv)
            cv.outline(cfg.get("outline", OUTLINE))
            frames.append(cv)
    return sheet(frames, cols, rows, cell, cell)


def main():
    actors = {}
    # Each actor is redrawn natively at 2x texture resolution (64px cells); the json cell stays
    # logical (32 / 48 / 64) and the game draws the sheet at 0.5 scale.
    specs = [
        ("hero", hero_cfg(), 32, 64, 32, 60, 3),
        ("skeleton", skeleton_cfg(False), 32, 64, 32, 60, 3),
        ("archer", skeleton_cfg(True), 32, 64, 32, 60, 3),
        ("ghoul", ghoul_cfg(), 32, 64, 32, 60, 3),
        ("shaman", shaman_cfg(), 32, 64, 32, 60, 3),
        ("golem", golem_cfg(), 48, 96, 48, 90, 3),
        ("boss", boss_cfg(), 64, 128, 64, 124, 3),
    ]
    previews = []
    for name, cfg, cell, hi, cx, feet, rows in specs:
        cfg["s"] = 2.0
        sh = build_sheet(cfg, hi, cx, feet, rows)
        sh.save(f"actors/{name}.png")
        actors[name] = dict(cell=cell, cols=7, rows=rows, walk=[0, 1, 2, 3], attack=[4, 5, 6], dirs=["down", "up", "side"])
        previews.append((name, sh))

    # bat: single row, 4 cols, native 48px cells (json cell stays logical 24)
    bat_frames = [draw_bat(0), draw_bat(1), draw_bat(0, True), draw_bat(1, True)]
    bat_sheet = sheet(bat_frames, 4, 1, 48, 48)
    bat_sheet.save("actors/bat.png")
    actors["bat"] = dict(cell=24, cols=4, rows=1, walk=[0, 1], attack=[2, 3], dirs=["side"])
    previews.append(("bat", bat_sheet))

    with open(os.path.join(ART, "actors", "actors.json"), "w", encoding="utf-8") as f:
        json.dump(actors, f, indent=2)

    # preview sheet: all actors side by side, scaled
    for name, sh in previews:
        save_preview(sh.to_image(), f"actors_{name}.png", scale=2 if sh.w > 380 else (3 if sh.w > 200 else 4))


if __name__ == "__main__":
    main()
