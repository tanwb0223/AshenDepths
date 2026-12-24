import os, sys, random
sys.path.insert(0, os.path.dirname(__file__))
from artkit import *
from PIL import Image

def load(rel):
    return Image.open(os.path.join(ART, rel)).convert("RGBA")

W, H = 14, 9
T = 32
out = Image.new("RGBA", (W*T, H*T), (8, 7, 12, 255))
floor = load("tiles/floor.png")
wall = load("tiles/wall.png")
decor = load("tiles/decor.png")
grid = [[1]*W for _ in range(H)]
for y in range(2, H-1):
    for x in range(2, W-2):
        grid[y][x] = 0
# corridor to the right
for y in range(4, 6):
    grid[y][W-2] = 0
    grid[y][W-1] = 0

def is_wall(x, y):
    if x < 0 or y < 0 or x >= W or y >= H: return False
    return grid[y][x] == 1

# floor
for y in range(H):
    for x in range(W):
        if grid[y][x] == 0:
            i = (x*7 + y*13) % 8
            out.alpha_composite(floor.crop(((i%4)*32, (i//4)*32, (i%4)*32+32, (i//4)*32+32)), (x*T, y*T))
# decor
rng = random.Random(3)
for y in range(H):
    for x in range(W):
        if grid[y][x] == 0 and rng.random() < 0.12:
            i = rng.randint(0, 3)
            out.alpha_composite(decor.crop((i*32, 0, i*32+32, 32)), (x*T, y*T))
# walls
for y in range(H):
    for x in range(W):
        if grid[y][x] == 1:
            m = (1 if is_wall(x, y-1) else 0) | (2 if is_wall(x+1, y) else 0) | (4 if is_wall(x, y+1) else 0) | (8 if is_wall(x-1, y) else 0)
            out.alpha_composite(wall.crop(((m%4)*32, (m//4)*32, (m%4)*32+32, (m//4)*32+32)), (x*T, y*T))

# entities sorted by y
ents = []
ents.append((5*32+16, 4*32+30, load("tiles/stairs.png"), 0, 0))
ents.append((4*32+8, 3*32+28, load("props/brazier.png").crop((0,0,16,32)), 0, 0))
ents.append((9*32+12, 5*32+22, load("props/chest.png").crop((0,0,24,24)), 0, 0))
hero = load("actors/hero.png")
ents.append((6*32+16, 5*32+30, hero.crop((0,0,32,32)), 0, 0))
sk = load("actors/skeleton.png")
ents.append((8*32+16, 4*32+30, sk.crop((0,0,32,32)), 0, 0))
ents.append((3*32+16, 6*32+30, load("actors/ghoul.png").crop((32,0,64,32)), 0, 0))
ents.append((10*32+16, 3*32+30, load("actors/shaman.png").crop((0,0,32,32)), 0, 0))
ents.sort(key=lambda e: e[1])
for px, py, img, _, _ in ents:
    out.alpha_composite(img, (px - img.width//2, py - img.height + 2))
out = out.resize((W*T*2, H*T*2), Image.NEAREST)
out.save(os.path.join(PREVIEW, "scene_mockup.png"))
print("saved")
