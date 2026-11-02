# Render a PAK2 pack (closed and opened) with the albedo, numpy point splats (no Blender).
# python3 render_pak2.py <pack3.bytes> <albedo source glb> <out.png> [open 0..1]
import sys, gzip, struct, io, json
import numpy as np
from PIL import Image

def load_pak2(p):
    b = open(p, 'rb').read()
    assert b[:4] == b'PAK2'
    d = gzip.decompress(b[4:]); o = 0
    def rd(fmt):
        nonlocal o
        v = struct.unpack_from(fmt, d, o); o += struct.calcsize(fmt); return v
    n, = rd('<i'); parts = []
    for _ in range(n):
        ln, = rd('<B'); name = d[o:o + ln].decode(); o += ln
        parent, px, py, pz, ax, ay, az, deg = rd('<i3f3ff')
        vc, = rd('<i')
        P = np.frombuffer(d, '<f4', vc * 3, o).reshape(-1, 3).astype(np.float64); o += vc * 12
        N = np.frombuffer(d, '<f4', vc * 3, o).reshape(-1, 3); o += vc * 12
        UV = np.frombuffer(d, '<f4', vc * 2, o).reshape(-1, 2).astype(np.float64); o += vc * 8
        F = np.frombuffer(d, np.uint8, vc, o); o += vc
        ic, = rd('<i')
        T = np.frombuffer(d, '<i4', ic, o).reshape(-1, 3); o += ic * 4
        parts.append(dict(name=name, parent=parent, pivot=np.array([px, py, pz]), axis=np.array([ax, ay, az]), deg=deg,
                          P=P, N=np.asarray(N, np.float64), UV=UV, F=F, T=T))
    return parts

def rot(axis, deg):
    a = np.asarray(axis, float); a /= np.linalg.norm(a); t = np.radians(deg)
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + np.sin(t) * K + (1 - np.cos(t)) * K @ K

def albedo(glb):
    b = open(glb, 'rb').read(); jl = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + jl]); bin0 = 20 + jl + 8
    im = j['images'][0]; bv = j['bufferViews'][im['bufferView']]
    return np.asarray(Image.open(io.BytesIO(b[bin0 + bv.get('byteOffset', 0):bin0 + bv.get('byteOffset', 0) + bv['byteLength']])).convert('RGB'))

def world(parts, k):
    """Each part's vertices posed at open fraction k (children ride their parent's pose)."""
    M = {}
    out = []
    for i, p in enumerate(parts):
        if p['parent'] < 0:
            R, tvec = np.eye(3), np.zeros(3)
        else:
            Rl = rot(p['axis'], p['deg'] * k)
            pr = parts[p['parent']]
            Rp, tp = M.get(p['parent'], (np.eye(3), np.zeros(3)))
            # local: rotate about own pivot, then the parent's pose
            R = Rp @ Rl
            tvec = Rp @ (p['pivot'] - Rl @ p['pivot']) + tp
        M[i] = (R, tvec)
        out.append((p['P'] @ R.T) + tvec)
    return out

def splat(parts, Pw, alb, views, S=760, NS=2_200_000):
    H, W, _ = alb.shape
    allp, allc = [], []
    tot = sum(len(p['T']) for p in parts)
    rng = np.random.default_rng(3)
    for p, P in zip(parts, Pw):
        T = p['T']
        a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]
        nrm = np.cross(b - a, c - a); area = np.linalg.norm(nrm, axis=1) * .5
        ns = max(1, int(NS * len(T) / tot))
        tri = rng.choice(len(T), ns, p=area / max(1e-12, area.sum()))
        r1 = np.sqrt(rng.random(ns)); r2 = rng.random(ns)
        w0, w1, w2 = 1 - r1, r1 * (1 - r2), r1 * r2
        pts = a[tri] * w0[:, None] + b[tri] * w1[:, None] + c[tri] * w2[:, None]
        uv = p['UV'][T[tri, 0]] * w0[:, None] + p['UV'][T[tri, 1]] * w1[:, None] + p['UV'][T[tri, 2]] * w2[:, None]
        px = np.clip((uv[:, 0] % 1) * W, 0, W - 1).astype(int); py = np.clip((1 - uv[:, 1] % 1) * H, 0, H - 1).astype(int)
        col = alb[py, px].astype(np.float32)
        lin = p['F'][T[tri, 0]] > 0
        col[lin] = [70, 45, 30]
        n = nrm[tri] / np.maximum(1e-12, np.linalg.norm(nrm[tri], axis=1))[:, None]
        allp.append(pts); allc.append(col); allp[-1] = np.concatenate([pts, n], 1)
    P = np.concatenate(allp); C = np.concatenate(allc)
    tiles = []
    for name, fn in views:
        sx, sy, dep, facing = fn(P)
        keep = facing > 0                       # back-face culled, as the shader does
        sc = (S - 40) / 2.4
        ix = ((sx[keep] + 1.2) * sc + 20).astype(int); iy = (S - ((sy[keep] + 1.2) * sc + 20)).astype(int)
        ok = (ix >= 0) & (ix < S) & (iy >= 0) & (iy < S)
        d = dep[keep][ok]; o = np.argsort(d)
        img = np.zeros((S, S, 3), np.uint8) + 18
        img[iy[ok][o], ix[ok][o]] = np.clip(C[keep][ok][o], 0, 255).astype(np.uint8)
        tiles.append(Image.fromarray(img))
    sheet = Image.new('RGB', (S * len(tiles), S))
    for i, t in enumerate(tiles): sheet.paste(t, (i * S, 0))
    return sheet

if __name__ == '__main__':
    parts = load_pak2(sys.argv[1]); alb = albedo(sys.argv[2]); k = float(sys.argv[4]) if len(sys.argv) > 4 else 0.0
    Pw = world(parts, k)
    # Unity frame: front looks at -Z (a camera on -Z). Views: front (from -Z), three-quarter, side (from -X), top-front
    def front(P): return P[:, 0], P[:, 1], -P[:, 2], -P[:, 5]
    def side(P): return P[:, 2], P[:, 1], -P[:, 0], -P[:, 3]
    def tq(P):
        a = np.radians(35); x = P[:, 0] * np.cos(a) + P[:, 2] * np.sin(a); z = -P[:, 0] * np.sin(a) + P[:, 2] * np.cos(a)
        nz = -P[:, 3] * np.sin(a) + P[:, 5] * np.cos(a)
        return x, P[:, 1], -z, -nz
    def topf(P):
        a = np.radians(55); y = P[:, 1] * np.cos(a) + P[:, 2] * np.sin(a); z = -P[:, 1] * np.sin(a) + P[:, 2] * np.cos(a)
        nz = -P[:, 4] * np.sin(a) + P[:, 5] * np.cos(a)
        return P[:, 0], y, -z, -nz
    sheet = splat(parts, Pw, alb, [('front', front), ('tq', tq), ('side', side), ('top', topf)])
    sheet.save(sys.argv[3]); print('saved', sys.argv[3])
