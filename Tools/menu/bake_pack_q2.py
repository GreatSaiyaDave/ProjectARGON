# The owner's Meshy "Wanderer's Pack" (the basic brown backpack) -> the inventory's opening backpack.
# blender -b --factory-startup --python bake_pack.py -- <pack.glb> <out_dir>
# Nothing of the sculpt changes: its faces, UVs and textures are kept as they are. The top flap (with the bedroll)
# is cut free along one gently slanted plane (front y_g 0.46 .. back y_g 0.66, glTF frame) so it can hinge open at the back;
# the shoulder straps stay on the body. The cut is capped: the body gets a dark lined cavity (the way in), the
# flap a dark underside. Output: pack.bytes ("PAK1": hinge, then body and flap: positions, normals, uvs, a lining
# flag per vertex, indices; Unity frame = glTF (x, y, -z): the front looks at a camera on -Z), base colour PNG and
# a 512 px icon (the closed pack, three-quarter front, transparent).
import bpy, bmesh, sys, os, struct, math
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = args[0], args[1]
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = obj.data
mat = me.materials[0]

# ---------------------------------------------------------------- the icon (the closed pack, before any cut)
sc = bpy.context.scene
try:
    sc.render.engine = 'BLENDER_EEVEE_NEXT'
except TypeError:
    try:
        sc.render.engine = 'BLENDER_EEVEE'
    except TypeError:
        sc.render.engine = 'CYCLES'
sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 512
sc.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new('w'); sc.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[0].default_value = (0.32, 0.30, 0.36, 1); bg.inputs[1].default_value = 0.65
cam = bpy.data.cameras.new('cam'); cam.lens = 60
co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
co.location = Vector((-1.9, -4.6, 1.25))   # Blender frame: front = -Y, up = +Z
co.rotation_euler = (Vector((0, 0, -0.02)) - co.location).to_track_quat('-Z', 'Y').to_euler()
for name, loc, power, size in (('key', (-3.5, -3.0, 4.5), 500, 3.0), ('fill', (4.0, -2.0, 1.5), 170, 4.0), ('rim', (1.5, 4.0, 3.5), 380, 2.0)):
    l = bpy.data.lights.new(name, 'AREA'); l.energy = power; l.size = size
    lo = bpy.data.objects.new(name, l); sc.collection.objects.link(lo); lo.location = Vector(loc)
    lo.rotation_euler = (Vector((0, 0, 0)) - lo.location).to_track_quat('-Z', 'Y').to_euler()
sc.render.filepath = os.path.join(OUT, 'pack_icon.png')
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- the base colour, as it is
bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
img = None
for l in bsdf.inputs['Base Color'].links:
    if l.from_node.type == 'TEX_IMAGE': img = l.from_node.image
if img is not None:
    img.filepath_raw = os.path.join(OUT, 'pack_albedo.png'); img.file_format = 'PNG'; img.save()

# ---------------------------------------------------------------- the cut (Blender frame: x, y_b = -z_g, z_b = y_g)
bm = bmesh.new(); bm.from_mesh(me)
# the glTF import keeps every UV seam split: weld positions first (UVs live on the corners, so nothing visible changes),
# so the only open edges after the cut are the cut itself
bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
p0 = Vector((0, -0.62, 0.46))                   # the front of the opening (y_g 0.46: the buckled straps stay on the body)
d = Vector((0, 0.92, 0.20))                     # toward the back hinge (y_g 0.66 at z_g -0.30)
n = Vector((0, -d.z, d.y)).normalized()         # "above" = the flap side
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=p0, plane_no=n)
bm.faces.ensure_lookup_table()
def above(f):
    c = f.calc_center_median()
    return (c - p0).dot(n) > 0 and c.y < 0.32   # the straps (z_g < -0.32) stay on the body
lid_faces = set(f for f in bm.faces if above(f))
lining = bm.faces.layers.int.new('lining')

def part(keep_lid):
    b = bm.copy()
    b.faces.ensure_lookup_table()
    lay = b.faces.layers.int.get('lining')
    kill = [f for f in b.faces if (above(f) != keep_lid)]
    bmesh.ops.delete(b, geom=kill, context='FACES')
    edges = [e for e in b.edges if e.is_boundary and all(abs((v.co - p0).dot(n)) < 0.004 for v in e.verts)]
    res = bmesh.ops.holes_fill(b, edges=edges, sides=0)
    new = res.get('faces', [])
    big = [f for f in new if f.calc_area() > 0.02]
    for f in new: f[lay] = 1
    if not keep_lid and big:
        # the way in: inset the mouth, then sink it into a lined cavity
        ins = bmesh.ops.inset_region(b, faces=big, thickness=0.035, depth=0.0)
        for f in ins.get('faces', []): f[lay] = 1
        ext = bmesh.ops.extrude_face_region(b, geom=big)
        verts = [v for v in ext['geom'] if isinstance(v, bmesh.types.BMVert)]
        cen = sum((v.co for v in verts), Vector()) / max(1, len(verts))
        for v in verts:
            v.co = cen + (v.co - cen) * 0.84 - n * 0.75
        for f in ext['geom']:
            if isinstance(f, bmesh.types.BMFace): f[lay] = 1
        for f in b.faces:
            if f[lay] == 0: continue
        bmesh.ops.recalc_face_normals(b, faces=[f for f in b.faces if f[lay] == 1])
    bmesh.ops.triangulate(b, faces=b.faces[:])
    m = bpy.data.meshes.new('lid' if keep_lid else 'body'); b.to_mesh(m); b.free()
    return m

def pack_mesh(m):
    m.calc_loop_triangles() if hasattr(m, 'calc_loop_triangles') else None
    nl = len(m.loops)
    vi = np.zeros(nl, np.int64); m.loops.foreach_get('vertex_index', vi)
    co = np.zeros(len(m.vertices) * 3, np.float32); m.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    cn = np.zeros(nl * 3, np.float32); m.corner_normals.foreach_get('vector', cn); cn = cn.reshape(-1, 3)
    uv = np.zeros(nl * 2, np.float32)
    if m.uv_layers: m.uv_layers[0].data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2)
    lin = np.zeros(len(m.polygons), np.int32)
    att = m.attributes.get('lining')
    if att is not None: att.data.foreach_get('value', lin)
    lt = np.zeros(len(m.loop_triangles) * 3, np.int64); m.loop_triangles.foreach_get('loops', lt)
    tp = np.zeros(len(m.loop_triangles), np.int64); m.loop_triangles.foreach_get('polygon_index', tp)
    flag = np.zeros(nl, np.float32)
    lp = np.zeros(len(m.loop_triangles) * 3, np.int64); lp[:] = np.repeat(tp, 3)
    flag[lt] = lin[lp]
    # Unity frame: (x_b, z_b, y_b) (a mirror: the winding flips)
    P = co[vi][:, [0, 2, 1]]; N = cn[:, [0, 2, 1]]
    key = np.concatenate([np.round(P * 1e5), np.round(N * 1e3), np.round(uv * 1e5), flag[:, None]], 1).astype(np.int64)
    uq, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.reshape(-1)
    tri = inv[lt].reshape(-1, 3)[:, [0, 2, 1]].reshape(-1)
    return P[first], N[first], uv[first], flag[first], tri.astype(np.int32)

body = pack_mesh(part(False)); lid = pack_mesh(part(True))
hinge = (0.0, 0.66, 0.30)   # Unity frame: y_g 0.66, z = -z_g = 0.30 (the back); axis +X (positive angles open it backward)
with open(os.path.join(OUT, 'pack.bytes'), 'wb') as f:
    f.write(b'PAK1'); f.write(struct.pack('<3f', *hinge)); f.write(struct.pack('<i', 2))
    for nm, (P, N, UV, FL, T) in (('body', body), ('lid', lid)):
        nb = nm.encode(); f.write(struct.pack('<B', len(nb)) + nb)
        f.write(struct.pack('<i', len(P)))
        f.write(P.astype('<f4').tobytes()); f.write(N.astype('<f4').tobytes()); f.write(UV.astype('<f4').tobytes())
        f.write((FL > 0).astype(np.uint8).tobytes())
        f.write(struct.pack('<i', len(T))); f.write(T.astype('<i4').tobytes())
        print('PART', nm, 'verts', len(P), 'tris', len(T) // 3, 'lining verts', int((FL > 0).sum()))
print('DONE', os.path.getsize(os.path.join(OUT, 'pack.bytes')))
