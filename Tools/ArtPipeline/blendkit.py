"""Blender yardımcıları: sahne, malzeme, önizleme."""
import bpy, math, os
import numpy as np
from mathutils import Vector, Matrix

SCRATCH = '/tmp/claude-0/s/894759732157/scratchpad'
PACK = SCRATCH + '/npm/aframe-enviropacks/asset'


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def image(path, data=False):
    img = bpy.data.images.load(path, check_existing=True)
    if data:
        img.colorspace_settings.name = 'Non-Color'
    return img


def material(name, color=None, diffuse=None, normal=None, rough=0.6, metal=0.0, alpha=None, tint=None, rough_map=None,
             normal_strength=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes.get('Principled BSDF')
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if color:
        b.inputs['Base Color'].default_value = (*color[:3], 1)
    if diffuse:
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = image(diffuse)
        out = t.outputs['Color']
        if tint:
            mix = nt.nodes.new('ShaderNodeMix')
            mix.data_type = 'RGBA'
            mix.blend_type = 'MULTIPLY'
            mix.inputs['Factor'].default_value = 1
            nt.links.new(out, mix.inputs[6])
            mix.inputs[7].default_value = (*tint, 1)
            out = mix.outputs[2]
        nt.links.new(out, b.inputs['Base Color'])
        if alpha:
            nt.links.new(t.outputs['Alpha'], b.inputs['Alpha'])
    if normal:
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = image(normal, True)
        n = nt.nodes.new('ShaderNodeNormalMap')
        n.inputs['Strength'].default_value = normal_strength
        nt.links.new(t.outputs['Color'], n.inputs['Color'])
        nt.links.new(n.outputs['Normal'], b.inputs['Normal'])
    if rough_map:
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = image(rough_map, True)
        nt.links.new(t.outputs['Color'], b.inputs['Roughness'])
    return m


def mesh_object(name, verts, faces, uvs=None, mat=None, smooth=True):
    """uvs: yüz köşesi sırasıyla düz liste."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, v)) for v in verts], [], [tuple(map(int, f)) for f in faces])
    if uvs is not None:
        layer = me.uv_layers.new(name='UVMap')
        layer.data.foreach_set('uv', np.asarray(uvs, np.float32).ravel())
    if smooth:
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    if mat:
        me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def studio(hdri=PACK + '/hdris/abandoned_tank_farm_02_2k.hdr', strength=0.8, sun=3.0, rotation=0.0, ground=True):
    sc = bpy.context.scene
    w = bpy.data.worlds.new('W')
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    env = nt.nodes.new('ShaderNodeTexEnvironment')
    env.image = image(hdri)
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Rotation'].default_value[2] = rotation
    tc = nt.nodes.new('ShaderNodeTexCoord')
    nt.links.new(tc.outputs['Generated'], mp.inputs['Vector'])
    nt.links.new(mp.outputs['Vector'], env.inputs['Vector'])
    bg = nt.nodes['Background']
    bg.inputs['Strength'].default_value = strength
    nt.links.new(env.outputs['Color'], bg.inputs['Color'])
    l = bpy.data.lights.new('Sun', 'SUN')
    l.energy = sun
    l.angle = 0.02
    l.color = (1, .95, .86)
    o = bpy.data.objects.new('Sun', l)
    o.rotation_euler = (math.radians(48), 0, math.radians(35))
    sc.collection.objects.link(o)
    if ground:
        g = mesh_object('Ground', [(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [(0, 1, 2, 3)],
                        [(0, 0), (20, 0), (20, 20), (0, 20)],
                        material('Ground', diffuse=PACK + '/forrest_ground_03_2k_jpg/forrest_ground_03_diff_2k.jpg', rough=.95))


def render(path, eye, target, size=(1200, 800), lens=50, samples=24):
    sc = bpy.context.scene
    cam = bpy.data.cameras.new('C')
    cam.lens = lens
    cam.clip_end = 5000
    o = bpy.data.objects.new('C', cam)
    sc.collection.objects.link(o)
    o.location = eye
    o.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = o
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 4
    sc.cycles.transparent_max_bounces = 24
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.view_settings.view_transform = 'AgX'
    sc.render.image_settings.file_format = 'JPEG'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
