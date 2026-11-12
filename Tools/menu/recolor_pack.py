# Q9l (owner 2026-11-12: "Give the a backpack brown recolor."): the Wanderer's Pack albedo in brown. Each texel keeps its
# brightness relative to the tan canvas (the painted folds, seams and shading stay as they are) and takes one brown hue,
# scaled so the canvas lands on the target brown; a little of its own hue is kept (leather stays a touch redder than
# canvas). Grey steel (saturation under ~0.05) keeps its own colour. Works on any image of the pack (the
# albedo and the BAG icon). Linear-light maths.
# python3 recolor_pack.py <in.png> <out.png> [target sRGB r,g,b for the canvas median] [own-hue share]
import sys, numpy as np
from PIL import Image
src, dst = sys.argv[1], sys.argv[2]
target = np.array([float(x) for x in (sys.argv[3] if len(sys.argv) > 3 else '.46,.30,.18').split(',')])
keep = float(sys.argv[4]) if len(sys.argv) > 4 else .25
def lin(c): return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
Y = np.array([.2126, .7152, .0722])
im = Image.open(src); mode = im.mode
a = np.asarray(im.convert('RGBA')).astype(np.float64) / 255.0
rgb = a[..., :3]
L = lin(rgb)
canvas = lin(np.array([.675, .561, .408]))       # the tan canvas' median (measured on pack_albedo.png)
tl = lin(target)
k = (tl @ Y) / (canvas @ Y)                       # brightness: canvas -> the target's
tint = tl / (tl @ Y)                              # the brown, unit luminance
lum = L @ Y
brown = lum[..., None] * k * tint[None, None, :]
own = L * k * (tint / np.maximum(1e-6, (L @ Y)[..., None] / np.maximum(1e-6, lum[..., None])))  # placeholder (same as L*k)
own = L * k
out = brown * (1 - keep) + own * keep
mx = rgb.max(-1); mn = rgb.min(-1)
sat = np.where(mx > 1e-4, (mx - mn) / np.maximum(mx, 1e-4), 0)
w = np.clip((sat - .045) / .05, 0, 1); w = w * w * (3 - 2 * w)   # steel (saturation ~.03) keeps its colour; Q9l2: the
# canvas' pale highlights (saturation .05-.2) go brown too (kept, they read as a bleached, speckled glare on the brown icon)
res = srgb(L * (1 - w[..., None]) + out * w[..., None])
a[..., :3] = res
o = Image.fromarray(np.clip(np.round(a * 255), 0, 255).astype(np.uint8), 'RGBA')
if mode == 'RGB': o = o.convert('RGB')
o.save(dst)
print('saved', dst, 'k', round(float(k), 3), 'canvas ->', np.round(srgb(canvas * k * 0 + (canvas @ Y) * k * tint * (1 - keep) + canvas * k * keep), 3))
