"""Malzemeleri tek atlasa pişirir: albedo×AO, normal, metalik/pürüzsüzlük."""
import bpy, os
import numpy as np
from PIL import Image


def select(ob):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def join(objects, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    return ob


def smart_uv(ob, angle=1.15, margin=0.002):
    select(ob)
    if not ob.data.uv_layers:
        ob.data.uv_layers.new(name='UVMap')
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=angle, island_margin=margin)
    bpy.ops.object.mode_set(mode='OBJECT')


def atlas(ob, scale_attr=None, margin=0.003, unwrap=False, shape='CONCAVE'):
    """UVMap kaynak doku için kalır, 'Atlas' pişirme hedefi olur."""
    select(ob)
    me = ob.data
    at = me.uv_layers.new(name='Atlas')
    me.uv_layers.active = at
    me.uv_layers['UVMap'].active_render = True
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.select_all(action='SELECT')
    if unwrap:
        bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=margin)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode='OBJECT')
    if scale_attr and scale_attr in me.attributes:
        s = np.empty(len(me.polygons), np.float32)
        me.attributes[scale_attr].data.foreach_get('value', s)
        n = np.empty(len(me.polygons), np.int32)
        me.polygons.foreach_get('loop_total', n)
        buf = np.empty(len(me.loops) * 2, np.float32)
        at = me.uv_layers['Atlas']
        at.data.foreach_get('uv', buf)
        buf = buf.reshape(-1, 2) * np.repeat(np.where(s > 0, s, 1), n)[:, None]
        at.data.foreach_set('uv', buf.ravel())
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, margin=margin, shape_method=shape)
    bpy.ops.object.mode_set(mode='OBJECT')


def _bake(ob, kind, size, samples, noncolor, **kw):
    img = bpy.data.images.new('bake_' + kind, size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color' if noncolor else 'sRGB'
    nodes = []
    for m in ob.data.materials:
        n = m.node_tree.nodes.new('ShaderNodeTexImage')
        n.image = img
        m.node_tree.nodes.active = n
        nodes.append((m, n))
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    select(ob)
    ob.data.uv_layers.active = ob.data.uv_layers['Atlas']
    bpy.ops.object.bake(type=kind, margin=max(4, size // 128), use_clear=True, **kw)
    a = np.empty(size * size * 4, np.float32)
    img.pixels.foreach_get(a)
    for m, n in nodes:
        m.node_tree.nodes.remove(n)
    bpy.data.images.remove(img)
    return a.reshape(size, size, 4)[::-1, :, :3]


def _metal(ob, size):
    swaps = []
    for m in ob.data.materials:
        nt = m.node_tree
        b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        e = nt.nodes.new('ShaderNodeEmission')
        s = b.inputs['Metallic']
        if s.is_linked:
            nt.links.new(s.links[0].from_socket, e.inputs['Color'])
        else:
            e.inputs['Color'].default_value = (s.default_value,) * 3 + (1,)
        nt.links.new(e.outputs[0], out.inputs['Surface'])
        swaps.append((nt, b, out, e))
    a = _bake(ob, 'EMIT', size, 1, True)
    for nt, b, out, e in swaps:
        nt.links.new(b.outputs[0], out.inputs['Surface'])
        nt.nodes.remove(e)
    return a[..., 0]


def _nometal(ob):
    """Diffuse rengi metal yüzeylerde siyah çıkmasın diye metalliği geçici sıfırlar."""
    saved = []
    for m in ob.data.materials:
        nt = m.node_tree
        b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
        s = b.inputs['Metallic']
        src = s.links[0].from_socket if s.is_linked else None
        saved.append((nt, s, src, s.default_value))
        if src:
            nt.links.remove(s.links[0])
        s.default_value = 0
    return saved


def bake(ob, out, size=2048, ao=0.6, ao_samples=24, normal=True, mask=False, ao_distance=0.35, normal_size=None):
    world = bpy.context.scene.world or bpy.data.worlds.new('W')
    bpy.context.scene.world = world
    world.light_settings.distance = ao_distance
    saved = _nometal(ob)
    color = _bake(ob, 'DIFFUSE', size, 1, False, pass_filter={'COLOR'})
    for nt, s, src, value in saved:
        s.default_value = value
        if src:
            nt.links.new(src, s)
    occ = _bake(ob, 'AO', size // 2, ao_samples, True)[..., 0]
    occ = np.asarray(Image.fromarray((occ * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)) / 255.
    color = color * (1 - ao + ao * occ[..., None])
    Image.fromarray((np.clip(color, 0, 1) * 255 + .5).astype(np.uint8)).save(out + '_d.jpg', quality=90, subsampling=0)
    if normal:
        n = _bake(ob, 'NORMAL', normal_size or size, 1, True, normal_space='TANGENT')
        Image.fromarray((np.clip(n, 0, 1) * 255 + .5).astype(np.uint8)).save(out + '_n.jpg', quality=92, subsampling=0)
    if mask:
        half = size // 2
        r = _bake(ob, 'ROUGHNESS', half, 1, True)[..., 0]
        m = _metal(ob, half)
        rgba = np.stack([m, occ[::2, ::2], np.zeros_like(m), 1 - r], -1)
        Image.fromarray((np.clip(rgba, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(out + '_m.png', optimize=True)
    print('pişti', os.path.basename(out))
