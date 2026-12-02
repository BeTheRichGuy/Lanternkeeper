"""Offline sprite-stacking mock at Lanternkeeper's 2:1 isometric angle (own code, not from the cloned repos).

Builds small voxel volumes procedurally (lantern, chest, rune pillar) plus an "extruded icon" made from one of our
own 32x32 item icons, renders them as stacked slices at several yaw angles, and writes contact sheets + GIFs.

usage: python -I stack_mock.py <project_root> <out_dir>
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

# 2:1 iso = camera elevation 30 deg: ground squash sin(30)=0.5, one slice rises cos(30)=0.866 px.
SQUASH = 0.5
SPACING = math.cos(math.radians(30))
OUTLINE = (14, 10, 16, 255)


def hexc(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


# ---------- volumes: vol[z, y, x] = RGBA, z = 0 on the ground ----------

def lantern():
    W = L = 16
    H = 26
    v = np.zeros((H, L, W, 4), np.uint8)
    iron_d, iron, iron_l = hexc("2b2730"), hexc("4a4350"), hexc("6e6474")
    brass, brass_l = hexc("8a6a2e"), hexc("c49a48")
    glow_c, glow_m, glow_o = hexc("fff4cf"), hexc("ffd27a"), hexc("f0a040")
    c = (W - 1) / 2
    for z in range(H):
        for y in range(L):
            for x in range(W):
                dx, dy = abs(x - c), abs(y - c)
                m = max(dx, dy)
                if z < 2:  # base plate
                    if m <= 7.5:
                        v[z, y, x] = iron_d if m > 6.5 else iron
                elif z < 3:
                    if m <= 6.5:
                        v[z, y, x] = brass if m > 5.5 else iron
                elif z < 17:  # cage: 2px corner posts + glowing core
                    if dx >= 4.5 and dy >= 4.5 and m <= 6.5:
                        v[z, y, x] = iron_l if (x + y) % 3 == 0 else iron
                    elif m <= 3.5:
                        r = math.hypot(dx, dy)
                        v[z, y, x] = glow_c if r < 1.6 and 6 <= z <= 13 else glow_m if r < 3 else glow_o
                    if z in (3, 16) and m <= 6.5:
                        v[z, y, x] = brass_l if m > 5.5 else brass
                elif z < 22:  # roof pyramid
                    lim = 6.5 - (z - 17) * 1.2
                    if m <= lim:
                        v[z, y, x] = iron_l if m > lim - 1 else iron_d
                else:  # 2px handle ring
                    if 22 <= z <= 25 and abs(y - c) <= 1.0 and (abs(x - c) in (2.5, 3.5) or (z == 25 and dx <= 3.5)):
                        v[z, y, x] = brass_l
    return v


def chest():
    W, L, H = 22, 14, 15
    v = np.zeros((H, L, W, 4), np.uint8)
    wood_d, wood, wood_l = hexc("4a2c1c"), hexc("7a4a2a"), hexc("a06a3c")
    band, band_l = hexc("3a3640"), hexc("6c6670")
    gold = hexc("e8b84a")
    cy = (L - 1) / 2
    for z in range(H):
        for y in range(L):
            for x in range(W):
                if z < 9:
                    inside = True
                else:  # rounded lid along x
                    rz = z - 8
                    half = math.sqrt(max(0.0, 7.0 ** 2 - (rz * 1.05) ** 2))
                    inside = abs(y - cy) <= half
                if not inside:
                    continue
                edge_x = x in (0, W - 1)
                is_band = x in (3, 4, W - 5, W - 4) or edge_x
                col = wood_l if (z + x // 3) % 4 == 0 else wood
                if z in (0, 8):
                    col = wood_d
                if is_band:
                    col = band_l if z % 3 == 0 else band
                v[z, y, x] = col
    # lock on the front face (y = 0)
    for z in range(6, 10):
        for x in range(W // 2 - 2, W // 2 + 2):
            v[z, 0, x] = gold
    return v


def rune_pillar():
    W = L = 15
    H = 34
    v = np.zeros((H, L, W, 4), np.uint8)
    st_d, st, st_l = hexc("3c4250"), hexc("5d6576"), hexc("8a93a6")
    rune, rune_c = hexc("4fd8ff"), hexc("d8fbff")
    c = (W - 1) / 2
    for z in range(H):
        rad = 7.2 if z < 3 or z > H - 4 else 6.2 if z < 5 or z > H - 6 else 5.2
        for y in range(L):
            for x in range(W):
                r = math.hypot(x - c, y - c)
                if r > rad:
                    continue
                ang = (math.degrees(math.atan2(y - c, x - c)) + 360) % 360
                col = st_l if (ang // 30) % 2 == 0 and r > rad - 1 else st
                if z in (2, H - 3) or r > rad - 0.6 and z % 7 == 0:
                    col = st_d
                # glowing rune band: two rings + vertical ticks on the surface
                surface = r > rad - 1.2
                if surface and 5 <= z < H - 6:
                    if z in (11, 22) or (14 <= z <= 19 and int(ang) % 45 < 9):
                        col = rune_c if z in (16, 17) else rune
                v[z, y, x] = col
    return v


def extruded_icon(icon_path, depth=3):
    """A 32x32 icon becomes a standing plate `depth` px thick: slice z is icon row (H-1-z)."""
    im = np.array(Image.open(icon_path).convert("RGBA"))
    H, W = im.shape[:2]
    v = np.zeros((H, depth, W, 4), np.uint8)
    for z in range(H):
        row = im[H - 1 - z]
        for d in range(depth):
            r = row.copy()
            if d not in (0, depth - 1):  # inner layer darker: reads as the plate's edge
                r[:, :3] = (r[:, :3].astype(int) * 6 // 10).astype(np.uint8)
            v[z, d] = r
    v[..., 3] = np.where(v[..., 3] > 127, 255, 0)
    return v


# ---------- renderer ----------

def render(vol, yaw_deg, shade=0.25, light=None):
    """Draw slices bottom to top: rotate, squash by SQUASH, lift by z*SPACING. Returns RGBA at 1 art px."""
    H, L, W = vol.shape[:3]
    diag = int(math.ceil(math.hypot(L, W))) + 2
    out_w = diag
    out_h = int(math.ceil(diag * SQUASH + H * SPACING)) + 4
    canvas = np.zeros((out_h, out_w, 4), np.uint8)
    ox, oy = out_w / 2, out_h - diag * SQUASH / 2 - 2
    a = math.radians(yaw_deg)
    ca, sa = math.cos(a), math.sin(a)
    cx, cy = (W - 1) / 2, (L - 1) / 2
    # inverse mapping per slice: for each canvas pixel find the source voxel (nearest), so no holes
    ys, xs = np.mgrid[0:out_h, 0:out_w]
    for z in range(H):
        sl = vol[z]
        if not sl[..., 3].any():
            continue
        lift = round(z * SPACING)
        # canvas -> ground plane (undo squash and lift), then rotate back
        gx = xs - ox
        gy = (ys - oy + lift) / SQUASH
        sx = np.round(ca * gx + sa * gy + cx).astype(int)
        sy = np.round(-sa * gx + ca * gy + cy).astype(int)
        ok = (sx >= 0) & (sx < W) & (sy >= 0) & (sy < L)
        src = np.zeros((out_h, out_w, 4), np.uint8)
        src[ok] = sl[sy[ok], sx[ok]]
        hit = src[..., 3] > 0
        if not hit.any():
            continue
        rgb = src[..., :3].astype(float)
        f = 1.0 - shade * (1 - z / max(H - 1, 1))  # lower slices a little darker
        if light is not None:
            f = f * light(z, sy, sx, hit)
        rgb = np.clip(rgb * (f if np.isscalar(f) else f[..., None]), 0, 255)
        canvas[hit, :3] = rgb[hit].astype(np.uint8)
        canvas[hit, 3] = 255
    return outline(canvas)


def outline(c):
    """One 1px dark outline around the finished stack (never per slice)."""
    a = c[..., 3] > 0
    p = np.pad(a, 1)
    ring = (~a) & (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:])
    out = c.copy()
    out[ring] = OUTLINE
    return out


def normals(vol):
    occ = (vol[..., 3] > 0).astype(float)
    p = np.pad(occ, 1)
    nz = p[:-2, 1:-1, 1:-1] - p[2:, 1:-1, 1:-1]
    ny = p[1:-1, :-2, 1:-1] - p[1:-1, 2:, 1:-1]
    nx = p[1:-1, 1:-1, :-2] - p[1:-1, 1:-1, 2:]
    m = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    return nx / m, ny / m, nz / m


def emissive_mask(vol):
    rgb = vol[..., :3].astype(int)
    return (vol[..., 3] > 0) & (rgb.max(-1) > 200) & ((rgb[..., 0] > 230) | (rgb[..., 2] > 230))


# ---------- sheets ----------

def scale(img, k):
    return img.resize((img.width * k, img.height * k), Image.NEAREST)


def to_img(a):
    return Image.fromarray(a, "RGBA")


def sheet(rows, k, bg=(22, 20, 28, 255), gap=10, label_h=0):
    cells = [[scale(to_img(c) if isinstance(c, np.ndarray) else c, k) for c in r] for r in rows]
    cw = max(c.width for r in cells for c in r)
    ch = max(c.height for r in cells for c in r)
    W = len(max(cells, key=len)) * (cw + gap) + gap
    H = len(cells) * (ch + gap) + gap
    out = Image.new("RGBA", (W, H), bg)
    for j, r in enumerate(cells):
        for i, c in enumerate(r):
            x = gap + i * (cw + gap) + (cw - c.width) // 2
            y = gap + j * (ch + gap) + (ch - c.height)
            out.alpha_composite(c, (x, y))
    return out


def gif(vol, path, k=4, frames=32, bg=(22, 20, 28)):
    imgs = [render(vol, 360 * i / frames) for i in range(frames)]
    w = max(i.shape[1] for i in imgs)
    h = max(i.shape[0] for i in imgs)
    out = []
    for a in imgs:
        f = Image.new("RGBA", (w, h), bg + (255,))
        im = to_img(a)
        f.alpha_composite(im, ((w - im.width) // 2, h - im.height))
        out.append(scale(f.convert("RGB"), k))
    out[0].save(path, save_all=True, append_images=out[1:], duration=70, loop=0)


def main():
    root, out = Path(sys.argv[1]), Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    art = root / "IdleARPG/Assets/_Game/Art/PixelLab"
    vols = {
        "lantern": lantern(),
        "chest": chest(),
        "rune_pillar": rune_pillar(),
        "icon_furnace_heart": extruded_icon(art / "icon/item_unique_furnace_heart.png"),
        "icon_crown_of_cinders": extruded_icon(art / "icon/item_unique_crown_of_cinders.png"),
    }
    angles = [0, 22.5, 45, 67.5, 90, 135, 180]
    rows = [[render(v, a) for a in angles] for v in vols.values()]
    sheet(rows, 3).save(out / "01_turntable_angles.png")

    # side by side with real project art at the same art-pixel scale (x3)
    refs = [Image.open(art / p).convert("RGBA") for p in ("prop/chest.png", "prop/pillar_banded.png", "prop5/lantern_first.png")]
    cmp_row = [refs[0], render(vols["chest"], 45), refs[1], render(vols["rune_pillar"], 45), refs[2], render(vols["lantern"], 45)]
    sheet([cmp_row], 3).save(out / "02_vs_project_art.png")

    # normal-from-stack lighting: a warm point light (the hero's lantern) moving around the lantern volume
    v = vols["rune_pillar"]
    nx, ny, nz = normals(v)
    emis = emissive_mask(v)
    lit_row = []
    for la in (0, 90, 180, 270):
        lx, ly, lz = math.cos(math.radians(la)), math.sin(math.radians(la)), 0.6
        n = math.sqrt(lx * lx + ly * ly + lz * lz)
        lx, ly, lz = lx / n, ly / n, lz / n

        def light(z, sy, sx, hit, lx=lx, ly=ly, lz=lz):
            f = np.ones(sy.shape)
            yy, xx = np.clip(sy, 0, v.shape[1] - 1), np.clip(sx, 0, v.shape[2] - 1)
            d = nx[z][yy, xx] * lx + ny[z][yy, xx] * ly + nz[z][yy, xx] * lz
            f = 0.35 + 0.95 * np.clip(d, 0, 1)
            f = np.where(emis[z][yy, xx], 1.25, f)  # runes glow regardless of the light
            return f

        lit_row.append(render(v, 45, shade=0.1, light=light))
    sheet([lit_row], 3).save(out / "03_normal_lighting.png")

    for name, vol in vols.items():
        gif(vol, out / f"turn_{name}.gif")
    # the drop as it would lie in the world: icon plate spinning slowly, 2x (1080p world scale)
    print("slices:", {k: v.shape[0] for k, v in vols.items()})


if __name__ == "__main__":
    main()
