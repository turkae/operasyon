"""Silah ve araç ortak altyapısı. Ölçüler Unity ekseninde verilir: x sağ, y yukarı, z ileri."""
import sys, os, math, faulthandler
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
import blendkit as k, parts as p, baking, export

faulthandler.enable()
OUT = os.environ.get('ART_OUT', '/home/user/operasyon/Assets/_Project/Art')
TMP = k.SCRATCH + '/work'
os.makedirs(TMP, exist_ok=True)


def U(x, y, z):
    return Vector((-x, -z, y))


def box(size, at, mat, pitch=0, yaw=0, roll=0, bevel=.003, segments=2, taper=None):
    """pitch>0: ön uç yukarı kalkar."""
    return p.box((size[0], size[2], size[1]), U(*at), (pitch, roll, yaw), mat, bevel, segments,
                 taper=taper)


def rod(a, b, r, mat, sides=20, r2=None, bevel=.0012):
    return p.between(U(*a), U(*b), r, mat, sides, bevel, radius2=r2)


def side(outline, width, mat, x=0, bevel=.003, segments=2):
    """outline: [(z, y)] yan görünüş; x ekseninde kalınlaşır."""
    return p.prism([(-z, y) for z, y in outline], width, (-x, 0, 0), mat=mat, bevel=bevel, segments=segments)


def turned(profile, a, b, mat, sides=28, bevel=0):
    """profile: [(yarıçap, 0..1 boyunca konum)]; a->b ekseninde tornalanmış parça."""
    a, b = U(*a), U(*b)
    d = b - a
    o = p.lathe([(r, t * d.length) for r, t in profile], (0, 0, 0), (0, 0, 0), mat, sides, bevel)
    o.data.transform(Matrix.Translation(a) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())
    return o


def tube(points, r, mat, sides=8):
    return p.tube([U(*q) for q in points], r, mat, sides)


def mirrored(objs):
    return list(objs) + [p.mirror_x(o) for o in objs]


def decal(text, size, at, mat_name, fg, bg, yaw=0, pitch=0, px=(1024, 256), **kw):
    im = p.lettering(text, f'{TMP}/{mat_name}.png', fg, bg, px, **kw)
    m = p.surf(mat_name, (1, 1, 1), rough=.55, noise=.03, diffuse=im)
    return p.quad(size, U(*at), (pitch, 0, yaw), m)


def finish(name, groups, size=2048, tris=None, lod=None, ao=.7, pivots=None, ao_distance=.3, normal_size=None,
           text_boost=1.6, extra_meta=None):
    """groups: {parça: [nesneler]} -> tek atlas, parça başına .bytes"""
    tagged = []
    p.apply_many([o for objs in groups.values() for o in objs])
    print('parça hazır', flush=True)
    for i, (part, objs) in enumerate(groups.items()):
        for o in objs:
            image = any(n.type == 'TEX_IMAGE' for m in o.data.materials for n in m.node_tree.nodes)
            if not o.data.uv_layers:
                o.data.uv_layers.new(name='UVMap')
            o.data.uv_layers[0].name = 'UVMap'
            a = o.data.attributes.new('part', 'FLOAT', 'FACE')
            a.data.foreach_set('value', [i] * len(o.data.polygons))
            tagged.append((o, image))
    plain = [o for o, im in tagged if not im]
    images = [o for o, im in tagged if im]
    body = baking.join(plain, 'plain')
    baking.smart_uv(body)
    if images:
        im = baking.join(images, 'images')
        s = im.data.attributes.new('uvscale', 'FLOAT', 'FACE')
        s.data.foreach_set('value', [text_boost] * len(im.data.polygons))
        body = baking.join([body, im], name)
    # hareketli parçalar AO'da gövdeyi karartmasın diye pişirmede ayrık durur
    print('açıldı', len(body.data.polygons), flush=True)
    baking.atlas(body, 'uvscale', shape='AABB', margin=.0015)
    print('paketlendi', flush=True)
    os.makedirs(OUT + '/Textures', exist_ok=True)
    os.makedirs(OUT + '/Meshes', exist_ok=True)
    baking.bake(body, f'{OUT}/Textures/{name}', size, ao=ao, ao_samples=20, mask=True, ao_distance=ao_distance,
                normal_size=normal_size or size)
    tag = np.empty(len(body.data.polygons), np.float32)
    body.data.attributes['part'].data.foreach_get('value', tag)
    for i, part in enumerate(groups):
        o = body.copy()
        o.data = body.data.copy()
        bpy.context.scene.collection.objects.link(o)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[j] for j in np.where(np.round(tag) != i)[0]], context='FACES')
        bm.to_mesh(o.data)
        bm.free()
        if pivots and part in pivots:
            o.data.transform(Matrix.Translation(-U(*pivots[part])))
        count = sum(len(q.vertices) - 2 for q in o.data.polygons)
        for level, target in enumerate(((tris or {}).get(part), (lod or {}).get(part))):
            if level and not target:
                continue
            q = o.copy()
            q.data = o.data.copy()
            bpy.context.scene.collection.objects.link(q)
            if target and count > target:
                m = q.modifiers.new('d', 'DECIMATE')
                m.ratio = target / count
                q = p.apply_all(q)
            export.write(f'{OUT}/Meshes/{name}_{part}{"_lod1" if level else ""}.bytes', q, 'Atlas', meta=extra_meta,
                         materials=[name])
            bpy.data.objects.remove(q)
        bpy.data.objects.remove(o)
    return body
