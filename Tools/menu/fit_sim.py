# Q9l: offline mirror of BagStage.FitRim / Fit: the pack at the rim pose (yaw 6, lid open, every pocket open), ~400 vertices
# of each piece (as BagStage.AddCorners; mode 'boxes': the mesh boxes' corners) + the pockets' label points; the camera
# distance along the rim direction that keeps them in the safe area, never closer than the old rim camera, and the up-shift
# that centres them. Writes cam.json for render_v4.py --camfile.
# python3 fit_sim.py <pack.bytes> <width> <height> <cam.json> [verts|boxes]     (next to render_pak2.py)
import sys, json, numpy as np
sys.argv_ = sys.argv
from render_pak2 import load_pak2, rot
pack, W, H, out = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
MODE = sys.argv[5] if len(sys.argv) > 5 else 'verts'   # 'verts' as BagStage.AddCorners; 'boxes' the mesh boxes' corners
MODE2 = sys.argv[6] if len(sys.argv) > 6 else ''
parts = load_pak2(pack)
names = [p['name'] for p in parts]
opens = {n: 1.0 for n in names if not n.startswith('~') and n != 'body'}
M = {}
pts = []
yaw = np.radians(6.0)
Ry = np.array([[np.cos(yaw), 0, np.sin(yaw)], [0, 1, 0], [-np.sin(yaw), 0, np.cos(yaw)]])
# Unity's Quaternion.Euler(0, 6, 0) rotates +z toward +x: x' = x cos + z sin, z' = -x sin + z cos (as Ry above)
for i, p in enumerate(parts):
    if p['parent'] < 0: R, t = np.eye(3), np.zeros(3)
    else:
        k = 0.0 if p['name'].startswith('~') else opens.get(p['name'], 0.0)
        Rl = rot(p['axis'], p['deg'] * k)
        Rp, tp = M[p['parent']]
        R = Rp @ Rl; t = Rp @ (p['pivot'] - Rl @ p['pivot']) + tp
    M[i] = (R, t)
    if MODE == 'verts':
        step = max(1, len(p['P']) // 400)
        for v in p['P'][::step]:
            pts.append(Ry @ (R @ v + t))
    else:
        lo, hi = p['P'].min(0), p['P'].max(0)
        for c in range(8):
            v = np.array([lo[0] if c & 1 == 0 else hi[0], lo[1] if c & 2 == 0 else hi[1], lo[2] if c & 4 == 0 else hi[2]])
            pts.append(Ry @ (R @ v + t))
for p in parts:
    if p['name'].startswith('pocket_'):
        side = p['name'] in ('pocket_sl', 'pocket_sr')
        outward = {'pocket_sl': [-1, 0, 0], 'pocket_sr': [1, 0, 0]}.get(p['name'], [0, 0, -1])
        lab = p['pivot'] + np.array([0, (.40 if side else .46) + .28 + .12, 0]) + np.array(outward) * .10
        pts.append(Ry @ lab)
pts = np.array(pts)
lid = parts[names.index('lid')]
lb0, lb1 = lid['P'].min(0), lid['P'].max(0)
mouth_local = np.array([(lb0[0] + lb1[0]) / 2, lb0[1] + .02, (lb0[2] + lb1[2]) / 2])
aspect = W / H
tanH15 = np.tan(np.radians(15)) * aspect
mouth = Ry @ mouth_local
look = mouth + Ry @ np.array([0, -.55, -.35])
cam0 = mouth + Ry @ (np.array([0, 2.9, -3.9]) * max(1., 1.05 / (4.86 * tanH15)))
safe = (.04, .16, .96, .82)
tanV = np.tan(np.radians(15)); tanH = tanV * aspect
d_ = cam0 - look; dmin = np.linalg.norm(d_); dirv = d_ / dmin
fwd = -dirv
right = np.cross([0, 1, 0], fwd); right /= np.linalg.norm(right)   # Unity LookRotation(fwd, up): x = up x fwd
up = np.cross(fwd, right)
def proj(d, sh):
    cam = look + sh + dirv * d
    v = pts - cam
    z = v @ fwd; x = v @ right; y = v @ up
    return x / (z * tanH) * .5 + .5, y / (z * tanV) * .5 + .5, z
TOPZONE = None   # (an experiment: a taller top centre in landscape; BagStage keeps the plain rectangle)
def fits(d, sh):
    x, y, z = proj(d, sh)
    top = np.full(len(y), safe[3])
    if TOPZONE is not None: top = np.where((x >= TOPZONE[0]) & (x <= TOPZONE[1]), TOPZONE[2], safe[3])
    return (z > .05).all() and (x >= safe[0]).all() and (x <= safe[2]).all() and (y >= safe[1]).all() and (y <= top).all()
def solve(sh):
    if fits(dmin, sh): return dmin
    lo, hi = dmin, 60.0
    if not fits(hi, sh): return hi
    for _ in range(24):
        m = (lo + hi) / 2
        if fits(m, sh): hi = m
        else: lo = m
    return hi
sh = np.zeros(3)
d = solve(sh)
for it in range(3):
    x, y, z = proj(d * 1.5, sh)
    mid = (y.min() + y.max()) / 2; want = (safe[1] + (TOPZONE[2] if TOPZONE is not None else safe[3])) / 2
    zc = z.mean()
    sh = sh + up * ((mid - want) * 2 * tanV * zc)
    d = solve(sh)
x, y, z = proj(d, sh)
print('aspect %.3f d0 %.3f d %.3f shift %s  x %.3f..%.3f y %.3f..%.3f' % (aspect, dmin, d, np.round(sh, 3), x.min(), x.max(), y.min(), y.max()))
json.dump({'cam': (look + sh + dirv * d).tolist(), 'look': (look + sh).tolist(), 'yaw_applied': True}, open(out, 'w'))
