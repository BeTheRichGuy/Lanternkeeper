"""Sprite-stacking bake tool (docs/design/1124_sprite_stacking_plan.md SS-1). Own code, no third-party source.

Turns an item icon into a plate a few pixels thick, renders it as stacked slices at Lanternkeeper's 2:1 iso angle
(ground squash 0.5, one slice rises 0.866 px) for yaws -30..+30 deg in 5 deg steps, and writes a VFX game pack the
editor's "Lanternkeeper/Import PixelLab Art" already reads (art/pixellab/vfx/<id>/game/manifest.json + whole.png).
DropView / LootReveal pick the frame for the swing angle themselves, so the clip holds each angle once.

  python -I tools/sprite_stack/bake.py icons  [--art art/pixellab]          # every item_* icon except runes
  python -I tools/sprite_stack/bake.py views  sheet.png out.png [--slices N] # 4-view sheet -> turntable preview

Rules (research doc §3.1, learned in the mock): rotate about the symmetric centre (w-1)/2, nearest sampling, the dark
1 px outline once around the finished stack (never per slice), lower slices a little darker.
"""
import argparse
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SQUASH = 0.5                          # 2:1 iso = camera elevation 30 deg
SPACING = math.cos(math.radians(30))  # 0.866 px per slice
OUTLINE = (14, 10, 16, 255)
FRAME = 40                            # every swing frame is FRAME x FRAME; the UI shows it at x2 in an 80 px well
# 13 frames, -20..+20 deg (try 2: a full-height plate rocked to 30 deg outgrew the 40 px frame, and a smaller rock
# crawls less). DropView picks frames by index, so the rock shown is whatever is baked here.
ANGLES = [round(-20 + 40 * i / 12, 2) for i in range(13)]


INNER = 0.93      # the plate's inner layers (its edge seen side-on); 0.6 in try 1 muddied the icon (A/B 11-24)
BOTTOM = 0.85     # only the two lowest slices darken: a contact shade, not a gradient over the whole icon


def plate(icon: np.ndarray, depth: int = 4) -> np.ndarray:
    """vol[z, y, x] RGBA: slice z is icon row (H-1-z) repeated `depth` deep; the inner layers a touch darker (the edge)."""
    h, w = icon.shape[:2]
    vol = np.zeros((h, depth, w, 4), np.uint8)
    for z in range(h):
        row = icon[h - 1 - z]
        for d in range(depth):
            r = row.copy()
            f = (INNER if 0 < d < depth - 1 else 1.0) * (BOTTOM if z < 2 else 1.0)
            if f < 1.0:
                r[:, :3] = np.clip(r[:, :3].astype(float) * f, 0, 255).astype(np.uint8)
            vol[z, d] = r
    vol[..., 3] = np.where(vol[..., 3] > 127, 255, 0)
    return vol


def render(vol: np.ndarray, yaw_deg: float, shade: float = 0.15, spacing: float = SPACING, outlined: bool = True) -> np.ndarray:
    """Slices bottom to top: rotate about (w-1)/2, squash, lift round(z*spacing). RGBA at one art pixel, outlined."""
    H, L, W = vol.shape[:3]
    diag = int(math.ceil(math.hypot(L, W))) + 2
    out_w, out_h = diag, int(math.ceil(diag * SQUASH + H * spacing)) + 4
    canvas = np.zeros((out_h, out_w, 4), np.uint8)
    ox, oy = (out_w - 1) / 2, out_h - diag * SQUASH / 2 - 2
    ca, sa = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    cx, cy = (W - 1) / 2, (L - 1) / 2
    ys, xs = np.mgrid[0:out_h, 0:out_w]
    for z in range(H):
        sl = vol[z]
        if not sl[..., 3].any():
            continue
        gx, gy = xs - ox, (ys - oy + round(z * spacing)) / SQUASH
        # floor(x + 0.5), not np.round: numpy rounds .5 to even, which at exactly 0 deg picked alternate plate layers
        # row by row and striped the frame (try 2, 11-24).
        sx = np.floor(ca * gx + sa * gy + cx + 0.5).astype(int)
        sy = np.floor(-sa * gx + ca * gy + cy + 0.5).astype(int)
        ok = (sx >= 0) & (sx < W) & (sy >= 0) & (sy < L)
        src = np.zeros((out_h, out_w, 4), np.uint8)
        src[ok] = sl[sy[ok], sx[ok]]
        hit = src[..., 3] > 0
        f = 1.0 - shade * (1 - z / max(H - 1, 1))
        canvas[hit, :3] = np.clip(src[hit, :3].astype(float) * f, 0, 255).astype(np.uint8)
        canvas[hit, 3] = 255
    return outline(canvas) if outlined else canvas


def outline(c: np.ndarray) -> np.ndarray:
    a = c[..., 3] > 0
    p = np.pad(a, 1)
    ring = (~a) & (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:])
    out = c.copy()
    out[ring] = OUTLINE
    return out


def bbox(a: np.ndarray):
    ys, xs = np.nonzero(a[..., 3])
    return xs.min(), ys.min(), xs.max(), ys.max()


def swing_frames(icon: np.ndarray) -> list:
    """The 13 swing angles, each placed in a FRAME x FRAME cell so the yaw-0 plate sits centred (its centre = the
    icon's centre, the sprite pivot): every frame shares that placement, so the plate turns in place."""
    # Try 2 (11-24): one slice per pixel up (spacing 1) so the 0° plate stands as tall as the flat icon, no slice
    # gradient, and no second outline — the icon carries its own, an extra ring thickened the silhouette.
    shots = [render(plate(icon), a, shade=0.0, spacing=1.0, outlined=False) for a in ANGLES]
    x0, y0, x1, y1 = bbox(shots[ANGLES.index(0)])
    dx, dy = FRAME // 2 - (x0 + x1 + 1) // 2, FRAME // 2 - (y0 + y1 + 1) // 2
    frames = []
    for s in shots:
        f = np.zeros((FRAME, FRAME, 4), np.uint8)
        sx0, sy0, sx1, sy1 = bbox(s)
        if sx0 + dx < 0 or sy0 + dy < 0 or sx1 + dx >= FRAME or sy1 + dy >= FRAME:
            raise ValueError(f"swing frame does not fit {FRAME}x{FRAME}")
        h, w = s.shape[:2]
        # paste with the offset, clipping the empty margin
        tx0, ty0 = max(0, dx), max(0, dy)
        fx0, fy0 = max(0, -dx), max(0, -dy)
        cw, ch = min(w - fx0, FRAME - tx0), min(h - fy0, FRAME - ty0)
        f[ty0:ty0 + ch, tx0:tx0 + cw] = s[fy0:fy0 + ch, fx0:fx0 + cw]
        frames.append(f)
    return frames


def write_pack(frames: list, pack_dir: Path, name: str) -> None:
    game = pack_dir / "game"
    game.mkdir(parents=True, exist_ok=True)
    sheet = np.concatenate(frames, axis=1)
    Image.fromarray(sheet, "RGBA").save(game / "whole.png")
    n = len(frames)
    manifest = {
        "app": "tools/sprite_stack/bake.py",
        "name": name,
        "fps": 10,
        "loop": True,
        "frames": n,
        "angles": ANGLES,
        "clips": [{
            "name": "whole", "depth": "both", "loop": True, "start_frame": 0, "frames": n,
            "frame": {"w": FRAME, "h": FRAME},
            "sheets": [{"file": "whole.png", "first_frame": 0, "frames": n, "columns": n, "rows": 1}],
            "offset": {"x": -FRAME // 2, "y": -FRAME // 2},
        }],
    }
    (game / "manifest.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8")


def cmd_icons(args) -> None:
    art = Path(args.art)
    icons = sorted(p for p in (art / "icons").glob("item_*.png") if not p.stem.startswith("item_rune"))
    done = 0
    for p in icons:
        icon = np.array(Image.open(p).convert("RGBA"))
        if icon.shape[:2] != (32, 32):
            print("skip (not 32x32):", p.name)
            continue
        write_pack(swing_frames(icon), art / "vfx" / ("relic_" + p.stem), "relic_" + p.stem)
        done += 1
    print(f"baked {done} swing packs into {art / 'vfx'}")


# ---------- 4-view carve (PixelLab trial, plan §9) ----------

def cmd_views(args) -> None:
    """A 1x4 sheet (TOP, SIDE, FRONT, BACK on a flat background) -> visual-hull volume -> preview at our angle.
    Minimal own carve: a voxel survives only where every view covers it; colour from the nearest face's view."""
    sheet = np.array(Image.open(args.sheet).convert("RGBA")).astype(np.int32)
    if sheet[0, 0, 3] == 0:  # transparent sheet: alpha is the silhouette (dark outlines must not read as background)
        solid = sheet[..., 3] > 127
    else:
        solid = np.abs(sheet[..., :3] - sheet[0, 0, :3]).sum(-1) > 40
    cols = np.nonzero(solid.any(0))[0]
    runs, start = [], cols[0]
    for a, b in zip(cols, cols[1:]):
        if b - a > 4:
            runs.append((start, a)); start = b
    runs.append((start, cols[-1]))
    if len(runs) != 4:
        sys.exit(f"expected 4 views, found {len(runs)}")
    views = []
    for x0, x1 in runs:
        rows = np.nonzero(solid[:, x0:x1 + 1].any(1))[0]
        v = sheet[rows[0]:rows[-1] + 1, x0:x1 + 1].copy()
        v[..., 3] = np.where(solid[rows[0]:rows[-1] + 1, x0:x1 + 1], 255, 0)
        views.append(v.astype(np.uint8))
    top, side, front, back = views
    n = args.slices or side.shape[0]
    L, W = top.shape[0], top.shape[1]

    def fit(v, w, h):
        return np.array(Image.fromarray(v, "RGBA").resize((w, h), Image.NEAREST))

    # Axes: TOP has the front pointing down (+y = front), SIDE has the front on its left (side x = L-1-y),
    # FRONT is seen from the front (x as is), BACK from behind (x mirrored).
    side = fit(side, L, n)[:, ::-1]          # now side[row, y]
    front, back = fit(front, W, n), fit(back, W, n)[:, ::-1]
    occ = np.zeros((n, L, W), bool)
    for z in range(n):
        r = n - 1 - z
        occ[z] = (top[..., 3] > 0) & (side[r, :, 3] > 0)[:, None] & ((front[r, :, 3] > 0) | (back[r, :, 3] > 0))[None, :]
    vol = np.zeros((n, L, W, 4), np.uint8)
    for z in range(n):
        r, o = n - 1 - z, occ[z]
        up = o & ~(occ[z + 1] if z + 1 < n else np.zeros_like(o))       # seen from above: the top view's colour
        ys, xs = np.nonzero(o)
        for y, x in zip(ys, xs):
            if up[y, x]:
                c = top[y, x]
            else:  # a wall: the view facing the nearest open side
                row_x, row_y = o[y], o[:, x]
                left = x - (np.nonzero(~row_x[:x])[0].max() if (~row_x[:x]).any() else -1)
                right = (np.nonzero(~row_x[x:])[0].min() if (~row_x[x:]).any() else W - x)
                back_d = y - (np.nonzero(~row_y[:y])[0].max() if (~row_y[:y]).any() else -1)
                front_d = (np.nonzero(~row_y[y:])[0].min() if (~row_y[y:]).any() else L - y)
                best = min(left, right, back_d, front_d)
                c = side[r, y] if best in (left, right) else front[r, x] if best == front_d else back[r, x]
                if c[3] == 0:
                    c = top[y, x]
            vol[z, y, x, :3] = c[:3]
            vol[z, y, x, 3] = 255
    shots = [render(vol, a, shade=0.2) for a in (0, 45, 90, 135, 180, 225, 270, 315)]
    h = max(s.shape[0] for s in shots)
    w = sum(s.shape[1] + 6 for s in shots)
    out = Image.new("RGBA", (w, h), (22, 20, 28, 255))
    x = 0
    for s in shots:
        im = Image.fromarray(s, "RGBA")
        out.alpha_composite(im, (x, h - im.height)); x += im.width + 6
    out = out.resize((out.width * 3, out.height * 3), Image.NEAREST)
    out.save(args.out)
    print(f"carved {n} slices, {L}x{W} footprint -> {args.out}")


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    a = sub.add_parser("icons"); a.add_argument("--art", default="art/pixellab")
    b = sub.add_parser("views"); b.add_argument("sheet"); b.add_argument("out"); b.add_argument("--slices", type=int, default=0)
    args = p.parse_args()
    {"icons": cmd_icons, "views": cmd_views}[args.cmd](args)


if __name__ == "__main__":
    main()
