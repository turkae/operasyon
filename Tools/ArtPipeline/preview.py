"""Dışa aktarılan .bytes dosyalarını oyundaki kurallarla (CharacterRig) pozlayıp görüntüler."""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, bpy
import blendkit as k, export
OUT = os.environ.get('ART_OUT', '/home/user/operasyon/Assets/_Project/Art')
FLIP = lambda q: np.stack([-q[..., 0], -q[..., 2], q[..., 1]], -1)   # Unity -> Blender


def baked_material(name, base=None, clip=False, tint=None):
    t = base or f'{OUT}/Textures/{name}'
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m = k.material(name, diffuse=t + '_d' + ('.png' if clip else '.jpg'), normal=t + '_n.jpg' if os.path.exists(t + '_n.jpg') else None, rough=.8,
                   alpha=clip, tint=tint)
    if os.path.exists(t + '_m.png'):
        nt = m.node_tree
        b = nt.nodes['Principled BSDF']
        i = nt.nodes.new('ShaderNodeTexImage')
        i.image = k.image(t + '_m.png', True)
        i.image.alpha_mode = 'CHANNEL_PACKED'
        s = nt.nodes.new('ShaderNodeSeparateColor')
        nt.links.new(i.outputs['Color'], s.inputs[0])
        nt.links.new(s.outputs[0], b.inputs['Metallic'])
        inv = nt.nodes.new('ShaderNodeInvert')
        nt.links.new(i.outputs['Alpha'], inv.inputs['Color'])
        nt.links.new(inv.outputs[0], b.inputs['Roughness'])
    return m


def show(name, matrix=np.eye(4), positions=None, normals=None, d=None, mats=None):
    d = d or export.load(f'{OUT}/Meshes/{name}.bytes')
    pos = d['pos'] if positions is None else positions
    pos = pos @ matrix[:3, :3].T + matrix[:3, 3]
    v = FLIP(pos)
    F = np.concatenate(d['subs'])[:, ::-1]
    ob = k.mesh_object(name, v, F, d['uv'][F.ravel()])
    i = 0
    for s, (tri, mn) in enumerate(zip(d['subs'], d['head']['materials'])):
        ob.data.materials.append((mats or {}).get(mn) or baked_material(mn))
        ob.data.polygons.foreach_set('material_index', np.concatenate([np.full(len(q), j) for j, q in enumerate(d['subs'])]).astype(np.int32)) if s == 0 else None
    n = d['nor'] if normals is None else normals
    n = FLIP(n @ np.linalg.inv(matrix[:3, :3]))
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    ob.data.normals_split_custom_set_from_vertices([tuple(map(float, x)) for x in n])
    return ob


def euler(x, y=0, z=0):
    x, y, z = (math.radians(a) for a in (x, y, z))
    X = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
    Y = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    Z = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
    return Y @ X @ Z


class Rig:
    def __init__(self, name):
        self.d = export.load(f'{OUT}/Meshes/{name}.bytes')
        self.b = self.d['head']['bones']
        self.i = {b['name']: n for n, b in enumerate(self.b)}
        self.R = [np.eye(3) for _ in self.b]
        self.L = [np.array(b['local']) for b in self.b]

    def world(self):
        W = []
        for n, b in enumerate(self.b):
            m = np.eye(4)
            m[:3, :3], m[:3, 3] = self.R[n], self.L[n]
            W.append(m if b['parent'] < 0 else W[b['parent']] @ m)
        return W

    def set_world(self, name, rot):
        n = self.i[name]
        self.R[n] = self.world()[self.b[n]['parent']][:3, :3].T @ rot

    def two_bone(self, a, b, c, target, pole, hinge):
        W = self.world()
        pa = W[self.i[a]][:3, 3]
        la, lb = np.linalg.norm(self.L[self.i[b]]), np.linalg.norm(self.L[self.i[c]])
        t = np.asarray(target) - pa
        dist = np.clip(np.linalg.norm(t), abs(la - lb) + .001, la + lb - .001)
        u = t / np.linalg.norm(t)
        bend = pole - u * np.dot(pole, u)
        bend /= np.linalg.norm(bend)
        cs = np.clip((la * la + dist * dist - lb * lb) / (2 * la * dist), -1, 1)
        joint = pa + (u * cs + bend * math.sqrt(1 - cs * cs)) * la
        end = pa + u * dist

        def frame(d):
            d = d / np.linalg.norm(d)
            z = bend * hinge
            z = z - d * np.dot(z, d)
            z /= np.linalg.norm(z)
            y = -d
            return np.stack([np.cross(y, z), y, z], 1)
        self.set_world(a, frame(joint - pa))
        self.set_world(b, frame(end - joint))

    def skin(self):
        W = self.world()
        M = np.stack([w @ np.array(b['bind']).reshape(4, 4) for w, b in zip(W, self.b)])
        B = M[self.d['bi']]
        m = (B * self.d['bw'][..., None, None]).sum(1)
        p = self.d['pos']
        return (m[:, :3, :3] @ p[..., None])[..., 0] + m[:, :3, 3], (m[:, :3, :3] @ self.d['nor'][..., None])[..., 0]


if __name__ == '__main__':
    k.reset()
    names = sys.argv[2:]
    for i, n in enumerate(names):
        for mode in (0, 1):
            r = Rig(n)
            if mode:
                F = np.array([0, 0, 1.])
                r.R[r.i['Spine']] = euler(6)
                r.R[r.i['Chest']] = euler(8)
                ch = r.world()[r.i['Chest']]
                g = (ch @ np.array([.08, .13, .17, 1]))[:3]
                r.two_bone('UpperArm.R', 'Forearm.R', 'Hand.R', g, np.array([1, -.8, -.4]), -1)
                r.two_bone('UpperArm.L', 'Forearm.L', 'Hand.L', g + [-.02, .0, .3], np.array([-1, -1, -.1]), -1)
            pos, nor = r.skin()
            m = np.eye(4)
            m[0, 3] = -((i * 2 + mode) - len(names) + .5) * .95
            m[:3, :3] = euler(0, 0 if mode == 0 else 35)
            show(n, m, pos, nor, r.d)
    k.studio()
    w = len(names) * 2 * .95 + .3
    k.render(sys.argv[1], (0, -8, 1.5), (0, 0, .95), (int(min(2000, w * 420)), 860), 36 * 8 / (w * .5) / 2 if w > 3.4 else 75, 24)
