# Q9l bag bake (owner 2026-11-12: "Improve the UI of the backpack. It has visual glitches."). Same split as bake_pack2.py
# (the owner's Meshy "Wanderer's Pack"; the closed bag draws exactly the owner's model), but what an opened part reveals is
# redone: Q5c's patches showed as flat dark-brown blobs and flat tan cut-outs with ragged edges (its in-game frames, 11-02).
#   - The strap ends (buckle, keeper, tongue below the hem) stay on the body: under them the model has only cloth painted with
#     the strap's colours, which no patch hid cleanly (strap_patch() is kept for a future split). The lid's straps slide out.
#   - Every moving part's underside and the mouth's inner wall are flag 2, the cloth's inside face (MenuPropLit: soft, dull,
#     mostly one inside tone, lit from that side), not a flat brown.
#   - Under a pocket's flap: the pocket's front panel (the flap's own front, 4 mm in) carrying the canvas just below the flap
#     mirrored up across its bottom edge (the strap + buckle band reflected sideways), tone-matched to the cloth round it,
#     its normals the source cloth's (the folds' light carries over), its top 2.4 cm darkening into the pocket's mouth.
#     The pocket's dark inside keeps only its main cavity (the ones round stray bits stood up to 4 cm proud: dark
#     scratches), 6 mm back and clamped behind the panel.
# Q9l2 (the Q9l capture review): the hinge web '~web.lid' at the lid's two corners (its second half of vertices follows the
#   lid in BagStage.UpdateWeb: the sky showed through the slit the corners leave), the side flaps open to 75 (was 108: their
#   ragged outer rim, spread over the flap and not separable, now stays against the pack), the mouth's bowl lit by depth.
# Flags (one byte per vertex; BagModels.PackMesh.FlagColor maps them): 0 surface, 1 flat cavity lining, 2 inside face,
# 100 + k: a patch whose albedo is multiplied by k / 100 (k <= 155).
# python3 bake_pack3.py <pack.glb> <out_dir>      (numpy + scipy, no Blender) -> out_dir/pack4.bytes (ships as pack_v3.bytes)
# Preview without Unity: render_v4.py (+ fit_sim.py for the fitted rim camera); the brown albedo: recolor_pack.py.
import sys, os, struct, gzip
import numpy as np
from scipy import ndimage
import segment as S
import bake_pack2 as B

CELL = .004          # patch grid (model units; the pack is ~1.9 tall, ~370 px at the rim in 1080p)


def frame_of(nrm):
    nrm = np.asarray(nrm, float); nrm = nrm / np.linalg.norm(nrm)
    up = np.array([0., 1., 0.])
    eu = np.cross(up, nrm)
    if np.linalg.norm(eu) < 1e-6: eu = np.cross([1., 0., 0.], nrm)
    eu /= np.linalg.norm(eu)
    ev = np.cross(nrm, eu); ev /= np.linalg.norm(ev)
    return nrm, eu, ev


def tri_samples(P, I, tris, per_area=2.0e6, min_n=6, rng=None):
    """Points on the given triangles (area-weighted), with their triangle index."""
    rng = rng or np.random.default_rng(11)
    a, b, c = P[I[tris, 0]], P[I[tris, 1]], P[I[tris, 2]]
    area = .5 * np.linalg.norm(np.cross(b - a, c - a), axis=1)
    n = np.maximum(min_n, np.ceil(area * per_area)).astype(int)
    rep = np.repeat(np.arange(len(tris)), n)
    r1 = np.sqrt(rng.random(len(rep))); r2 = rng.random(len(rep))
    w0, w1, w2 = 1 - r1, r1 * (1 - r2), r1 * r2
    pts = a[rep] * w0[:, None] + b[rep] * w1[:, None] + c[rep] * w2[:, None]
    return pts, tris[rep]


class Grid:
    """A 2D grid over a patch's plane (u along eu, v along ev, h along nrm from origin)."""
    def __init__(self, origin, nrm, lo, hi, pad):
        self.o = origin; self.n, self.eu, self.ev = frame_of(nrm)
        self.u0 = lo[0] - pad; self.v0 = lo[1] - pad
        self.nu = int(np.ceil((hi[0] - lo[0] + 2 * pad) / CELL)) + 1
        self.nv = int(np.ceil((hi[1] - lo[1] + 2 * pad) / CELL)) + 1

    def uvh(self, X):
        d = X - self.o
        return d @ self.eu, d @ self.ev, d @ self.n

    def cell(self, u, v):
        return np.floor((u - self.u0) / CELL).astype(int), np.floor((v - self.v0) / CELL).astype(int)

    def inb(self, i, j):
        return (i >= 0) & (i < self.nu) & (j >= 0) & (j < self.nv)

    def centre(self, i, j):
        return self.u0 + (i + .5) * CELL, self.v0 + (j + .5) * CELL

    def point(self, u, v, h):
        return self.o + np.outer(u, self.eu) + np.outer(v, self.ev) + np.outer(h, self.n)


def raster_front(g, P, I, tris, facing=.2):
    """Per cell the front-most (largest h) triangle among `tris` facing along the grid's normal: (tri id or -1, h)."""
    a, b, c = P[I[tris, 0]], P[I[tris, 1]], P[I[tris, 2]]
    cu, cv, _ = g.uvh((a + b + c) / 3)
    win = (cu > g.u0 - .02) & (cu < g.u0 + g.nu * CELL + .02) & (cv > g.v0 - .02) & (cv < g.v0 + g.nv * CELL + .02)
    fn = np.cross(b - a, c - a); fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    tris = tris[win & (fn @ g.n > facing)]
    if not len(tris):
        return np.full((g.nv, g.nu), -1, np.int64), np.full((g.nv, g.nu), np.nan)
    pts, tid = tri_samples(P, I, tris)
    u, v, h = g.uvh(pts)
    i, j = g.cell(u, v)
    ok = g.inb(i, j)
    i, j, h, tid = i[ok], j[ok], h[ok], tid[ok]
    flat = j * g.nu + i
    o = np.lexsort((-h, flat))
    flat, h, tid = flat[o], h[o], tid[o]
    first = np.ones(len(flat), bool); first[1:] = flat[1:] != flat[:-1]
    T = np.full(g.nu * g.nv, -1, np.int64); H = np.full(g.nu * g.nv, np.nan)
    T[flat[first]] = tid[first]; H[flat[first]] = h[first]
    return T.reshape(g.nv, g.nu), H.reshape(g.nv, g.nu)


def footprint(g, P, I, tris):
    """Cells the given triangles cover (projected along the normal), closed and hole-filled."""
    pts, _ = tri_samples(P, I, tris, per_area=4.0e6)
    u, v, _ = g.uvh(pts)
    i, j = g.cell(u, v)
    ok = g.inb(i, j)
    F = np.zeros((g.nv, g.nu), bool)
    F[j[ok], i[ok]] = True
    F = ndimage.binary_closing(F, iterations=2)
    F = ndimage.binary_fill_holes(F)
    return F


def membrane(known_h, unknown):
    """Heights over `unknown` cells relaxed (Laplace) from the known ones round them."""
    h = known_h.copy()
    have = ~np.isnan(h)
    # start from the nearest known value
    idx = ndimage.distance_transform_edt(~have, return_distances=False, return_indices=True)
    h = h[idx[0], idx[1]]
    fixed = have & ~unknown
    for _ in range(1500):
        p = np.pad(h, 1, mode='edge')
        avg = .25 * (p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:])
        h = np.where(fixed, h, avg)
    return h


def affine_uv(P, UV, I, t, X):
    """UV at points X (projected onto triangle t's plane, barycentric unclamped: the triangle's own affine map)."""
    a, b, c = P[I[t, 0]], P[I[t, 1]], P[I[t, 2]]
    v0, v1, v2 = b - a, c - a, X - a
    d00 = np.einsum('ij,ij->i', v0, v0); d01 = np.einsum('ij,ij->i', v0, v1); d11 = np.einsum('ij,ij->i', v1, v1)
    d20 = np.einsum('ij,ij->i', v2, v0); d21 = np.einsum('ij,ij->i', v2, v1)
    den = np.maximum(1e-18, d00 * d11 - d01 * d01)
    w1 = (d11 * d20 - d01 * d21) / den; w2 = (d00 * d21 - d01 * d20) / den
    w0 = 1 - w1 - w2
    return UV[I[t, 0]] * w0[:, None] + UV[I[t, 1]] * w1[:, None] + UV[I[t, 2]] * w2[:, None]


ALB = None


def lum_at(UVq):
    H_, W_, _ = ALB.shape
    x = np.clip((UVq[:, 0] % 1) * W_, 0, W_ - 1).astype(int); y = np.clip((UVq[:, 1] % 1) * H_, 0, H_ - 1).astype(int)
    c = ALB[y, x].astype(np.float32) / 255.0
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    return c @ np.array([.2126, .7152, .0722], np.float32)


def nan_blur(Z, sig):
    m = ~np.isnan(Z)
    a = ndimage.gaussian_filter(np.where(m, Z, 0.0), sig); w = ndimage.gaussian_filter(m.astype(float), sig)
    return np.where(w > 1e-3, a / np.maximum(w, 1e-6), np.nan)


def known_lum(g, P, UV, I, ownT, outside):
    """The own surface's texel luminance at each cell outside the patch (NaN elsewhere)."""
    L = np.full((g.nv, g.nu), np.nan)
    J, Iu = np.nonzero(outside & (ownT >= 0))
    if not len(J): return L
    u, v = g.centre(Iu, J)
    t = ownT[J, Iu]
    a = P[I[t, 0]]
    nrm = np.cross(P[I[t, 1]] - a, P[I[t, 2]] - a); nrm /= np.maximum(1e-12, np.linalg.norm(nrm, axis=1))[:, None]
    X0 = g.point(u, v, np.zeros(len(u)))
    # the point on the triangle's plane along the grid normal
    den = nrm @ g.n
    s_ = np.einsum('ij,ij->i', a - X0, nrm) / np.where(np.abs(den) < 1e-6, 1e-6, den)
    X = X0 + s_[:, None] * g.n[None, :]
    L[J, Iu] = lum_at(affine_uv(P, UV, I, t, X))
    return L


def build_patch(g, cells, Hgrid, depth, src_cell_of, srcT, srcH, P, UV, I, shade=None, tone=None, Nv=None):
    """A grid mesh over `cells` at height Hgrid - depth; each vertex's UV from its source cell (src_cell_of(i, j) ->
    (si, sj)) through that cell's front-most canvas triangle. Triangles whose UVs jump (two UV islands) get one
    triangle's affine map for all three corners (unshared). Returns (V, N, UV, F, T)."""
    nv, nu = cells.shape
    # vertices at cell centres of every patch cell
    J, Iu = np.nonzero(cells)
    vid = -np.ones((nv, nu), np.int64); vid[J, Iu] = np.arange(len(J))
    u, v = g.centre(Iu, J)
    h = Hgrid[J, Iu] - depth
    V = g.point(u, v, h)
    # normals from the height field
    gy, gx = np.gradient(Hgrid, CELL)
    nrm = g.n[None, :] - gx[J, Iu][:, None] * g.eu[None, :] - gy[J, Iu][:, None] * g.ev[None, :]
    nrm /= np.linalg.norm(nrm, axis=1)[:, None]
    # sources
    si, sj = src_cell_of(Iu, J)
    si = np.clip(si, 0, nu - 1); sj = np.clip(sj, 0, nv - 1)
    if (srcT < 0).any() and (srcT >= 0).any():
        fi = ndimage.distance_transform_edt(srcT < 0, return_distances=False, return_indices=True)
        srcT = srcT[fi[0], fi[1]]; srcH = srcH[fi[0], fi[1]]
    t = srcT[sj, si]
    su, sv = g.centre(si, sj)
    sh = srcH[sj, si]
    X = g.point(su, sv, np.nan_to_num(sh))
    UVv = affine_uv(P, UV, I, t, X)
    if Nv is not None:
        # the source cloth's own (smooth) normal, mirrored the way its texels were: the folds' light carries over
        a3, b3, c3 = P[I[t, 0]], P[I[t, 1]], P[I[t, 2]]
        v0, v1, v2 = b3 - a3, c3 - a3, X - a3
        d00 = np.einsum('ij,ij->i', v0, v0); d01 = np.einsum('ij,ij->i', v0, v1); d11 = np.einsum('ij,ij->i', v1, v1)
        d20 = np.einsum('ij,ij->i', v2, v0); d21 = np.einsum('ij,ij->i', v2, v1)
        den = np.maximum(1e-18, d00 * d11 - d01 * d01)
        w1 = np.clip((d11 * d20 - d01 * d21) / den, 0, 1); w2 = np.clip((d00 * d21 - d01 * d20) / den, 0, 1)
        w0 = np.clip(1 - w1 - w2, 0, 1)
        ns = Nv[I[t, 0]] * w0[:, None] + Nv[I[t, 1]] * w1[:, None] + Nv[I[t, 2]] * w2[:, None]
        cu_ = ns @ g.eu; cv_ = ns @ g.ev; cn_ = ns @ g.n
        cu_ = np.where(si != Iu, -cu_, cu_); cv_ = np.where(sj != J, -cv_, cv_)
        nt = cu_[:, None] * g.eu[None, :] + cv_[:, None] * g.ev[None, :] + np.abs(cn_)[:, None] * g.n[None, :]
        # rebased on the patch's own slope (the height field's normal) so the light still follows its shape
        base = g.n[None, :] * 1.0
        nrm = nrm + (nt - base)
        nrm /= np.maximum(1e-9, np.linalg.norm(nrm, axis=1))[:, None]
    # triangles: two per 2x2 block of patch cells
    a = vid[:-1, :-1]; b = vid[:-1, 1:]; c = vid[1:, :-1]; d = vid[1:, 1:]
    full = (a >= 0) & (b >= 0) & (c >= 0) & (d >= 0)
    T = np.concatenate([np.stack([a[full], c[full], b[full]], 1), np.stack([b[full], c[full], d[full]], 1)])
    # face the normal (seen from outside)
    fa, fb, fc = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    fn = np.cross(fb - fa, fc - fa)
    flip = fn @ g.n < 0
    T[flip] = T[flip][:, [0, 2, 1]]
    # UV jumps: an edge whose UV length is far over the 3D length (the mirror keeps scale ~1)
    e3 = np.stack([np.linalg.norm(V[T[:, k]] - V[T[:, (k + 1) % 3]], axis=1) for k in range(3)], 1)
    eu_ = np.stack([np.linalg.norm(UVv[T[:, k]] - UVv[T[:, (k + 1) % 3]], axis=1) for k in range(3)], 1)
    ratio = eu_ / np.maximum(1e-9, e3)
    med = np.median(ratio)
    bad = (ratio > 3.5 * med).any(1) | (t[T] != t[T[:, :1]]).any(1) & (ratio > 2 * med).any(1)
    mult = np.ones(len(V))
    if shade is not None: mult *= shade(u, v)
    if tone is not None:
        # low-frequency brightness matched to the cloth round the hole (expected: relaxed in from the rim)
        Fp_, Lknown = tone
        Ls = np.full((g.nv, g.nu), np.nan); Ls[J, Iu] = lum_at(UVv)
        Le = membrane(np.where(Fp_, np.nan, Lknown), Fp_)
        r = nan_blur(Le, 3.0) / np.maximum(1e-4, nan_blur(Ls, 3.0))
        r = np.clip(np.nan_to_num(r, nan=1.0), .6, 1.5)
        mult *= r[J, Iu]
    F = (100 + np.clip(np.round(mult * 100), 0, 155)).astype(np.uint8)   # every patch vertex: a tone (drawn a little soft)
    if bad.any():
        Tb = T[bad]
        nb = len(Tb)
        Vb = V[Tb].reshape(-1, 3); Nb = nrm[Tb].reshape(-1, 3); Fb = F[Tb].reshape(-1)
        tc = t[Tb[:, 0]]
        Xb = X[Tb].reshape(nb, 3, 3)
        UVb = np.concatenate([affine_uv(P, UV, I, tc, Xb[:, k]) [:, None, :] for k in range(3)], 1).reshape(-1, 2)
        base = len(V)
        V = np.concatenate([V, Vb]); nrm = np.concatenate([nrm, Nb]); UVv = np.concatenate([UVv, UVb]); F = np.concatenate([F, Fb])
        T = np.concatenate([T[~bad], base + np.arange(nb * 3).reshape(nb, 3)])
    return V, nrm, UVv, F, T, int(bad.sum())


def canvas_tris(part, mat, parts_ok):
    m = np.isin(part, parts_ok) & (mat == S.CANVAS)
    return np.flatnonzero(m)


def runs_mirror(row_ok, x):
    """For each x (column) in a row: x itself when row_ok[x], else reflected across the nearer end of the bad run."""
    n = len(row_ok)
    out = x.copy()
    bad = ~row_ok
    if not bad.any() or row_ok.sum() == 0: return out
    # run ends for every column
    lab, nlab = ndimage.label(bad)
    for k in range(1, nlab + 1):
        cols = np.flatnonzero(lab == k)
        a, b = cols[0], cols[-1]
        sel = (x >= a) & (x <= b)
        if not sel.any(): continue
        xs = x[sel]
        left = xs - a <= b - xs
        r = np.where(left, a - 1 - (xs - a), b + 1 + (b - xs))
        out[sel] = np.clip(r, 0, n - 1)
    return out


def strap_patch(P, N, UV, I, W, part, mat, pid, own, below_hem, part0=None):
    """A strap end's footprint on the cloth under it (own: 0 body below the hem, 1 lid above), canvas mirrored from beside
    the strap, 2 mm in."""
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    cy = (a[:, 1] + b[:, 1] + c[:, 1]) / 3
    pz = part0 if part0 is not None else part     # the footprint: the strap end as the split first cut it (its canvas
    sel = (pz == pid) & ((cy <= B.HEM) if below_hem else (cy > B.HEM))   # rim stays on the body, painted with the strap)
    tris = np.flatnonzero(sel)
    if len(tris) < 20: return None
    # the panel's normal: the own part's canvas round the strap
    Pt = P[I[tris]].reshape(-1, 3)
    from scipy.spatial import cKDTree
    sfn = np.cross(b[tris] - a[tris], c[tris] - a[tris]); sdir = sfn.sum(0); sdir /= np.linalg.norm(sdir)
    cen_all = (a + b + c) / 3
    cand = np.flatnonzero(part == own)
    d, _ = cKDTree(Pt).query(cen_all[cand], k=1, distance_upper_bound=.04)
    near = cand[np.isfinite(d)]
    fn = np.cross(b[near] - a[near], c[near] - a[near])
    fu = fn / np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    near_ok = (fu @ sdir) > .5
    nrm = fn[near_ok].sum(0); nrm /= np.linalg.norm(nrm)
    print('  strap', pid, 'own', own, 'normal', np.round(nrm, 3), 'from', int(near_ok.sum()), 'faces')
    g0 = Grid(Pt.mean(0), nrm, (0, 0), (0, 0), 0)
    u, v, _ = g0.uvh(Pt)
    g = Grid(Pt.mean(0), nrm, (u.min(), v.min()), (u.max(), v.max()), .16)
    Fp = footprint(g, P, I, tris)
    # the cloth round it: the own part's front-most surface (any material: the hole's rim is what the patch must meet)
    ownT, ownH = raster_front(g, P, I, np.flatnonzero(part == own))
    unknown = Fp
    known = np.where(unknown, np.nan, ownH)
    Hm = membrane(known, unknown) - .002
    # inside the footprint the cloth the strap hid (painted with the strap's colours) must not show: in front of it
    hid = Fp & ~np.isnan(ownH)
    Hm = np.where(hid, np.maximum(Hm, ownH + .0015), Hm)
    Hm = np.where(Fp, ndimage.maximum_filter(np.where(Fp, Hm, -9), 3), Hm)
    cells = ndimage.binary_dilation(Fp, iterations=2)
    srcT, srcH = ownT, ownH
    # each row: the strap's run (smoothed over rows); a cell in it takes the canvas mirrored across the nearer edge
    ci = int(np.round(np.median(np.nonzero(Fp)[1])))
    A_ = np.full(g.nv, -1.0); B_ = np.full(g.nv, -1.0)
    for jj in range(g.nv):
        row = cells[jj]
        if not row.any(): continue
        lab, n = ndimage.label(row)
        k = lab[ci] if row[ci] else lab[np.flatnonzero(row)[np.argmin(np.abs(np.flatnonzero(row) - ci))]]
        cols = np.flatnonzero(lab == k)
        A_[jj], B_[jj] = cols[0], cols[-1]
    okr = A_ >= 0
    if okr.sum() > 7:
        A_[okr] = ndimage.median_filter(A_[okr], 7); B_[okr] = ndimage.median_filter(B_[okr], 7)
    gap = 6                                            # 2.4 cm clear of the shadow the texture paints along the strap
    def src(i, j):
        a_ = A_[j]; b_ = B_[j]
        inrun = (a_ >= 0) & (i >= a_) & (i <= b_)
        left = (i - a_) <= (b_ - i)
        r = np.where(left, a_ - 1 - gap - (i - a_), b_ + 1 + gap + (b_ - i))
        return np.where(inrun, r, i).astype(int), j
    Lk = known_lum(g, P, UV, I, ownT, ~ndimage.binary_dilation(cells, iterations=5))
    return build_patch(g, cells, Hm, 0.0, src, srcT, srcH, P, UV, I, tone=(cells, Lk), Nv=N)


def pocket_panel(P, N, UV, I, W, part, mat, pid, nrm, mouth_y):
    """Under a pocket's flap: the pocket's front panel up to mouth_y (glTF y), 4 mm in, the canvas below the flap mirrored
    up across the flap's bottom edge; its top 2.4 cm darken toward the open mouth."""
    tris = np.flatnonzero(part == pid)
    a, b, c = P[I[tris, 0]], P[I[tris, 1]], P[I[tris, 2]]
    fn = np.cross(b - a, c - a); fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    nrm = np.asarray(nrm, float)
    front = tris[(fn @ nrm) > .35]
    Pt = P[I[front]].reshape(-1, 3)
    g0 = Grid(Pt.mean(0), nrm, (0, 0), (0, 0), 0)
    u, v, _ = g0.uvh(Pt)
    g = Grid(Pt.mean(0), nrm, (u.min(), v.min()), (u.max(), v.max()), .20)
    Fp = footprint(g, P, I, front)
    flapT, flapH = raster_front(g, P, I, front)
    # the panel's shape: the flap's own front, 4 mm in (its fabric's thickness); round it the nearest flap height
    have_f = ~np.isnan(flapH)
    fi = ndimage.distance_transform_edt(~have_f, return_distances=False, return_indices=True)
    Hp = flapH[fi[0], fi[1]]
    Hp = ndimage.uniform_filter(Hp, 3)
    # rows up to the mouth (glTF y): the grid's v is along ev (up for a front or side pocket)
    jj, ii = np.mgrid[0:g.nv, 0:g.nu]
    cu, cv = g.centre(ii, jj)
    yv = (g.o[1] + cu * g.eu[1] + cv * g.ev[1])
    cells = ndimage.binary_dilation(Fp, iterations=2) & (yv <= mouth_y)
    coltop = np.where(Fp.any(0), g.nv - 1 - np.argmax(Fp[::-1], 0), 0)   # the fold: each column's highest footprint row
    srcT, srcH = raster_front(g, P, I, np.flatnonzero(part == 0))
    have = (srcT >= 0) & (mat[np.maximum(srcT, 0)] == S.CANVAS) & ~Fp
    # the flap's bottom edge per column (smoothed)
    any_col = Fp.any(0)
    bottom = np.where(any_col, Fp.argmax(0), 0).astype(float)
    if any_col.sum() > 9: bottom[any_col] = ndimage.median_filter(bottom[any_col], 9)
    bottom = np.round(bottom).astype(int)
    # the band below the flap that is not canvas (the strap down to its buckle): columns mostly non-canvas there
    jb0 = int(np.median(bottom[any_col]))
    rows = slice(max(0, jb0 - 50), max(1, jb0 - 2))
    srcb = (srcT[rows] >= 0)
    bad_frac = ((~have[rows]) & srcb).sum(0) / np.maximum(1, srcb.sum(0))
    cols = np.flatnonzero(any_col)
    mid = int(np.round(cols.mean()))
    badc = (bad_frac > .25) & any_col
    lab, n = ndimage.label(badc)
    bandA, bandB = mid, mid - 1
    if n:
        best = min(range(1, n + 1), key=lambda k: abs(np.flatnonzero(lab == k).mean() - mid))
        cc = np.flatnonzero(lab == best)
        bandA, bandB = cc[0] - 7, cc[-1] + 7   # clear of the shadow the texture paints along the strap
    print('  pocket', pid, 'flap bottom row', jb0, 'band cols', bandA, bandB, 'of', g.nu)
    def src(i, j):
        jb = bottom[i]
        d = j - jb
        HS = 30                                            # 12 cm of canvas below the edge, mirrored back and forth
        pp = np.abs(((d + HS) % (2 * HS)) - HS)
        pp = np.where(d >= 0, pp, 0)
        sj = np.where(j >= jb, jb - 2 - pp, j)            # mirrored below the flap's edge (2 cells clear of the seam)
        sj = np.clip(sj, 0, g.nv - 1)
        inb_ = (i >= bandA) & (i <= bandB)
        left = (i - bandA) <= (bandB - i)
        si = np.where(inb_, np.where(left, bandA - 1 - (i - bandA), bandB + 1 + (bandB - i)), i)
        return np.clip(si, 0, g.nu - 1), sj
    def shade(u_, v_):
        ci, cj = g.cell(u_, v_)
        ci = np.clip(ci, 0, g.nu - 1)
        top = g.v0 + (coltop[ci] + 1) * CELL
        t = np.clip((top - v_) / .024, 0, 1)            # 0 at the fold .. 1 2.4 cm down
        return .38 + .62 * t ** .8
    bodyT, _ = raster_front(g, P, I, np.flatnonzero(part == 0))
    Lk = known_lum(g, P, UV, I, bodyT, ~ndimage.binary_dilation(Fp, iterations=2))
    # only the rim below and beside the flap counts (above it is the pack's front, another light)
    jj_, ii_ = np.mgrid[0:g.nv, 0:g.nu]
    Lk = np.where(jj_ <= bottom[np.clip(ii_, 0, g.nu - 1)] + 6, Lk, np.nan)
    POCKET_CLAMP[pid] = (g, cells, Hp)
    return build_patch(g, cells, Hp, .004, src, srcT, srcH, P, UV, I, shade=shade, tone=(ndimage.binary_dilation(Fp, iterations=2), Lk), Nv=N)


POCKET_CLAMP = {}


def clamp_behind_panel(pid, V):
    """Cavity vertices over the pocket's front panel go 6 mm behind it."""
    if pid not in POCKET_CLAMP: return V
    g, cells, Hp = POCKET_CLAMP[pid]
    u, v, h = g.uvh(V)
    i, j = g.cell(u, v)
    ok = g.inb(i, j)
    over = np.zeros(len(V), bool)
    lim = np.full(len(V), np.inf)
    lim[ok] = Hp[j[ok], i[ok]] - .006
    over[ok] = cells[j[ok], i[ok]] & (h[ok] > lim[ok])
    V = V.copy()
    V[over] = V[over] - np.outer(h[over] - lim[over], g.n)
    return V


def trim_strap_ends(part, mat, W, pids=(6, 7), keep_min=150, fill_rounds=4, P_=None, I_=None):
    """A strap end is its leather and steel: canvas the split gave it (texels darkened by the strap's painted shadow)
    goes back to the body, so it stays put when the strap flicks (it lifted with the strap as ragged tan flakes).
    Leather / steel pieces of at least keep_min triangles are kept, and any canvas / dark triangle they enclose
    (at least two kept neighbours) joins them."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    pairs = S.adjacency(W)
    n = len(part)
    for pid in pids:
        m = part == pid
        hard = m & ((mat == S.LEATHER) | (mat == S.METAL))
        e = hard[pairs[:, 0]] & hard[pairs[:, 1]]
        g = coo_matrix((np.ones(e.sum()), (pairs[e, 0], pairs[e, 1])), shape=(n, n))
        _, lab = connected_components(g, directed=False)
        keep = np.zeros(n, bool)
        labs, cnt = np.unique(lab[hard], return_counts=True)
        for L_, c_ in zip(labs, cnt):
            if c_ >= keep_min: keep |= (lab == L_) & hard
        soft = m & ~keep
        for _ in range(fill_rounds):
            kn = np.zeros(n, np.int32)
            a_, b_ = pairs[:, 0], pairs[:, 1]
            np.add.at(kn, a_[keep[b_]], 1); np.add.at(kn, b_[keep[a_]], 1)
            add = soft & ~keep & (kn >= 2)
            if not add.any(): break
            keep |= add
        # the strap's own shape: thin fringes (painted shadow read as leather) are opened away on its front projection
        if P_ is not None:
            kt = np.flatnonzero(m & keep)
            a_, b_, c_ = P_[I_[kt, 0]], P_[I_[kt, 1]], P_[I_[kt, 2]]
            fn = np.cross(b_ - a_, c_ - a_).sum(0); fn /= np.linalg.norm(fn)
            g = Grid(((a_ + b_ + c_) / 3).mean(0), fn, (0, 0), (0, 0), 0)
            cu, cv, _ = g.uvh((a_ + b_ + c_) / 3)
            g = Grid(((a_ + b_ + c_) / 3).mean(0), fn, (cu.min(), cv.min()), (cu.max(), cv.max()), .02)
            Fm = footprint(g, P_, I_, kt)
            Fo = ndimage.binary_opening(Fm, structure=np.ones((5, 5)), iterations=2)   # ~ 1.6 cm: the strap is wider
            ii, jj = g.cell(cu, cv)
            ok = g.inb(ii, jj)
            inside = np.zeros(len(kt), bool); inside[ok] = Fo[jj[ok], ii[ok]]
            keep[kt[~inside]] = False
        drop = m & ~keep
        part[drop] = 0
        print('TRIM', pid, 'kept', int((m & keep).sum()), 'back to the body', int(drop.sum()))
    return part


def hinge_web(P, I, part, pivot, max_axis=.16):
    """Q9l2: the lid's corners lift up to ~9 cm off the body as it swings back (a straight hinge, a rolled top), and the sky
    showed through the slit at both ends. The web: the lid / body border along the hinge at its two corners (border
    vertices within max_axis of the hinge axis, on the back half, |x| > .4), as two strips whose first half of vertices stays on the body and whose second half follows the
    lid (BagStage moves them each frame: '~web.lid'). Two-sided, flat lining. Returns (V, N, UV, F, T) in glTF or None."""
    lidT = part == 1
    bodyT = part == 0
    lv = np.unique(I[lidT].reshape(-1)); bv = np.unique(I[bodyT].reshape(-1))
    key = lambda X: np.round(X * 1e5).astype(np.int64)
    kb = set(map(tuple, key(P[bv])))
    border = np.array([i for i, k in zip(lv, map(tuple, key(P[lv]))) if k in kb])
    if len(border) < 8: return None
    piv = np.asarray(pivot, float)
    Q = P[border]
    d_axis = np.hypot(Q[:, 1] - piv[1], Q[:, 2] - piv[2])
    back = Q[:, 2] < piv[2] + .10                       # glTF: the back is -z
    sel = (d_axis < max_axis) & back & (np.abs(Q[:, 0]) > .40)   # the two corners (the middle shows no sky)
    Q = Q[sel]
    if len(Q) < 8: return None
    # one row of points along x (the hinge): the median of the border points per 1 cm bin, ends included
    rows = []
    for side in (-1, 1):                                # one strip per corner
        qs = Q[np.sign(Q[:, 0]) == side]
        if len(qs) < 4: continue
        xs = np.arange(qs[:, 0].min(), qs[:, 0].max() + 1e-6, .01)
        pts = [np.median(qs[np.abs(qs[:, 0] - x0) < .006], 0) for x0 in xs if (np.abs(qs[:, 0] - x0) < .006).any()]
        if len(pts) >= 2: rows.append(np.array(pts))
    if not rows: return None
    pts = np.concatenate(rows)
    n = len(pts)
    V = np.concatenate([pts, pts])                      # 0..n-1 the body's side, n..2n-1 the lid's (moved by BagStage)
    T = []
    base = 0
    for row in rows:
        for k in range(base, base + len(row) - 1):
            a, b, c, d = k, k + 1, n + k + 1, n + k
            T += [(a, b, c), (a, c, d), (a, c, b), (a, d, c)]   # both faces
        base += len(row)
    T = np.array(T, np.int64)
    Nn = np.tile([0., 0., -1.], (len(V), 1))            # toward the back (glTF -z); flat lining ignores most of it
    return V, Nn, np.zeros((len(V), 2)), np.ones(len(V), np.uint8), T


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    P, UV, I, alb = S.load(src)
    import json as _j, struct as _s
    b = open(src, 'rb').read(); jl = _s.unpack('<I', b[12:16])[0]; j = _j.loads(b[20:20 + jl]); bin0 = 20 + jl + 8
    a = j['accessors'][j['meshes'][0]['primitives'][0]['attributes']['NORMAL']]; bv = j['bufferViews'][a['bufferView']]
    N = np.frombuffer(b, np.float32, a['count'] * 3, bin0 + bv.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, 3).astype(np.float64)
    B.CANVAS_ALB = alb
    global ALB
    ALB = alb
    part, mat, W = B.segment_parts(P, UV, I, alb)
    # Q9l: the strap ends (buckle, keeper, tongue below the hem) stay on the pack: under them the model has only cloth
    # painted with the strap's colours, which no patch hid cleanly. The lid's straps slide out of the buckles instead.
    part[(part == 6) | (part == 7)] = 0
    names = ['body', 'lid', 'pocket_fl', 'pocket_fr', 'pocket_sl', 'pocket_sr']
    part_shut = part   # (Q9l2 tried pulling the flaps' ragged rims out; they are spread over the flap: not separable)
    for pid, nm in enumerate(names): print('PART', nm, int((part == pid).sum()))
    groups, loops = B.patch_holes(P, N, UV, I, W, part_shut, list(range(1, 6)), deep_pid=1)
    print('PATCH loops', loops, {names[g]: len(v[4]) for g, v in groups.items()})
    bV, bN, bUV, bF, bT = B.bowl(P, I, part_shut)
    # Q9l2: the mouth's bowl lit by depth (its rim ring faces up, its floor down): no more one flat brown oval
    K_ = (len(bV) - 1) // 2
    bN = bN.copy(); bN[K_:] = [0., -1., 0.]
    spec = {
        'body': (-1, (0, 0, 0), (1, 0, 0), 0),
        'lid': (0, B.HINGE, (1, 0, 0), 118),
        'pocket_fl': (0, 'top', (1, 0, 0), 112), 'pocket_fr': (0, 'top', (1, 0, 0), 112),
        # Q9l2: the side flaps open to 75 (was 108): their ragged outer rim stays against the pack, not the sky
        'pocket_sl': (0, 'top', (0, 0, -1), 75), 'pocket_sr': (0, 'top', (0, 0, 1), 75),
        'strap_l': (1, 'top', (1, 0, 0), 38), 'strap_r': (1, 'top', (1, 0, 0), 38),
    }
    pivots = {}
    for pid, nm in enumerate(names):
        mask = part == pid
        mask = part_shut == pid
        pivots[nm] = B.pivot_of(P[I[mask]].reshape(-1, 3), spec[nm][1]) if pid != 0 else np.zeros(3)
    pieces = []
    for pid, nm in enumerate(names):
        Pp, Np, UVp, F, T = B.part_mesh(P, N, UV, I, part == pid, underside=False)
        parent, _, axis, deg = spec[nm]
        pieces.append((nm, parent, pivots[nm], axis, deg, (Pp, Np, UVp, F, T)))

    def underside(mask):
        Pp, Np, UVp, F, T = B.part_mesh(P, N, UV, I, mask, underside=False)
        return Pp, Np, UVp, np.full(len(Pp), 2, np.uint8), T[:, [0, 2, 1]]   # the same triangles turned inward, textured

    for pid in range(1, len(names)):
        nm = names[pid]
        pieces.append(('~under.' + nm, pid, pivots[nm], (1, 0, 0), 0, underside(part == pid)))
    web = hinge_web(P, I, part_shut, B.HINGE)
    if web is not None:
        pieces.append(('~web.lid', 0, np.zeros(3), (1, 0, 0), 0, web))
        print('WEB', len(web[0]) // 2, 'points along the hinge')
    a_, b_, c_ = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    Cy = (a_[:, 1] + b_[:, 1] + c_[:, 1]) / 3; Cz = (a_[:, 2] + b_[:, 2] + c_[:, 2]) / 3
    inner = (part_shut == 0) & (Cy > B.HEM - .04) & (Cy < B.HINGE[1] + .02) & (Cz > -.30)
    iP, iN, iUV, iF, iT = underside(inner)
    mP = np.concatenate([iP, bV]); mN = np.concatenate([iN, bN]); mUV = np.concatenate([iUV, bUV])
    mF = np.concatenate([iF, bF]); mT = np.concatenate([iT, bT + len(iP)])
    pieces.append(('~mouth.lid', 0, np.zeros(3), (1, 0, 0), 0, (mP, mN, mUV, mF, mT)))
    # the pockets' insides (dark cavities) and the lid's small gaps, as before
    PNORM = {2: (0, 0, 1), 3: (0, 0, 1), 4: (-1, 0, 0), 5: (1, 0, 0)}
    panels = []
    # Q9l: each pocket's front panel under its flap
    pmouth = {2: 1.0, 3: 1.0, 4: 1.0, 5: 1.0}   # the whole front-facing flap: its top darkens into the mouth
    for pid in (2, 3, 4, 5):
        r = pocket_panel(P, N, UV, I, W, part_shut, mat, pid, PNORM[pid], pmouth[pid])
        V, Nn, U, Fl, T, nbad = r
        print('PANEL', names[pid], 'verts', len(V), 'tris', len(T), 'unshared', nbad)
        panels.append(('~cave.' + names[pid], 0, np.zeros(3), (1, 0, 0), 0, (V, Nn, U, Fl, T)))
    pnorm = {2: (0, 0, 1), 3: (0, 0, 1), 4: (-1, 0, 0), 5: (1, 0, 0)}
    for g, (V, Nn, U, Fl, T) in sorted(groups.items()):
        if g in pnorm:
            # Q9l: a pocket keeps only its main inside (the cavities round stray bits of pack left in the flap's footprint
            # took their depth from those bits' normals and stood up to 4 cm proud of the pocket: dark scratches), 6 mm
            # back, behind its front panel
            from scipy.sparse import coo_matrix
            from scipy.sparse.csgraph import connected_components
            nV = len(V)
            e = np.concatenate([T[:, [0, 1]], T[:, [1, 2]]])
            gm = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(nV, nV))
            nc, lab = connected_components(gm, directed=False)
            big = np.argmax(np.bincount(lab[T[:, 0]], minlength=nc))
            keepT = lab[T[:, 0]] == big
            used = np.unique(T[keepT].reshape(-1)); remap = -np.ones(nV, np.int64); remap[used] = np.arange(len(used))
            V, Nn, U, Fl, T = V[used], Nn[used], U[used], Fl[used], remap[T[keepT]]
            V = clamp_behind_panel(g, V - np.asarray(pnorm[g], float)[None, :] * .006)
            print('CAVITY', names[g], 'kept the main one of', nc, 'pieces:', len(T), 'tris')
        pieces.append(('~cave.' + names[g], 0, np.zeros(3), (1, 0, 0), 0, (V, Nn, U, Fl, T)))
    pieces += panels
    for g in ():   # (Q9l: the strap ends stay on the pack; strap_patch is kept for a future split)
        for below, own, parent, pv in ((True, 0, 0, np.zeros(3)), (False, 1, 1, pivots['lid'])):
            r = strap_patch(P, N, UV, I, W, part, mat, g, own, below, part0=part0)
            if r is None: continue
            V, Nn, U, Fl, T, nbad = r
            print('IMPRINT', names[g], 'below' if below else 'above', 'verts', len(V), 'tris', len(T), 'unshared', nbad)
            pieces.append(('~cave.' + names[g], parent, pv, (1, 0, 0), 0, (V, Nn, U, Fl, T)))
    payload = bytearray()
    payload += struct.pack('<i', len(pieces))
    for nm, parent, pv, axis, deg, (Pp, Np, UVp, F, T) in pieces:
        Pu, Nu, UVu, Tu = B.to_unity(Pp, Np, UVp, T)
        pvu = np.array([pv[0], pv[1], -pv[2]])
        nb = nm.encode()
        payload += struct.pack('<B', len(nb)) + nb
        payload += struct.pack('<i3f3ff', parent, *pvu, *axis, deg)
        payload += struct.pack('<i', len(Pu))
        payload += Pu.astype('<f4').tobytes() + Nu.astype('<f4').tobytes() + UVu.astype('<f4').tobytes()
        payload += F.astype(np.uint8).tobytes()
        payload += struct.pack('<i', Tu.size) + Tu.astype('<i4').tobytes()
        print('OUT', nm, 'parent', parent, 'verts', len(Pu), 'tris', len(Tu), 'flags', np.unique(F)[:6].tolist())
    raw = bytes(payload)
    with open(os.path.join(out, 'pack4.bytes'), 'wb') as f:
        f.write(b'PAK2'); f.write(gzip.compress(raw, 6))
    print('DONE raw', len(raw), 'gz', os.path.getsize(os.path.join(out, 'pack4.bytes')))


if __name__ == '__main__':
    main()
