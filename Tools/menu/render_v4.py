# Q9l: preview a PAK2 pack the way BagStage draws it, without Unity: the game's cameras (front, the old rim camera, or
# fit_sim.py's fitted one via --camfile), MenuPropLit's cel shading (two tones, one terminator) and its flags (0 surface,
# 1 flat cavity lining, 2 the cloth's inside face: soft, dull, mostly the inside tone; 100 + k a patch, albedo x k / 100,
# a little soft), each "~kind.group" piece shown only while its group is open. Perspective point splats with a z-buffer.
# --albedo takes the game's PNG (e.g. the brown pack_albedo.png); the GLB's own texture otherwise.
# python3 render_v4.py <pack.bytes> <glb> <out.png> [--view rim|front|both] [--open lid,pocket_fl,...|all|none] [--w 1920 --h 1080]
import sys, argparse, numpy as np
from PIL import Image
from render_pak2 import load_pak2, albedo, rot

ap = argparse.ArgumentParser()
ap.add_argument('pack'); ap.add_argument('glb'); ap.add_argument('out')
ap.add_argument('--view', default='rim'); ap.add_argument('--open', default='rim')
ap.add_argument('--w', type=int, default=1920); ap.add_argument('--h', type=int, default=1080)
ap.add_argument('--ns', type=int, default=9_000_000)
ap.add_argument('--crop', default='')
ap.add_argument('--inner', default='.58,.53,.48')
ap.add_argument('--tint', default='')
ap.add_argument('--innermix', type=float, default=0.8)
ap.add_argument('--insidelit', type=float, default=0.45)
ap.add_argument('--innertone', default='.27,.18,.12')
ap.add_argument('--flagtint', action='store_true')
ap.add_argument('--hide', default='')
ap.add_argument('--albedo', default='')
ap.add_argument('--camfile', default='')
ap.add_argument('--deg', default='')
ap.add_argument('--safe', action='store_true')
A = ap.parse_args()
INNER = [float(x) for x in A.inner.split(',')]
INNER_TONE = [float(x) for x in A.innertone.split(',')]
HIDE_SET = set(h for h in A.hide.split(';') if h)
TINTS = dict((t.split(':')[0], [int(t.split(':')[1][k:k+2], 16) / 255 for k in (0, 2, 4)]) for t in A.tint.split(';') if t)

parts = load_pak2(A.pack)
for tok in [t for t in A.deg.split(',') if t]:
    nm, dv = tok.split('=')
    for p in parts:
        if p['name'] == nm: p['deg'] = float(dv)
alb = (np.asarray(Image.open(A.albedo).convert('RGB')) if A.albedo else albedo(A.glb)).astype(np.float32) / 255.0
alb_lin = np.where(alb <= .04045, alb / 12.92, ((alb + .055) / 1.055) ** 2.4)
from scipy import ndimage as _nd
_s = alb.shape[0] / 4096 * 9.0                      # ~ mip 3 of the game's albedo (tex2Dbias 3)
alb_blur = np.stack([_nd.gaussian_filter(alb_lin[..., k], _s) for k in range(3)], -1)
alb_soft = np.stack([_nd.gaussian_filter(alb_lin[..., k], alb.shape[0] / 4096 * 4.5) for k in range(3)], -1)   # ~ tex2Dbias 1.2
names = [p['name'] for p in parts]
moving = [n for n in names if not n.startswith('~') and n != 'body']
if A.open == 'all': opens = {n: 1.0 for n in moving}
elif A.open == 'rim': opens = {'lid': 1.0, 'strap_l': 1.0, 'strap_r': 1.0}
elif A.open == 'none': opens = {}
else: opens = {n: 1.0 for n in A.open.split(',') if n}

def tolin(c): c = np.asarray(c, np.float32); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def tosrgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)

# pose: rotate about pivots, children ride parents ("~" pieces never rotate themselves)
M = {}; Pw = []; Nw = []
for i, p in enumerate(parts):
    if p['parent'] < 0: R, t = np.eye(3), np.zeros(3)
    else:
        k = 0.0 if p['name'].startswith('~') else opens.get(p['name'], 0.0)
        Rl = rot(p['axis'], p['deg'] * k)
        Rp, tp = M[p['parent']]
        R = Rp @ Rl; t = Rp @ (p['pivot'] - Rl @ p['pivot']) + tp
    M[i] = (R, t); Pw.append(p['P'] @ R.T + t); Nw.append(p['N'] @ R.T)
    if p['name'].startswith('~web.') and 'lid' in names:
        # the web's second half follows the lid (as BagStage moves it each frame)
        li = names.index('lid'); Rl_, tl_ = M[li]
        h = len(p['P']) // 2
        Pw[-1] = Pw[-1].copy(); Pw[-1][h:] = p['P'][h:] @ Rl_.T + tl_
show = [(not p['name'].startswith('~')) or opens.get(p['name'].split('.', 1)[1], 0) > 0 for p in parts]
HIDE = [h for h in A.hide.split(';') if h] if 'A' in dir() else []
TINT = {}
for tok in [t for t in A.tint.split(';') if t] if False else []: pass

# the pack's pose in BagStage at the rim: rise done, yaw 14 - 8 = 6 deg, scale 1
yaw = np.radians(6.0)
Ry = np.array([[np.cos(yaw), 0, np.sin(yaw)], [0, 1, 0], [-np.sin(yaw), 0, np.cos(yaw)]])
lid = parts[names.index('lid')] if 'lid' in names else None
lb_min = lid['P'].min(0); lb_max = lid['P'].max(0)
mouth_local = np.array([(lb_min[0] + lb_max[0]) / 2, lb_min[1] + .02, (lb_min[2] + lb_max[2]) / 2])

def camera(view, aspect):
    if A.camfile:
        import json as _js
        cj = _js.load(open(A.camfile))
        # the file's points are already in the yawed (root) frame: render with no extra yaw
        return np.array(cj['cam']), np.array(cj['look']), 30, 0.0
    tanH = np.tan(np.radians(15)) * max(.1, aspect)
    if view == 'front':
        look = np.array([0, .1, 0.]); cam = look + np.array([0, .4, -6.6]) * max(1., 1. / (6.6 * tanH)); fov = 30
        yawv = np.radians(14 + 0)   # at t ~ RiseEnd the yaw is ~14
        return cam, look, fov, np.radians(6.0)
    mouth = Ry @ mouth_local
    look = mouth + Ry @ np.array([0, -.55, -.35])
    cam = mouth + Ry @ (np.array([0, 2.9, -3.9]) * max(1., 1.05 / (4.86 * tanH)))
    return cam, look, 30, yaw

def render(view):
    W_, H_ = A.w, A.h
    cam, look, fov, yw = camera(view, W_ / H_)
    Ryv = np.array([[np.cos(yw), 0, np.sin(yw)], [0, 1, 0], [-np.sin(yw), 0, np.cos(yw)]])
    fwd = look - cam; fwd /= np.linalg.norm(fwd)
    right = np.cross([0, 1, 0], fwd); right /= np.linalg.norm(right)
    up = np.cross(fwd, right)
    f = 1 / np.tan(np.radians(fov) / 2)
    key = np.array([-.5, .75, -.45]); key /= np.linalg.norm(key)
    lining = tolin([.17, .105, .07])
    sel = [i for i, s in enumerate(show) if s and parts[i]['name'] not in HIDE_SET]
    TOTAL_AREA = 0.0
    for j in sel:
        Tj = parts[j]['T']; Pj = Pw[j]
        if len(Tj): TOTAL_AREA += 0.5 * np.linalg.norm(np.cross(Pj[Tj[:, 1]] - Pj[Tj[:, 0]], Pj[Tj[:, 2]] - Pj[Tj[:, 0]]), axis=1).sum()
    rng = np.random.default_rng(7)
    zbuf = np.full(H_ * W_, np.inf); cbuf = np.zeros((H_ * W_, 3), np.float32)
    Hh, Wa, _ = alb_lin.shape
    for i in sel:
        p = parts[i]; T = p['T']
        if not len(T): continue
        Ryp = Ry if A.camfile else Ryv
        P = Pw[i] @ Ryp.T; N = Nw[i] @ Ryp.T
        a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]
        fn = np.cross(b - a, c - a); area = np.linalg.norm(fn, axis=1) * .5
        ns = max(1000, int(A.ns * area.sum() / max(1e-9, TOTAL_AREA)))
        tri = rng.choice(len(T), ns, p=area / max(1e-12, area.sum()))
        r1 = np.sqrt(rng.random(ns)); r2 = rng.random(ns)
        w = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1)
        pts = (a[tri] * w[:, :1] + b[tri] * w[:, 1:2] + c[tri] * w[:, 2:])
        # back-face cull with the face normal (Cull Back)
        fnn = fn[tri]
        vis = np.einsum('ij,ij->i', fnn, cam - pts) > 0
        pts = pts[vis]; tri = tri[vis]; w = w[vis]
        nrm = (N[T[tri, 0]] * w[:, :1] + N[T[tri, 1]] * w[:, 1:2] + N[T[tri, 2]] * w[:, 2:])
        nrm /= np.maximum(1e-9, np.linalg.norm(nrm, axis=1))[:, None]
        uv = (p['UV'][T[tri, 0]] * w[:, :1] + p['UV'][T[tri, 1]] * w[:, 1:2] + p['UV'][T[tri, 2]] * w[:, 2:])
        # Unity uv (u, 1 - v) back to image rows: row = (1 - v_unity) * H
        px = np.clip((uv[:, 0] % 1) * Wa, 0, Wa - 1).astype(int); py = np.clip((1 - (uv[:, 1] % 1)) * Hh, 0, Hh - 1).astype(int)
        col = alb_lin[py, px]
        Fv = p['F'][T[tri, 0]].astype(np.int32)
        nrm_raw = nrm.copy()
        nrm[Fv == 2] *= -1                             # as MenuPropLit: only an inside face is lit from its own side
        flat = Fv == 1
        col = col.copy()
        tx = Fv == 2
        if tx.any():
            bl = alb_blur[py[tx], px[tx]]
            lum = bl @ np.array([.2126, .7152, .0722], np.float32)
            bl = bl * .55 + lum[:, None] * .45
            col[tx] = bl * tolin(INNER) * (1 - A.innermix) + tolin(INNER_TONE) * A.innermix
        dk = Fv >= 100
        if dk.any():
            col[dk] = alb_soft[py[dk], px[dk]] * ((Fv[dk] - 100) / 100.0)[:, None]
        col[flat] = lining * (.6 + .4 * np.clip(nrm_raw[flat, 1], 0, 1))[:, None]
        if A.flagtint:
            col[Fv == 1] = col[Fv == 1] * .3 + np.array([.1, .2, 1.], np.float32) * .7
            col[Fv == 2] = col[Fv == 2] * .3 + np.array([1., 1., .1], np.float32) * .7
            col[Fv >= 100] = col[Fv >= 100] * .3 + np.array([1., .1, 1.], np.float32) * .7
        for tn, tc in TINTS.items():
            if p['name'] == tn or (tn.endswith('*') and p['name'].startswith(tn[:-1])):
                col = col * .3 + np.array(tc, np.float32) * .7
        ndl = nrm @ key
        lit = (ndl > -.05).astype(np.float32)
        if A.insidelit >= 0: lit[Fv == 2] = A.insidelit
        col = col * (.58 + .42 * lit)[:, None]
        # project
        d = pts - cam
        z = d @ fwd; x = d @ right; y = d @ up
        ok = z > .02
        sx = (x[ok] / z[ok]) * f * (H_ / 2) + W_ / 2   # vertical fov
        sy = H_ / 2 - (y[ok] / z[ok]) * f * (H_ / 2)
        ix = sx.astype(int); iy = sy.astype(int); zz = z[ok]; cc = col[ok]
        inb = (ix >= 0) & (ix < W_) & (iy >= 0) & (iy < H_)
        idx = iy[inb] * W_ + ix[inb]; zz = zz[inb]; cc = cc[inb]
        o = np.lexsort((zz, idx))
        idx, zz, cc = idx[o], zz[o], cc[o]
        first = np.ones(len(idx), bool); first[1:] = idx[1:] != idx[:-1]
        idx, zz, cc = idx[first], zz[first], cc[first]
        better = zz < zbuf[idx]
        zbuf[idx[better]] = zz[better]; cbuf[idx[better]] = cc[better]
    img = tosrgb(cbuf).reshape(H_, W_, 3)
    bg = (zbuf == np.inf).reshape(H_, W_)
    img[bg] = [.05, .05, .09]
    if A.safe:
        y0, y1 = int(H_ * (1 - .82)), int(H_ * (1 - .16)); x0, x1 = int(W_ * .04), int(W_ * .96)
        img[y0, x0:x1] = [1, .3, .3]; img[y1, x0:x1] = [1, .3, .3]; img[y0:y1, x0] = [1, .3, .3]; img[y0:y1, x1] = [1, .3, .3]
    return Image.fromarray((img * 255).astype(np.uint8))

views = ['front', 'rim'] if A.view == 'both' else [A.view]
ims = [render(v) for v in views]
out = Image.new('RGB', (sum(i.width for i in ims), ims[0].height))
x = 0
for im in ims: out.paste(im, (x, 0)); x += im.width
if A.crop:
    x0, y0, x1, y1 = map(int, A.crop.split(','))
    out = out.crop((x0, y0, x1, y1))
out.save(A.out); print('saved', A.out, out.size, 'opens', opens)
