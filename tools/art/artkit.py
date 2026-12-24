"""Shared pixel-art drawing toolkit for Ashen Depths asset generation."""
import os
import math
import random
from PIL import Image
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "art")
PREVIEW = os.path.join(ROOT, "tools", "preview")


def C(hexstr, a=255):
    h = hexstr.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def dark(c, f=0.65, a=None):
    return (int(c[0] * f), int(c[1] * f), int(c[2] * f), c[3] if a is None else a)


def light(c, f=1.25, a=None):
    return (min(255, int(c[0] * f)), min(255, int(c[1] * f)), min(255, int(c[2] * f)), c[3] if a is None else a)


def with_alpha(c, a):
    return (c[0], c[1], c[2], int(a))


def blend(dst, src):
    """Alpha-composite src over dst (both RGBA tuples)."""
    sa = src[3] / 255.0
    da = dst[3] / 255.0
    oa = sa + da * (1 - sa)
    if oa <= 0:
        return (0, 0, 0, 0)
    r = (src[0] * sa + dst[0] * da * (1 - sa)) / oa
    g = (src[1] * sa + dst[1] * da * (1 - sa)) / oa
    b = (src[2] * sa + dst[2] * da * (1 - sa)) / oa
    return (int(r), int(g), int(b), int(oa * 255))


class Canvas:
    def __init__(self, w, h):
        self.w = w
        self.h = h
        self.a = np.zeros((h, w, 4), dtype=np.uint8)

    # ---- raw pixel access ----
    def put(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            if c[3] == 255:
                self.a[y, x] = c
            elif c[3] > 0:
                self.a[y, x] = blend(tuple(int(v) for v in self.a[y, x]), c)

    def get(self, x, y):
        return tuple(int(v) for v in self.a[y, x])

    def clear_px(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.a[y, x] = (0, 0, 0, 0)

    def opaque(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h and self.a[y, x, 3] > 0

    def rect(self, x0, y0, x1, y1, c):
        if x0 > x1:
            x0, x1 = x1, x0
        if y0 > y1:
            y0, y1 = y1, y0
        for y in range(int(y0), int(y1) + 1):
            for x in range(int(x0), int(x1) + 1):
                self.put(x, y, c)

    def rect_outline(self, x0, y0, x1, y1, c):
        self.hline(x0, x1, y0, c)
        self.hline(x0, x1, y1, c)
        self.vline(x0, y0, y1, c)
        self.vline(x1, y0, y1, c)

    def hline(self, x0, x1, y, c):
        for x in range(int(x0), int(x1) + 1):
            self.put(x, y, c)

    def vline(self, x, y0, y1, c):
        for y in range(int(y0), int(y1) + 1):
            self.put(x, y, c)

    def ell(self, cx, cy, rx, ry, c):
        for y in range(int(math.floor(cy - ry)), int(math.ceil(cy + ry)) + 1):
            for x in range(int(math.floor(cx - rx)), int(math.ceil(cx + rx)) + 1):
                if ((x - cx) / max(rx, 0.01)) ** 2 + ((y - cy) / max(ry, 0.01)) ** 2 <= 1.0:
                    self.put(x, y, c)

    def ell_outline(self, cx, cy, rx, ry, c):
        for y in range(int(math.floor(cy - ry)), int(math.ceil(cy + ry)) + 1):
            for x in range(int(math.floor(cx - rx)), int(math.ceil(cx + rx)) + 1):
                d1 = ((x - cx) / max(rx, 0.01)) ** 2 + ((y - cy) / max(ry, 0.01)) ** 2
                d2 = ((x - cx) / max(rx - 1, 0.01)) ** 2 + ((y - cy) / max(ry - 1, 0.01)) ** 2
                if d1 <= 1.0 and d2 > 1.0:
                    self.put(x, y, c)

    def line(self, x0, y0, x1, y1, c, thick=1):
        x0, y0, x1, y1 = int(round(x0)), int(round(y0)), int(round(x1)), int(round(y1))
        dx = abs(x1 - x0)
        dy = -abs(y1 - y0)
        sx = 1 if x0 < x1 else -1
        sy = 1 if y0 < y1 else -1
        err = dx + dy
        while True:
            if thick <= 1:
                self.put(x0, y0, c)
            else:
                r = (thick - 1) // 2
                self.rect(x0 - r, y0 - r, x0 - r + thick - 1, y0 - r + thick - 1, c)
            if x0 == x1 and y0 == y1:
                break
            e2 = 2 * err
            if e2 >= dy:
                err += dy
                x0 += sx
            if e2 <= dx:
                err += dx
                y0 += sy

    def poly(self, pts, c):
        """Filled polygon (scanline)."""
        ys = [p[1] for p in pts]
        for y in range(int(math.floor(min(ys))), int(math.ceil(max(ys))) + 1):
            xs = []
            n = len(pts)
            for i in range(n):
                x0, y0 = pts[i]
                x1, y1 = pts[(i + 1) % n]
                if (y0 <= y < y1) or (y1 <= y < y0):
                    xs.append(x0 + (y - y0) * (x1 - x0) / (y1 - y0))
            xs.sort()
            for i in range(0, len(xs) - 1, 2):
                for x in range(int(round(xs[i])), int(round(xs[i + 1])) + 1):
                    self.put(x, y, c)

    def blit(self, other, ox=0, oy=0):
        for y in range(other.h):
            for x in range(other.w):
                c = tuple(int(v) for v in other.a[y, x])
                if c[3] > 0:
                    self.put(ox + x, oy + y, c)

    def blit_canvas(self, other, ox=0, oy=0):
        self.blit(other, ox, oy)

    def flipped_h(self):
        c = Canvas(self.w, self.h)
        c.a = self.a[:, ::-1].copy()
        return c

    def copy(self):
        c = Canvas(self.w, self.h)
        c.a = self.a.copy()
        return c

    def outline(self, color=(16, 12, 24, 255), diagonal=False):
        """Add 1px outline around opaque pixels."""
        h, w = self.h, self.w
        opaque = self.a[:, :, 3] > 0
        neigh = np.zeros((h, w), dtype=bool)
        neigh[1:, :] |= opaque[:-1, :]
        neigh[:-1, :] |= opaque[1:, :]
        neigh[:, 1:] |= opaque[:, :-1]
        neigh[:, :-1] |= opaque[:, 1:]
        if diagonal:
            neigh[1:, 1:] |= opaque[:-1, :-1]
            neigh[1:, :-1] |= opaque[:-1, 1:]
            neigh[:-1, 1:] |= opaque[1:, :-1]
            neigh[:-1, :-1] |= opaque[1:, 1:]
        border = neigh & (~opaque)
        self.a[border] = color

    def shadow_under(self, color=(0, 0, 0, 90)):
        """Add semi-transparent outline-ish pixels to fill transparent inside silhouette? (unused)"""
        pass

    def to_image(self):
        return Image.fromarray(self.a, "RGBA")

    def save(self, relpath):
        path = os.path.join(ART, relpath)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        self.to_image().save(path)
        return path


def save_preview(img, name, scale=4, bg=(38, 36, 48, 255)):
    os.makedirs(PREVIEW, exist_ok=True)
    w, h = img.size
    bgimg = Image.new("RGBA", (w, h), bg)
    bgimg.alpha_composite(img.convert("RGBA"))
    big = bgimg.resize((w * scale, h * scale), Image.NEAREST)
    path = os.path.join(PREVIEW, name)
    big.save(path)
    return path


def sheet(frames, cols, rows, cw, ch):
    """Compose list of Canvases (row-major) into a sheet Canvas."""
    out = Canvas(cols * cw, rows * ch)
    for i, f in enumerate(frames):
        ox = (i % cols) * cw
        oy = (i // cols) * ch
        out.blit(f, ox, oy)
    return out
