"""Ortak modelleme parçaları ve pişirilebilir yüzey malzemeleri."""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix, Euler
from PIL import Image, ImageDraw, ImageFont
import blendkit as k

_surfaces = {}


def forget():
    _surfaces.clear()


def surf(name, color, rough=0.6, metal=0.0, noise=0.12, scale=18.0, bump=0.0, bump_scale=400.0, wear=0.0,
         wear_color=(0.45, 0.44, 0.42), dirt=0.0, dirt_color=(0.23, 0.17, 0.11), camo=None, camo_scale=9.0,
         diffuse=None, normal=None, rough_noise=0.12, edge=0.004, dirt_height=None, gain=1.0):
    """camo: [(eşik, renk), ...]; diffuse: gri tonlu/gerçek doku, renkle çarpılır."""
    if name in _surfaces:
        return _surfaces[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes, nt.links
    b = N.get('Principled BSDF')
    coord = N.new('ShaderNodeTexCoord').outputs['Object']

    def mix(kind, fac, a, c):
        n = N.new('ShaderNodeMix')
        n.data_type = 'RGBA'
        n.blend_type = kind
        n.clamp_result = True
        for value, slot in ((fac, 0), (a, 6), (c, 7)):
            if isinstance(value, (int, float)):
                n.inputs[slot].default_value = value
            elif isinstance(value, tuple):
                n.inputs[slot].default_value = (*value[:3], 1)
            else:
                L.new(value, n.inputs[slot])
        return n.outputs[2]

    def noise_tex(sc, detail=5.0, rough_=0.6):
        n = N.new('ShaderNodeTexNoise')
        n.inputs['Scale'].default_value = sc
        n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = rough_
        L.new(coord, n.inputs['Vector'])
        return n.outputs['Fac']

    def ramp(src, stops, constant=False):
        r = N.new('ShaderNodeValToRGB')
        if constant:
            r.color_ramp.interpolation = 'CONSTANT'
        e = r.color_ramp.elements
        while len(e) > 1:
            e.remove(e[-1])
        e[0].position, e[0].color = stops[0][0], (*stops[0][1], 1)
        for p, c in stops[1:]:
            q = e.new(p)
            q.color = (*c, 1)
        L.new(src, r.inputs[0])
        return r.outputs[0]

    out = tuple(color)
    if camo:
        out = ramp(noise_tex(camo_scale, 2.5, 0.55), camo, True)
    if diffuse:
        t = N.new('ShaderNodeTexImage')
        t.image = k.image(diffuse)
        tone = t.outputs['Color']
        if gain != 1:
            tone = mix('MULTIPLY', 1.0, tone, (gain, gain, gain))
        out = mix('MULTIPLY', 1.0, out, tone)
    if noise:
        lo, hi = 1 - noise * 2, 1.0
        out = mix('MULTIPLY', 1.0, out, ramp(noise_tex(scale), [(0.3, (lo,) * 3), (0.7, (hi,) * 3)]))
    rough_out = None
    if rough_noise:
        rough_out = ramp(noise_tex(scale * 1.7), [(0.3, (max(0, rough - rough_noise),) * 3), (0.7, (min(1, rough + rough_noise),) * 3)])
    metal_out = None
    if wear:
        bevel = N.new('ShaderNodeBevel')
        bevel.samples = 6
        bevel.inputs['Radius'].default_value = edge
        geo = N.new('ShaderNodeNewGeometry')
        dot = N.new('ShaderNodeVectorMath')
        dot.operation = 'DOT_PRODUCT'
        L.new(bevel.outputs[0], dot.inputs[0])
        L.new(geo.outputs['Normal'], dot.inputs[1])
        inv = ramp(dot.outputs['Value'], [(0.9, (1, 1, 1)), (0.995, (0, 0, 0))])
        broken = ramp(noise_tex(70, 6, 0.7), [(0.42, (0, 0, 0)), (0.6, (1, 1, 1))])
        mask = mix('MULTIPLY', 1.0, inv, broken)
        mask = mix('MULTIPLY', 1.0, mask, (wear,) * 3)
        out = mix('MIX', mask, out, wear_color)
    if dirt:
        d = ramp(noise_tex(3.2, 7, 0.65), [(0.42, (0, 0, 0)), (0.72, (1, 1, 1))])
        d = mix('MULTIPLY', 1.0, d, (dirt,) * 3)
        if dirt_height:
            sep = N.new('ShaderNodeSeparateXYZ')
            L.new(coord, sep.inputs[0])
            low = ramp(sep.outputs['Z'], [(0.0, (1, 1, 1)), (min(1, dirt_height), (0, 0, 0))])
            extra = mix('MULTIPLY', 1.0, low, ramp(noise_tex(9, 7, 0.7), [(0.3, (.35,) * 3), (0.7, (1, 1, 1))]))
            d = mix('ADD', 1.0, d, extra)
        out = mix('MIX', d, out, dirt_color)
        rough_out = mix('MIX', d, rough_out if rough_out else (rough,) * 3, (0.92,) * 3)
    if isinstance(out, tuple):
        b.inputs['Base Color'].default_value = (*out, 1)
    else:
        L.new(out, b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if rough_out:
        L.new(rough_out, b.inputs['Roughness'])
    nrm = None
    if normal:
        t = N.new('ShaderNodeTexImage')
        t.image = k.image(normal, True)
        n = N.new('ShaderNodeNormalMap')
        L.new(t.outputs['Color'], n.inputs['Color'])
        nrm = n.outputs[0]
    if bump:
        n = N.new('ShaderNodeBump')
        n.inputs['Strength'].default_value = bump
        n.inputs['Distance'].default_value = 0.002
        L.new(noise_tex(bump_scale, 2, 0.5), n.inputs['Height'])
        if nrm:
            L.new(nrm, n.inputs['Normal'])
        nrm = n.outputs[0]
    if nrm:
        L.new(nrm, b.inputs['Normal'])
    _surfaces[name] = m
    return m


def _finish(bm, name, mat, bevel, segments, smooth, weight=True):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if mat:
        me.materials.append(mat)
    if bevel:
        m = ob.modifiers.new('b', 'BEVEL')
        m.width = bevel
        m.segments = segments
        m.limit_method = 'ANGLE'
        m.angle_limit = math.radians(35)
        m.harden_normals = False
    if smooth:
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    if weight and smooth:
        w = ob.modifiers.new('w', 'WEIGHTED_NORMAL')
        w.keep_sharp = True
        w.weight = 80
    return ob


def place(bm, at, rot):
    m = Matrix.Translation(at) @ (rot.to_matrix().to_4x4() if hasattr(rot, 'to_matrix') else
                                  Euler([math.radians(a) for a in rot]).to_matrix().to_4x4())
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)


def box(size, at=(0, 0, 0), rot=(0, 0, 0), mat=None, bevel=0.004, segments=2, taper=None, name='box', smooth=True):
    """taper: (üst x oranı, üst y oranı)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        if taper and v.co.z > 0:
            v.co.x *= taper[0]
            v.co.y *= taper[1]
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    place(bm, at, rot)
    return _finish(bm, name, mat, min(bevel, min(size) * .45), segments, smooth)


def cylinder(radius, length, at=(0, 0, 0), rot=(0, 0, 0), mat=None, sides=24, bevel=0.002, segments=2, radius2=None,
             name='cyl'):
    """Eksen: yerel Z."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius,
                          radius2=radius if radius2 is None else radius2, depth=length)
    place(bm, at, rot)
    return _finish(bm, name, mat, bevel, segments, True)


def between(a, b, radius, mat=None, sides=16, bevel=0.0015, radius2=None):
    a, b = Vector(a), Vector(b)
    d = b - a
    q = d.to_track_quat('Z', 'Y')
    return cylinder(radius, d.length, (a + b) / 2, q, mat, sides, bevel, radius2=radius2)


def lathe(profile, at=(0, 0, 0), rot=(0, 0, 0), mat=None, sides=32, bevel=0.0, closed=False, name='lathe'):
    """profile: [(yarıçap, z)], eksen Z."""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        if r < 1e-6:
            rings.append([bm.verts.new((0, 0, z))])
        else:
            rings.append([bm.verts.new((r * math.cos(i * math.tau / sides), r * math.sin(i * math.tau / sides), z))
                          for i in range(sides)])
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for p, q in pairs:
        for i in range(sides):
            j = (i + 1) % sides
            f = [p[i % len(p)], p[j % len(p)], q[j % len(q)], q[i % len(q)]]
            f = list(dict.fromkeys(f))
            if len(f) > 2:
                bm.faces.new(f)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    place(bm, at, rot)
    ob = _finish(bm, name, mat, bevel, 2, True)
    return ob


def prism(outline, depth, at=(0, 0, 0), rot=(0, 0, 0), mat=None, bevel=0.003, segments=2, name='prism', axis='X',
          taper=1.0):
    """2B dış çizgiyi (y,z) X ekseni boyunca ortalayarak uzatır."""
    bm = bmesh.new()
    sides = []
    for s in (-1, 1):
        sides.append([bm.verts.new((s * depth / 2, y * (taper if s > 0 else 1), z * (taper if s > 0 else 1)))
                      for y, z in outline])
    bm.faces.new(sides[0])
    bm.faces.new(sides[1][::-1])
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((sides[0][i], sides[1][i], sides[1][j], sides[0][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if axis == 'Z':
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix(((0, 1, 0), (0, 0, 1), (1, 0, 0))))
    place(bm, at, rot)
    return _finish(bm, name, mat, bevel, segments, True)


def loft(sections, mat=None, caps=True, bevel=0.0, name='loft', closed=True, smooth=True, segments=2):
    """Eş köşe sayılı kesitleri birleştirir."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in s] for s in sections]
    n = len(sections[0])
    for p, q in zip(rings, rings[1:]):
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            quad = [p[i], p[j], q[j], q[i]]
            if len({tuple(round(c, 6) for c in v.co) for v in quad}) > 2:
                bm.faces.new(quad)
    if caps and closed:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish(bm, name, mat, bevel, segments, smooth)


def tube(points, radius, mat=None, sides=10, name='tube', caps=True):
    """Kıvrımlı boru."""
    pts = [Vector(p) for p in points]
    sections = []
    ref = Vector((0, 0, 1))
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if abs(d.dot(ref)) > .95:
            ref = Vector((1, 0, 0)) if abs(d.x) < .9 else Vector((0, 1, 0))
        u = d.cross(ref).normalized()
        w = d.cross(u)
        ref = -w if False else ref
        r = radius[i] if hasattr(radius, '__len__') else radius
        sections.append([p + (u * math.cos(a * math.tau / sides) + w * math.sin(a * math.tau / sides)) * r
                         for a in range(sides)])
    return loft(sections, mat, caps, name=name)


def quad(size, at, rot, mat, name='quad', uv=(0, 0, 1, 1)):
    """XZ düzleminde, -Y yönüne bakan dokulu yüzey."""
    w, h = size[0] / 2, size[1] / 2
    ob = k.mesh_object(name, [(-w, 0, -h), (w, 0, -h), (w, 0, h), (-w, 0, h)], [(0, 1, 2, 3)],
                       [(uv[0], uv[1]), (uv[2], uv[1]), (uv[2], uv[3]), (uv[0], uv[3])], mat)
    ob.data.transform(Matrix.Translation(at) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4())
    return ob


def lettering(text, path, fg, bg, size=(512, 128), font='/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', pad=.12,
              border=None):
    im = Image.new('RGB', size, bg)
    d = ImageDraw.Draw(im)
    if border:
        d.rectangle([6, 6, size[0] - 7, size[1] - 7], outline=border, width=8)
    lines = text.split('\n')
    room = size[1] * (1 - pad * 2) / len(lines)
    pts = 10
    while True:
        f = ImageFont.truetype(font, pts + 2)
        boxes = [d.textbbox((0, 0), t, font=f) for t in lines]
        if max(b[2] - b[0] for b in boxes) > size[0] * (1 - pad * 2) or max(b[3] - b[1] for b in boxes) > room * .95:
            break
        pts += 2
    f = ImageFont.truetype(font, pts)
    for i, t in enumerate(lines):
        d.text((size[0] / 2, size[1] * pad + room * (i + .5)), t, font=f, fill=fg, anchor='mm')
    im.save(path)
    return path


def apply_all(ob):
    """Değiştiricileri ve dönüşümü ağa işler."""
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    me.transform(ob.matrix_world)
    groups = [g.name for g in ob.vertex_groups]
    new = bpy.data.objects.new(ob.name, me)
    bpy.context.scene.collection.objects.link(new)
    for g in groups:
        if g not in new.vertex_groups:
            new.vertex_groups.new(name=g)
    bpy.data.objects.remove(ob)
    return new


def apply_many(objects):
    """Tek değerlendirmeyle hepsini işler; yüzlerce parçada hızlı ve kararlıdır."""
    if any(o.modifiers for o in objects):
        dg = bpy.context.evaluated_depsgraph_get()
        fresh = [bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
                 if o.modifiers else None for o in objects]
        for o, me in zip(objects, fresh):
            if me:
                o.modifiers.clear()
                o.data = me
    for o in objects:
        if o.matrix_world != Matrix.Identity(4):
            o.data.transform(o.matrix_world)
            o.matrix_world = Matrix.Identity(4)
    return objects


def mirror_x(ob):
    me = ob.data.copy()
    me.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
    me.flip_normals()
    o = bpy.data.objects.new(ob.name + '_m', me)
    bpy.context.scene.collection.objects.link(o)
    for m in ob.modifiers:
        if m.type in ('BEVEL', 'WEIGHTED_NORMAL'):
            c = o.modifiers.new(m.name, m.type)
            for attr in ('width', 'segments', 'limit_method', 'angle_limit') if m.type == 'BEVEL' else ('weight', 'keep_sharp'):
                setattr(c, attr, getattr(m, attr))
    return o
