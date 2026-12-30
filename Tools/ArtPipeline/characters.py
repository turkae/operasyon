"""Karakterler: CC0 MakeHuman gövdesi + özgün üniforma ve teçhizat -> 16 kemikli oyun iskeleti."""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree
import mhdata as mh, blendkit as k, parts as p, baking, export

T = mh.DATA + '/textures/'
OUT = os.environ.get('ART_OUT', '/home/user/operasyon/Assets/_Project/Art')
TMP = k.SCRATCH + '/work'
os.makedirs(TMP, exist_ok=True)
BONES = ['Hips', 'Spine', 'Chest', 'Head', 'UpperArm.L', 'Forearm.L', 'Hand.L', 'UpperArm.R', 'Forearm.R', 'Hand.R',
         'Thigh.L', 'Shin.L', 'Foot.L', 'Thigh.R', 'Shin.R', 'Foot.R']
PARENT = [-1, 0, 1, 2, 2, 4, 5, 2, 7, 8, 0, 10, 11, 0, 13, 14]
BODY = 13380


def merged(name):
    side = '.L' if name.endswith('.L') else '.R' if name.endswith('.R') else ''
    n = name[:-2] if side else name
    if n in ('root', 'pelvis'):
        return {'Hips': 1}
    if n in ('spine05', 'spine04'):
        return {'Spine': 1}
    if n in ('spine03', 'spine02', 'spine01', 'breast', 'clavicle'):
        return {'Chest': 1}
    if n == 'shoulder01':
        return {'Chest': .45, 'UpperArm' + side: .55}
    if n == 'neck01':
        return {'Chest': .6, 'Head': .4}
    if n.startswith('upperarm'):
        return {'UpperArm' + side: 1}
    if n.startswith('lowerarm'):
        return {'Forearm' + side: 1}
    if n.startswith('wrist') or n.startswith('metacarpal') or n.startswith('finger'):
        return {'Hand' + side: 1}
    if n.startswith('upperleg'):
        return {'Thigh' + side: 1}
    if n.startswith('lowerleg'):
        return {'Shin' + side: 1}
    if n.startswith('foot') or n.startswith('toe'):
        return {'Foot' + side: 1}
    return {'Head': 1}


def rodrigues(axis, angle):
    return np.array(Matrix.Rotation(angle, 3, Vector(axis)))


class Human:
    def __init__(self, shape, height=1.82, curl_r=(58, 72, 45), curl_l=(42, 58, 35), trigger=True):
        meta, b = mh.read('base.pack')
        self.meta, self.base = meta, b
        v = b['positions'].reshape(-1, 3).copy()
        for name, w in shape.items():
            mh.apply_target(v, name, w)
        names = [x['name'] for x in meta['bones']]
        full = np.zeros((len(v), len(names)), np.float32)
        off = b['wOff']
        rows = np.repeat(np.arange(len(v)), np.diff(off))
        full[rows, b['wBone']] = b['wVal']
        lo, hi = v[:BODY, 1].min(), v[:BODY, 1].max()
        s = height / (hi - lo)
        v = (v - [0, lo, 0]) * s
        self.scale = s
        self.v = v
        self.names, self.full = names, full
        # ağırlığı olmayan yardımcı köşeler en yakın gövde köşesinden alır
        for i, side in enumerate('LR'):
            self.curl(side, curl_l if side == 'L' else curl_r, trigger and side == 'R')
        self.w = np.zeros((len(v), 16), np.float32)
        for i, n in enumerate(names):
            for g, share in merged(n).items():
                self.w[:, BONES.index(g)] += full[:, i] * share
        total = self.w.sum(1)
        bad = np.where(total < .01)[0]
        if len(bad):
            tree = KDTree(BODY)
            for i in range(BODY):
                if total[i] >= .01:
                    tree.insert(v[i], i)
            tree.balance()
            for i in bad:
                self.w[i] = self.w[tree.find(v[i])[1]]
        self.w /= self.w.sum(1, keepdims=True)
        self.rig()

    def joint(self, n, end='head'):
        return self.v[self.meta['joints'][n + '____' + end]].mean(0)

    def curl(self, side, angles, trigger):
        parent = {x['name']: x['parent'] for x in self.meta['bones']}
        kids = {}
        for a, b in parent.items():
            kids.setdefault(b, []).append(a)

        def below(n):
            out = [n]
            for c in kids.get(n, []):
                out += below(c)
            return out
        wrist = self.joint('wrist.' + side)
        across = self.joint('finger5-1.' + side) - self.joint('finger2-1.' + side)
        forward = self.joint('finger3-1.' + side) - wrist
        palm = np.cross(forward, across)
        palm /= np.linalg.norm(palm)
        thumb = self.joint('finger1-3.' + side, 'tail') - self.joint('finger2-1.' + side)
        natural = (self.joint('finger3-3.' + side, 'tail') - self.joint('finger3-2.' + side)) / 1
        first = self.joint('finger3-2.' + side) - self.joint('finger3-1.' + side)
        if np.dot(natural / np.linalg.norm(natural) - first / np.linalg.norm(first), palm) < 0:
            palm = -palm
        for f in range(1, 6):
            for seg in range(1, 4):
                n = f'finger{f}-{seg}.{side}'
                d = self.joint(n, 'tail') - self.joint(n)
                d /= np.linalg.norm(d)
                axis = np.cross(d, palm)
                axis /= np.linalg.norm(axis)
                a = angles[seg - 1]
                if f == 1:
                    a = (12, 18, 22)[seg - 1]
                    toward = across / np.linalg.norm(across) * .55 + palm * .8
                    axis = np.cross(d, toward)
                    axis /= np.linalg.norm(axis)
                elif f == 2 and trigger:
                    a = (18, 34, 20)[seg - 1]
                R = rodrigues(axis, math.radians(a))
                c = self.joint(n)
                idx = [self.names.index(x) for x in below(n)]
                w = self.full[:, idx].sum(1, keepdims=True)
                rest = [i for key in below(n) for e in ('head', 'tail') for i in self.meta['joints'][f'{key}____{e}']
                        if not (key == n and e == 'head')]
                w = w.copy()
                w[np.unique(rest)] = 1
                w[self.meta['joints'][n + '____head']] = 0
                self.v = self.v * (1 - w) + ((self.v - c) @ R.T + c) * w

    def rig(self):
        """Oyun kemikleri: dünya konumu ve eksenleri (sütunlar X,Y,Z; uzuv -Y boyunca), MH uzayında."""
        J = self.joint
        mid = lambda a, b: (a + b) / 2
        pos = {}
        hip = mid(J('upperleg01.L'), J('upperleg01.R'))
        pos['Hips'] = hip + [0, .02, 0]
        ankle = J('foot.L')
        sh = J('upperarm01.L')
        pos['Spine'] = np.array([0, hip[1] + .15, hip[2]])
        pos['Chest'] = np.array([0, sh[1] - .19, hip[2] - .005])
        pos['Head'] = J('neck02')
        for s in 'LR':
            pos['UpperArm.' + s] = J('upperarm01.' + s)
            pos['Forearm.' + s] = J('lowerarm01.' + s)
            pos['Hand.' + s] = J('wrist.' + s)
            pos['Thigh.' + s] = J('upperleg01.' + s)
            pos['Shin.' + s] = J('lowerleg01.' + s)
            pos['Foot.' + s] = J('foot.' + s)
        frames = {}
        unit = lambda a: a / np.linalg.norm(a)

        def frame(down, front):
            y = -unit(down)
            z = unit(front - y * np.dot(front, y))
            return np.stack([np.cross(y, z), y, z], 1)
        for n in ('Hips', 'Spine', 'Chest', 'Head'):
            frames[n] = np.eye(3)
        F = np.array([0, 0, 1.])
        for s in 'LR':
            up, el, wr = pos['UpperArm.' + s], pos['Forearm.' + s], pos['Hand.' + s]
            front = unit(wr - el) - unit(el - up) * np.dot(unit(wr - el), unit(el - up))
            front = unit(front) if np.linalg.norm(front) > .08 else F
            frames['UpperArm.' + s] = frame(el - up, front)
            frames['Forearm.' + s] = frame(wr - el, front)
            index, little = J('finger2-1.' + s), J('finger5-1.' + s)
            frames['Hand.' + s] = frame(mid(J('finger3-1.' + s), J('finger4-1.' + s)) - wr, index - little)
            hp, kn, an = pos['Thigh.' + s], pos['Shin.' + s], pos['Foot.' + s]
            frames['Thigh.' + s] = frame(kn - hp, F)
            frames['Shin.' + s] = frame(an - kn, F)
            toe = J('toe2-1.' + s) - an
            toe[1] = 0
            frames['Foot.' + s] = np.stack([np.cross([0, 1, 0], unit(toe)), [0, 1, 0], unit(toe)], 1)
        self.pos, self.frames = pos, frames

    def bone_meta(self):
        """Unity uzayı (x aynalanır). Dinlenme yerel konumları, kimlik dönüşlü iskelete göre."""
        M = np.diag([-1., 1, 1])
        P = {n: M @ self.pos[n] for n in BONES}
        R = {n: M @ self.frames[n] @ M for n in BONES}
        bones = []
        for i, n in enumerate(BONES):
            if PARENT[i] < 0:
                local = P[n]
            else:
                q = BONES[PARENT[i]]
                local = R[q].T @ (P[n] - P[q])
                if n.startswith(('Forearm', 'Hand', 'Shin', 'Foot')):
                    local = np.array([0, -np.linalg.norm(local), 0])
            # Dinlenmede gövde dikey: x simetrik kalsın
            bind = np.eye(4)
            bind[:3, :3] = R[n].T
            bind[:3, 3] = -R[n].T @ P[n]
            bones.append(dict(name=n, parent=PARENT[i], local=[round(float(x), 5) for x in local],
                              bind=[round(float(x), 6) for x in bind.ravel()]))
        return bones


def to_blender(a):
    a = np.asarray(a)
    return np.stack([a[..., 0], -a[..., 2], a[..., 1]], -1)


def weigh(ob, weights):
    for i, n in enumerate(BONES):
        g = ob.vertex_groups.new(name=n)
        for vi in np.where(weights[:, i] > .004)[0]:
            g.add([int(vi)], float(weights[vi, i]), 'REPLACE')


def rigid(ob, bone):
    ob = p.apply_all(ob) if ob.modifiers else ob
    g = ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)
    g.add(list(range(len(ob.data.vertices))), 1.0, 'REPLACE')
    if not ob.data.uv_layers:
        ob.data.uv_layers.new(name='UVMap')
    return ob


def body_object(h, name, arrays, verts, weights, mat, keep):
    sizes, fv, ft = mh.faces(arrays)
    uv = arrays['uvs'].reshape(-1, 2)
    F, U = [], []
    for n, f, t in zip(sizes, fv, ft):
        n = int(n)
        if n == 4 and f[3] == f[2]:
            n = 3
        if keep(f[:n], uv[t[:n]]):
            F.append(f[:n])
            U += list(uv[t[:n]])
    used = np.unique(np.concatenate(F))
    remap = np.zeros(len(verts), int)
    remap[used] = np.arange(len(used))
    ob = k.mesh_object(name, to_blender(verts[used]), [remap[f] for f in F], U, mat)
    weigh(ob, weights[used])
    return ob


def proxy(h, pack, mat, keep=lambda f, u: True):
    meta, a = mh.read('proxies/' + pack + '.pack')
    s = h.v
    pv = mh.proxy_vertices(meta, a, s)
    r, w = a['refs'].reshape(-1, 3), a['weights'].reshape(-1, 3)
    pw = np.clip((h.w[r] * w[..., None]).sum(1), 0, None)
    pw /= pw.sum(1, keepdims=True)
    return body_object(h, pack, a, pv, pw, mat, keep), a['deleteVerts'], pv


def shell(source, name, mat, test, offset, thickness, smooth=6, weights_from=None, cuts=1):
    """Kıyafet yüzeyinin bir bölgesinden bedene oturan kalın parça (yelek, maske) üretir."""
    ob = source.copy()
    ob.data = source.data.copy()
    ob.name = name
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not test(f.calc_center_median())], context='FACES')
    # en büyük parçayı tut
    seen, best = set(), []
    for f in bm.faces:
        if f in seen:
            continue
        stack, part = [f], []
        seen.add(f)
        while stack:
            q = stack.pop()
            part.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g not in seen:
                        seen.add(g)
                        stack.append(g)
        if len(part) > len(best):
            best = part
    best = set(best)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in best], context='FACES')
    for _ in range(smooth):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    peak = max(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co += v.normal * offset * (1 + 1.2 * max(0, 1 - (peak - v.co.z) / .06))
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.polygons.foreach_set('material_index', [0] * len(ob.data.polygons))
    if thickness:
        m = ob.modifiers.new('s', 'SOLIDIFY')
        m.thickness = thickness
        m.offset = 1
        b = ob.modifiers.new('b', 'BEVEL')
        b.width = min(.004, thickness * .3)
        b.segments = 1
        b.angle_limit = math.radians(50)
    return p.apply_all(ob)


# ---------------------------------------------------------------- teçhizat

def cordura(name, color, **kw):
    a = dict(rough=.86, noise=.14, scale=30, bump=.5, bump_scale=900, wear=.35, edge=.0025,
             wear_color=tuple(min(1, c * 2.2 + .03) for c in color), dirt=.06)
    a.update(kw)
    return p.surf(name, color, **a)


def pouch(size, at, rot, mat, flap=True, strap=None):
    """Kapaklı şarjör cebi: arkası (yerel +Y) gövdeye dayanır, -Y dışa bakar."""
    out = [p.box(size, (0, 0, 0), mat=mat, bevel=.007, segments=2, taper=(.94, .86))]
    w, d, hgt = size
    if flap:
        out.append(p.box((w * 1.04, d * 1.02, hgt * .3), (0, -.0025, hgt * .39), mat=mat, bevel=.005))
        out.append(p.box((w * .34, .004, hgt * .46), (0, -d / 2 - .001, hgt * .2), mat=strap or mat, bevel=.001, segments=1))
    M = Matrix.Translation(at) @ Matrix.Rotation(math.radians(rot), 4, 'Z')
    for o in out:
        o.data.transform(M)
    return out


def webbing(rows, width, x, y, z, rot, mat, step=.026, height=.019):
    out = []
    for i in range(rows):
        n = max(2, int(width / .038))
        for j in range(n):
            w = width / n
            o = p.box((w * .9, .0045, height), ((j + .5) * w - width / 2, 0, -i * step), mat=mat, bevel=.0015, segments=1)
            o.data.transform(Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rot), 4, 'Z'))
            out.append(o)
    return out


def helmet(h, center, mat, dark, cover_strap):
    """FAST tarzı yüksek kesim kask."""
    cx, cy, cz = center
    a, b, c = .112, .136, .118
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=40, v_segments=24, radius=1)

    def rim(ang):
        # ang: 0 = ön; kulak hizasında kesik yükselir
        side = abs(math.sin(ang))
        front = math.cos(ang)
        return -.12 + .26 * max(0, 1 - abs(front + .05) * 1.9) - (.36 if front < -.55 else .0) * min(1, (-front - .55) * 3)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < -.62], context='FACES')
    for v in bm.verts:
        ang = math.atan2(v.co.x, -v.co.y)
        lim = rim(ang)
        if v.co.z < lim:
            r = math.hypot(v.co.x, v.co.y)
            t = max(.0, 1 - lim * lim) ** .5
            v.co.x, v.co.y, v.co.z = v.co.x / r * t, v.co.y / r * t, lim
        n = 2.25
        q = (abs(v.co.x) ** n + abs(v.co.y) ** n + abs(v.co.z) ** n) ** (1 / n)
        v.co /= max(q, 1e-6) ** .75
        v.co = Vector((v.co.x * a + cx, v.co.y * b + cy, v.co.z * c + cz))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0012)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=.0005)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = p._finish(bm, 'helmet', mat, 0, 1, True, False)
    m = ob.modifiers.new('s', 'SOLIDIFY')
    m.thickness = .011
    m.offset = 1
    m = ob.modifiers.new('b', 'BEVEL')
    m.width, m.segments, m.angle_limit = .003, 2, math.radians(40)
    out = [ob]
    # gece görüş yuvası, yan raylar, cırt yamalar
    out.append(p.box((.044, .012, .046), (cx, cy - b - .009, cz + .042), (-12, 0, 0), dark, .003))
    out.append(p.box((.026, .014, .022), (cx, cy - b - .016, cz + .04), (-12, 0, 0), dark, .002))
    for s in (-1, 1):
        rail = p.tube([(cx + s * (a + .004), cy - .085, cz - .01), (cx + s * (a + .013), cy - .03, cz + .012),
                       (cx + s * (a + .013), cy + .03, cz + .012), (cx + s * (a + .004), cy + .085, cz - .012)],
                      .009, dark, 8)
        out.append(rail)
        out.append(p.box((.012, .05, .018), (cx + s * (a + .016), cy, cz + .012), mat=dark, bevel=.002))
        out.append(p.box((.012, .07, .04), (cx + s * (a - .012), cy + .01, cz + .066), (0, s * 42, 0), cover_strap, .002))
    out.append(p.box((.09, .06, .01), (cx, cy - .01, cz + c + .008), mat=cover_strap, bevel=.003))
    out.append(p.box((.05, .05, .035), (cx, cy + b + .008, cz + .02), (14, 0, 0), dark, .005))
    return [rigid(o, 'Head') for o in out]


def headset(center, dark, foam):
    cx, cy, cz = center
    out = []
    for s in (-1, 1):
        out.append(p.box((.034, .062, .082), (cx + s * .099, cy + .012, cz - .062), (0, s * 5, 0), dark, .014, 3))
        out.append(p.box((.02, .07, .09), (cx + s * .083, cy + .012, cz - .062), (0, s * 5, 0), foam, .009, 2))
    out.append(p.tube([(cx + .105, cy - .01, cz - .09), (cx + .1, cy - .06, cz - .115), (cx + .07, cy - .1, cz - .125),
                       (cx + .035, cy - .115, cz - .125)], .0035, dark, 6))
    out.append(p.box((.026, .014, .014), (cx + .028, cy - .117, cz - .125), mat=foam, bevel=.005))
    return [rigid(o, 'Head') for o in out]


def goggles(center, dark, lens):
    cx, cy, cz = center
    g = [p.box((.16, .05, .062), (cx, cy - .128, cz + .055), (-24, 0, 0), dark, .016, 3),
         p.box((.142, .03, .045), (cx, cy - .142, cz + .058), (-24, 0, 0), lens, .012, 3)]
    return [rigid(o, 'Head') for o in g]


def knee_pads(h, mat, strap):
    out = []
    for s, side in ((1, 'L'), (-1, 'R')):
        kn = to_blender(h.pos['Shin.' + side])
        o = p.box((.112, .04, .15), (kn[0], kn[1] - .072, kn[2] + .005), (0, 0, 0), mat, .018, 3, taper=(.9, .9))
        out.append(rigid(o, 'Shin.' + side))
        for dz in (.045, -.05):
            ring = [(kn[0] + .069 * math.cos(t), kn[1] + .004 + .073 * math.sin(t), kn[2] + dz)
                    for t in np.linspace(0, math.tau, 17)[:-1]]
            inner = [[(x, y, z - .009) for x, y, z in ring], [(x, y, z + .009) for x, y, z in ring]]
            out.append(rigid(p.loft(inner, strap, caps=False), 'Shin.' + side))
    return out


def scarf(neck, mat, seed=0, drape=True):
    """Boyuna dolanmış kumaş: kıvrımlı halkalar."""
    rng = np.random.default_rng(seed)
    out = []
    nx, ny, nz = neck
    for ring in range(3):
        secs = []
        for i in range(40):
            t = i / 40 * math.tau
            rad = .078 + .012 * ring + .006 * math.sin(3 * t + ring * 2)
            c = Vector((nx + rad * math.sin(t), ny + rad * 1.05 * -math.cos(t), nz + .034 - .03 * ring + .012 * math.sin(2 * t + ring)
                        - .018 * max(0, math.cos(t))))
            u = Vector((math.sin(t), -math.cos(t), 0))
            sec = []
            for j in range(10):
                a = j / 10 * math.tau
                r = .024 * (1 + .22 * math.sin(5 * a + 7 * t + ring) + .12 * math.sin(11 * t + a))
                sec.append(c + u * math.cos(a) * r + Vector((0, 0, 1)) * math.sin(a) * r * 1.05)
            secs.append(sec)
        secs.append(secs[0])
        o = p.loft(secs, mat, caps=False)
        out.append(rigid(o, 'Chest'))
    return out


def neck_blend(objs, h):
    """Boyun parçaları: yukarısı başla, aşağısı gövdeyle hareket eder."""
    z0 = to_blender(h.pos['Head'])[2] - .05
    for o in objs:
        gh = o.vertex_groups.get('Head') or o.vertex_groups.new(name='Head')
        gc = o.vertex_groups.get('Chest') or o.vertex_groups.new(name='Chest')
        for v in o.data.vertices:
            t = min(1, max(0, (v.co.z - z0) / .12))
            gh.add([v.index], t, 'REPLACE')
            gc.add([v.index], 1 - t, 'REPLACE')
    return objs


def densify(ob, value):
    at = ob.data.attributes.new('uvscale', 'FLOAT', 'FACE')
    at.data.foreach_set('value', [value] * len(ob.data.polygons))
    return ob


def cap(center, mat, badge):
    cx, cy, cz = center
    prof = []
    secs = []
    for zz, s in ((-.012, 1.0), (.012, 1.01), (.032, 1.0), (.05, .95), (.064, .82), (.072, .55), (.074, .05)):
        secs.append([(cx + .099 * s * math.sin(t), cy + .003 - .119 * s * math.cos(t), cz + zz + (.006 * math.cos(t) if zz > .04 else 0))
                     for t in np.linspace(0, math.tau, 33)[:-1]])
    o = p.loft(secs, mat, caps=False)
    m = o.modifiers.new('s', 'SOLIDIFY')
    m.thickness = .003
    brim = []
    for r in (0, .5, 1):
        brim.append([(cx + (.092 + .004 * r) * math.sin(t), cy - .117 * math.cos(t) * (1 + .62 * r * max(0, math.cos(t)) ** .6) - .0,
                      cz + .0 - .02 * r + .012 * math.sin(t) ** 2 * -1) for t in np.linspace(-1.15, 1.15, 17)])
    b = p.loft(brim, mat, caps=False, closed=False)
    m = b.modifiers.new('s', 'SOLIDIFY')
    m.thickness = .004
    q = p.quad((.042, .034), (cx, cy - .1225, cz + .026), (-8, 0, 0), badge)
    return [rigid(x, 'Head') for x in (o, b, q)]


def slot_by_uv(ob, test, mat):
    """UV bölgesine göre ikinci malzeme."""
    ob.data.materials.append(mat)
    i = len(ob.data.materials) - 1
    uv = ob.data.uv_layers['UVMap'].data
    for poly in ob.data.polygons:
        c = np.mean([uv[l].uv for l in poly.loop_indices], 0)
        if test(c[0], c[1]):
            poly.material_index = i


def patch_on(panel, y, a, zz, w, hh, mat, off=.0015, n=11):
    """Yazılı yamayı yelek panelinin dış yüzüne oturtur."""
    from mathutils.bvhtree import BVHTree
    me = panel.data
    tree = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(q.vertices) for q in me.polygons])
    front = -1 if abs(a) < 1 else 1
    V, F, U = [], [], []
    for j in range(n):
        x = (j / (n - 1) - .5) * w * -front
        for q in (0, .5, 1):
            z = zz + (q - .5) * hh
            hit = tree.ray_cast(Vector((x, y + front * .5, z)), Vector((0, -front, 0)), .5)
            V.append((hit[0] if hit[0] else Vector((x, y + front * .15, z))) + Vector((0, front * off, 0)))
    for j in range(n - 1):
        for q in (0, 1):
            F.append((j * 3 + q, j * 3 + 3 + q, j * 3 + 4 + q, j * 3 + 1 + q))
            U += [(j / (n - 1), q / 2), ((j + 1) / (n - 1), q / 2), ((j + 1) / (n - 1), (q + 1) / 2), (j / (n - 1), (q + 1) / 2)]
    return densify(rigid(k.mesh_object('patch', V, F, U, mat), 'Chest'), 1.7)


class Torso:
    """Kıyafet yüzeyini ışınla örnekler; yelek panelleri bedene tam oturur."""

    def __init__(self, cloth, h):
        from mathutils.bvhtree import BVHTree
        me = cloth.data
        self.tree = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(q.vertices) for q in me.polygons])
        self.y = float(to_blender(h.pos['Chest'])[1])
        self.h = h

    def radial(self, ang, z):
        """ang 0 = ön (-Y), + = sol (+X)."""
        d = Vector((math.sin(ang), -math.cos(ang), 0))
        c = Vector((0, self.y, z))
        r = .13
        hit = self.tree.ray_cast(c + d * .30, -d, .30)
        if hit[0] is not None:
            r = (hit[0] - c).dot(d)
        return c, d, min(r, .2)

    def panel(self, name, mat, a0, a1, z0, z1, off, thick, nx=14, nz=14, cut=0.0, smooth=3, bevel=.004, narrow=0.0):
        A = np.linspace(a0, a1, nx)
        Z = np.linspace(z0, z1, nz)
        mid = (a0 + a1) / 2
        turn = lambda a, z: mid + (a - mid) * (1 - narrow * (z - z0) / (z1 - z0))
        R = np.array([[self.radial(turn(a, z), z)[2] for a in A] for z in Z])
        for _ in range(smooth):
            q = np.pad(R, 1, mode='edge')
            R = np.maximum(R * .6 + (q[:-2, 1:-1] + q[2:, 1:-1] + q[1:-1, :-2] + q[1:-1, 2:]) * .1, R * .985)
        V, F, U = [], [], []
        for i, z in enumerate(Z):
            for j, a in enumerate(A):
                aa = turn(a, z)
                c, d, _ = self.radial(aa, z)
                V.append(c + d * (R[i, j] + off))
        for i in range(nz - 1):
            for j in range(nx - 1):
                u, v = (j + .5) / (nx - 1), (i + .5) / (nz - 1)
                e = min(u, 1 - u) * abs(a1 - a0) * .17 + (1 - v) * (z1 - z0)
                if cut and e < cut:
                    continue
                F.append((i * nx + j, i * nx + j + 1, (i + 1) * nx + j + 1, (i + 1) * nx + j))
                U += [(j / (nx - 1), i / (nz - 1)), ((j + 1) / (nx - 1), i / (nz - 1)),
                      ((j + 1) / (nx - 1), (i + 1) / (nz - 1)), (j / (nx - 1), (i + 1) / (nz - 1))]
        ob = k.mesh_object(name, V, F, U, mat)
        m = ob.modifiers.new('s', 'SOLIDIFY')
        m.thickness, m.offset = thick, 1
        if bevel:
            m = ob.modifiers.new('b', 'BEVEL')
            m.width, m.segments, m.angle_limit = bevel, 2, math.radians(50)
        return self.torso_weights(p.apply_all(ob))

    def torso_weights(self, ob):
        ch = float(to_blender(self.h.pos['Chest'])[2])
        gc = ob.vertex_groups.new(name='Chest')
        gs = ob.vertex_groups.new(name='Spine')
        for v in ob.data.vertices:
            t = min(1, max(0, (v.co.z - ch + .12) / .12))
            gc.add([v.index], t, 'REPLACE')
            gs.add([v.index], 1 - t, 'REPLACE')
        if not ob.data.uv_layers:
            ob.data.uv_layers.new(name='UVMap')
        return ob

    def on(self, ang, z, off):
        c, d, r = self.radial(ang, z)
        return c + d * (r + off), math.degrees(ang)

    def strap(self, x, mat, width=.055, thick=.012, y0=-.13, y1=.12, off=.006):
        secs = []
        pts = []
        for y in np.linspace(y0, y1, 15):
            hit = self.tree.ray_cast(Vector((x, self.y + y, 1.75)), Vector((0, 0, -1)), .6)
            if hit[0] is None or hit[0].z < 1.2:
                continue
            pts.append(hit[0] + Vector((0, 0, off)))
        for i, q in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            s = Vector((1, 0, -.25 * np.sign(x))).normalized()
            n = s.cross(d).normalized()
            if n.z < 0:
                n = -n
            secs.append([q - s * width / 2, q + s * width / 2, q + s * width / 2 + n * thick, q - s * width / 2 + n * thick])
        return rigid(p.loft(secs, mat, bevel=.003), 'Chest')

    def belt(self, mat, z, height, off, thick, bone='Hips'):
        secs = []
        for s in (0, 1):
            for lev in ((0, 1) if s == 0 else (1, 0)):
                ring = []
                for a in np.linspace(0, math.tau, 41)[:-1]:
                    c, d, _ = self.radial(a, z)
                    r = max(self.radial(a, z + dz)[2] for dz in (-.02, 0, .02))
                    ring.append(c + d * (r + off + s * thick) + Vector((0, 0, height * (lev - .5))))
                secs.append(ring)
        secs.append(secs[0])
        return rigid(p.loft(secs, mat, caps=False, bevel=.002, segments=1), bone)


FACES = {
    'commander': {'macrodetails/caucasian-male-young': .7, 'macrodetails/caucasian-male-old': .3,
                  'macrodetails/universal-male-young-maxmuscle-averageweight': .55,
                  'macrodetails/universal-male-old-averagemuscle-averageweight': .3,
                  'macrodetails/height/male-young-maxmuscle-averageweight-maxheight': .35,
                  'head/head-square': .35, 'chin/chin-width-incr': .4, 'chin/chin-prominent-incr': .3,
                  'nose/nose-hump-incr': .4, 'eyebrows/eyebrows-trans-down': .5, 'neck/neck-scale-horiz-incr': .4,
                  'torso/torso-vshape-incr': .5, 'torso/torso-scale-horiz-incr': .3},
    'soldier': {'macrodetails/caucasian-male-young': .85, 'macrodetails/caucasian-male-old': .15,
                'macrodetails/universal-male-young-maxmuscle-averageweight': .55,
                'macrodetails/universal-male-young-averagemuscle-averageweight': .45,
                'macrodetails/height/male-young-averagemuscle-averageweight-maxheight': .3,
                'head/head-rectangular': .3, 'chin/chin-width-incr': .3, 'nose/nose-volume-incr': .2, 'torso/torso-vshape-incr': .4, 'torso/torso-scale-horiz-incr': .25},
    'hostile': {'macrodetails/caucasian-male-young': .55, 'macrodetails/caucasian-male-old': .45,
                'macrodetails/universal-male-young-averagemuscle-averageweight': .5,
                'macrodetails/universal-male-old-averagemuscle-averageweight': .45,
                'macrodetails/height/male-young-averagemuscle-averageweight-maxheight': .25,
                'head/head-oval': .3, 'nose/nose-hump-incr': .6, 'cheek/l-cheek-volume-decr': .5,
                'cheek/r-cheek-volume-decr': .5, 'eyebrows/eyebrows-trans-down': .4, 'torso/torso-scale-horiz-incr': .2},
}

BLACK = [(0, (.030, .032, .036)), (.44, (.046, .049, .054)), (.53, (.022, .023, .026)), (.62, (.062, .064, .068))]
NAVY = [(0, (.030, .042, .078)), (.45, (.040, .055, .098)), (.6, (.024, .033, .062))]


def character(name, face, outfit, shirt, trousers, shoes, extras, skin='skin_middleage_caucasian_male', hair=None,
              gloves=None, mask=None, brows='001', size=2048, tris=(15000, 4200)):
    k.reset()
    p.forget()
    h = Human(FACES[face])
    tex = T + 'outfit_' + outfit
    shirt_m = p.surf('shirt', (1, 1, 1), diffuse=tex + '_solid.jpg', normal=tex + '_normal.jpg', gain=1.25, **shirt)
    trouser_m = p.surf('trousers', (1, 1, 1), diffuse=tex + '_solid.jpg', normal=tex + '_normal.jpg', gain=1.25, **trousers)
    dead = np.zeros(len(h.v), bool)
    objs = []
    cloth, dv, _ = proxy(h, 'outfit_' + outfit, shirt_m)
    dead[dv] = True
    is_trouser = {'male_casualsuit01': lambda u, v: .34 < u < .72,
                  'male_casualsuit05': lambda u, v: v < .445 and u < .6,
                  'male_casualsuit03': lambda u, v: v < .58 and u < .78}[outfit]
    slot_by_uv(cloth, is_trouser, trouser_m)
    torso = Torso(cloth, h)
    shoe_m = p.surf('shoes', shoes[1], rough=.62, noise=.2, diffuse=T + f'outfit_{shoes[0]}.jpg', gain=shoes[2], dirt=.35 if shoes[0] == 'shoes02' else .12, wear=.0)
    # çorap bölgesi paça altından taşmasın
    boot, dv, _ = proxy(h, 'shoes_' + shoes[0], shoe_m, lambda f, u: not (u[:, 0].min() > .82 and u[:, 1].min() > .72))
    dead[dv] = True
    objs += [cloth, boot]
    head_z = h.pos['Head'][1]
    skin_m = p.surf('skin', (.93, .80, .72), rough=.52, noise=.05, diffuse=T + skin + '.jpg', rough_noise=.08)
    eye_m = p.surf('eyes', (.85, .85, .85), rough=.12, noise=0, diffuse=T + 'eyes_brown.png', rough_noise=0)
    region_hand = h.w[:, 6] + h.w[:, 9]
    arrays = h.base
    if gloves:
        glove_m = cordura('glove', gloves, scale=60, dirt=.25)
        hands = body_object(h, 'hands', arrays, h.v, h.w, glove_m,
                            lambda f, u: f.max() < BODY and not dead[f].all() and region_hand[f].mean() > .5)
        hands.data.vertices.foreach_get
        m = hands.modifiers.new('d', 'DISPLACE')
        m.strength, m.mid_level = .0022, 0
        objs.append(p.apply_all(hands))
    head = body_object(h, 'skin', arrays, h.v, h.w, skin_m,
                       lambda f, u: f.max() < BODY and not dead[f].all() and (not gloves or region_hand[f].mean() <= .5))
    face_at = head.data.attributes.new('uvscale', 'FLOAT', 'FACE')
    face_at.data.foreach_set('value', [1.9 if q.center.z > head_z + .02 and abs(q.center.x) < .13 else 1.0
                                       for q in head.data.polygons])
    objs.append(head)
    eyes, _, ev = proxy(h, 'eyes_low-poly', eye_m)
    objs.append(eyes)
    b, _, _ = proxy(h, 'eyebrows_eyebrow' + brows, None)
    bpy.data.objects.remove(b)
    eye = to_blender(ev.mean(0))
    # göz merkezinden kafa ölçüsü
    top = to_blender(h.v[:BODY][np.argmax(h.v[:BODY, 1])])
    back = to_blender(h.v[:BODY])
    hb = back[(back[:, 2] > eye[2] - .02)]
    center = np.array([0, (hb[:, 1].min() + hb[:, 1].max()) / 2, eye[2] + .045])
    ctx = dict(h=h, torso=torso, cloth=cloth, head=head, center=center, eye=eye, top=top, mask=mask)
    if hair:
        hm = p.surf('hair', hair[1], rough=.6, noise=.1, diffuse=T + f'hair_{hair[0]}_dye.png')
        ho, _, _ = proxy(h, 'hair_' + hair[0], hm)
        objs.append(ho)
    gear = []
    for fn in extras:
        for o in fn(ctx):
            image = any(n.type == 'TEX_IMAGE' for m in o.data.materials for n in m.node_tree.nodes)
            (objs if image else gear).append(o)
    if gear:
        for o in gear:
            for u in list(o.data.uv_layers)[1:]:
                o.data.uv_layers.remove(u)
            o.data.uv_layers[0].name = 'UVMap'
        gear = baking.join(gear, 'gear')
        baking.smart_uv(gear)
        objs.append(gear)
    for o in objs:
        for u in list(o.data.uv_layers)[1:]:
            o.data.uv_layers.remove(u)
        o.data.uv_layers[0].name = 'UVMap'
        for a in [a.name for a in o.data.color_attributes]:
            o.data.color_attributes.remove(o.data.color_attributes[a])
    ob = baking.join(objs, name)
    baking.select(ob)
    print(name, 'yüz', len(ob.data.polygons))
    baking.atlas(ob, 'uvscale')
    os.makedirs(OUT + '/Textures', exist_ok=True)
    os.makedirs(OUT + '/Meshes', exist_ok=True)
    baking.bake(ob, f'{OUT}/Textures/{name}', size, ao=.65, ao_samples=20, normal_size=size // 2)
    count = sum(len(q.vertices) - 2 for q in ob.data.polygons)
    meta = dict(bones=h.bone_meta(), neck=round(float(eye[2]), 4))
    for level, target in enumerate(tris):
        o = ob.copy()
        o.data = ob.data.copy()
        bpy.context.scene.collection.objects.link(o)
        if count > target:
            m = o.modifiers.new('d', 'DECIMATE')
            m.ratio = target / count
            o = p.apply_all(o)
        export.write(f'{OUT}/Meshes/{name}{"_lod" + str(level) if level else ""}.bytes', o, 'Atlas', BONES,
                     meta=meta, materials=[name])
        bpy.data.objects.remove(o)
    return ob


# ---- teçhizat takımları

def carrier(color, plate_text=None, pouch_color=None, side=True, text_fg=(250, 205, 40), radio=True, name='carrier'):
    def make(c):
        t, h = c['torso'], c['h']
        m = cordura(name, color)
        pm = cordura(name + '_pouch', pouch_color or tuple(min(1, x * 1.35) for x in color))
        dark = p.surf('gear_dark', (.025, .026, .028), rough=.5, noise=.1, bump=.2, wear=.5, edge=.002)
        cz = float(to_blender(h.pos['Chest'])[2])
        o = [t.panel('front', m, -.86, .86, cz - .15, cz + .17, .012, .03, cut=.075, narrow=.22),
             t.panel('back', m, math.pi - .9, math.pi + .9, cz - .15, cz + .20, .012, .03, cut=.075, narrow=.18)]
        if side:
            for s in (-1, 1):
                o.append(t.panel('cummerbund', m, s * .75, s * 2.4, cz - .125, cz + .02, .008, .014, nx=10, nz=6, bevel=.003))
        for s in (-1, 1):
            o.append(t.strap(s * .1, m))
        put = []
        for i, a in enumerate((-.47, 0, .47)):
            at, rot = t.on(a, cz - .075, .062)
            put += pouch((.078, .038, .135), at, rot, pm, strap=dark)
        for a, size in ((1.35, (.09, .05, .12)), (-1.35, (.09, .05, .12))):
            at, rot = t.on(a, cz - .07, .046)
            put += pouch(size, at, rot, pm, strap=dark)
        at, rot = t.on(math.pi - .33, cz - .06, .066)
        put += pouch((.1, .06, .16), at, rot, pm, strap=dark)
        at, rot = t.on(math.pi + .4, cz - .06, .06)
        put += pouch((.085, .05, .14), at, rot, pm, strap=dark)
        at, rot = t.on(0, cz + .06, .047)
        put += webbing(3, .2, at[0], at[1], at[2], rot, m)
        if radio:
            at, rot = t.on(math.pi - 1.0, cz + .02, .05)
            q = p.box((.055, .036, .13), at, (0, 0, rot), dark, .006)
            ant = p.between((at[0], at[1], at[2] + .06), (at[0] + .012, at[1] + .02, at[2] + .3), .0045, dark, 8, radius2=.003)
            at2, rot2 = t.on(.42, cz + .13, .052)
            put += [q, ant, p.box((.042, .026, .062), at2, (0, 0, rot2), dark, .006),
                    p.tube([at2 + Vector((.01, 0, .03)), at2 + Vector((.05, .02, .07)), at2 + Vector((.09, .09, .085))], .004, dark, 6)]
        o += [rigid(x, 'Chest') for x in put]
        if plate_text:
            im = p.lettering(plate_text, f'{TMP}/{name}_back.png', text_fg, tuple(int(255 * (x ** (1 / 2.2))) for x in color), (512, 120))
            pm2 = p.surf(name + '_patch', (1, 1, 1), rough=.85, noise=.04, diffuse=im)
            o.append(patch_on(o[1], t.y, math.pi, cz + .10, .2, .2 * 120 / 512, pm2))
            o.append(patch_on(o[0], t.y, 0, cz + .11, .14, .14 * 120 / 512, pm2))
        return o
    return make


def belt_kit(color, holster=True):
    def make(c):
        t, h = c['torso'], c['h']
        m = cordura('belt', color)
        dark = p.surf('gear_dark', (.025, .026, .028), rough=.5, noise=.1, bump=.2, wear=.5, edge=.002)
        z = float(to_blender(h.pos['Hips'])[2]) + .075
        o = [t.belt(m, z, .046, .004, .008)]
        put = []
        for a in (.9, 1.45, -2.2, 2.3):
            at, rot = t.on(a, z - .02, .032)
            put += pouch((.07, .035, .1), at, rot, m, strap=dark)
        o += [rigid(x, 'Hips') for x in put]
        if holster:
            hip = to_blender(h.pos['Thigh.R'])
            kn = to_blender(h.pos['Shin.R'])
            q = hip + (kn - hip) * .42
            x = q[0] - .1
            put = [p.box((.036, .085, .19), (x, q[1], q[2]), (8, -5, 0), dark, .01, 3, taper=(1, 1.2)),
                   p.box((.024, .036, .1), (x - .002, q[1] + .035, q[2] + .12), (24, -5, 0), dark, .008, 2),
                   p.box((.022, .11, .15), (x + .022, q[1], q[2] - .01), (0, -5, 0), m, .004)]
            o += [rigid(x_, 'Thigh.R') for x_ in put]
        return o
    return make


def tactical_head(mask_color=None, with_goggles=True):
    def make(c):
        dark = p.surf('gear_dark', (.025, .026, .028), rough=.5, noise=.1, bump=.2, wear=.5, edge=.002)
        shell_m = p.surf('helmet', (.036, .038, .042), rough=.72, noise=.1, bump=.5, bump_scale=600, wear=.35, edge=.004, dirt=.04)
        foam = p.surf('foam', (.018, .018, .02), rough=.9, noise=.1)
        velcro = p.surf('velcro', (.03, .032, .034), rough=.95, bump=.9, bump_scale=1500, noise=.2)
        ce = c['center']
        o = helmet(c['h'], ce, shell_m, dark, velcro) + headset(ce, dark, foam)
        if with_goggles:
            lens = p.surf('lens', (.03, .028, .022), rough=.12, noise=0, rough_noise=0)
            o += goggles(ce, dark, lens)
        chin = [(ce[0] + s * .085, ce[1] + .0, ce[2] - .1) for s in (-1, 1)]
        jaw = c['eye'][2] - .115
        o.append(rigid(p.tube([chin[0], (-.055, ce[1] - .045, jaw), (0, ce[1] - .062, jaw - .008), (.055, ce[1] - .045, jaw), chin[1]],
                              .005, dark, 6), 'Head'))
        return o
    return make


def balaclava(color):
    def make(c):
        h, eye = c['h'], c['eye']
        m = p.surf('knit', color, rough=.95, bump=.9, bump_scale=1300, noise=.15)
        low = h.pos['Head'][1] - .1

        def test(q):
            if q.z < low or abs(q.x) > .14:
                return False
            opening = abs(q.z - eye[2] - .004) < .021 and q.y < c['center'][1] - .035
            return not opening
        o = shell(c['head'], 'balaclava', m, test, .006, 0, smooth=4)
        return [o]
    return make


def head_scarf(color, color2):
    def make(c):
        h, eye, ce = c['h'], c['eye'], c['center']
        camo = [(0, color), (.5, color2), (.56, color)]
        m = p.surf('scarf', color, rough=.95, bump=.8, bump_scale=700, noise=.25, scale=45, camo=camo, camo_scale=55, dirt=.2)
        low = h.pos['Head'][1] - .02

        def test(q):
            if q.z < low or abs(q.x) > .15:
                return False
            return not (abs(q.z - eye[2] - .002) < .024 and q.y < ce[1] - .03)
        o = shell(c['head'], 'wrap', m, test, .013, 0, smooth=4)
        rng = np.random.default_rng(4)
        me = o.data
        for v in me.vertices:
            q = v.co
            a = math.atan2(q.x, -(q.y - ce[1]))
            f = math.sin(q.z * 95 + math.sin(a * 2) * 2.2 + a) * .0045 + math.sin(q.z * 190 + a * 3) * .002
            n = Vector((q.x, q.y - ce[1], 0)).normalized()
            if abs(q.z - eye[2]) > .02:
                v.co += n * (f + .004)
        neck = to_blender(h.pos['Head'])
        roll = []
        for s in np.linspace(0, math.tau, 33):
            r = 1.02
            roll.append((ce[0] + .101 * r * math.sin(s), ce[1] - .123 * r * math.cos(s), eye[2] + .052 + .012 * math.sin(2 * s + 1)))
        band = rigid(p.tube(roll, [.015 + .003 * math.sin(i * 1.7) for i in range(33)], m, 9), 'Head')
        return [o, band] + neck_blend(scarf((neck[0], neck[1] - .012, neck[2] - .035), m, 3), h)
    return make


def shemagh(color, color2):
    def make(c):
        h = c['h']
        camo = [(0, color), (.5, color2), (.56, color)]
        m = p.surf('scarf', color, rough=.95, bump=.8, bump_scale=700, noise=.25, scale=45, camo=camo, camo_scale=55, dirt=.2)
        neck = to_blender(h.pos['Head'])
        return neck_blend(scarf((neck[0], neck[1] - .012, neck[2] - .035), m, 3), h)
    return make


def beard(color):
    def make(c):
        h, eye, ce = c['h'], c['eye'], c['center']
        m = p.surf('beard', color, rough=.9, bump=1.0, bump_scale=1100, noise=.35, scale=160)

        def test(q):
            f = q.y < ce[1] + .005
            low = eye[2] - .145 < q.z < eye[2] - .052
            mouth = abs(q.x) < .024 and abs(q.z - (eye[2] - .073)) < .0075
            nose = abs(q.x) < .02 and q.z > eye[2] - .056
            cheek = q.z > eye[2] - .075 and abs(q.x) < .046 and not abs(q.z - (eye[2] - .063)) < .008
            return f and low and not mouth and not nose and not cheek
        return [shell(c['head'], 'beard', m, test, .0035, 0, smooth=2)]
    return make


def brow(color=(.05, .035, .025)):
    """Kaş dokusu ten üzerine ince şerit olarak işlenir."""
    def make(c):
        m = p.surf('brow', color, rough=.9, noise=.3, scale=200)
        eye, o = c['eye'], []
        from mathutils.bvhtree import BVHTree
        me = c['head'].data
        tree = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(q.vertices) for q in me.polygons])
        for s in (-1, 1):
            V, F = [], []
            n = 9
            for i in range(n):
                t = i / (n - 1)
                x = s * (.014 + .036 * t)
                z = eye[2] + .0185 + .006 * math.sin(t * 2.4) - .004 * t
                w = .0042 * (1 - t * .65)
                for dz in (-w, w):
                    hit = tree.ray_cast(Vector((x, -1, z + dz)), Vector((0, 1, 0)), 2)
                    V.append((hit[0] or Vector((x, eye[1] - .02, z))) + Vector((0, -.0012, 0)))
            for i in range(n - 1):
                f = (i * 2, i * 2 + 2, i * 2 + 3, i * 2 + 1)
                F.append(f if s > 0 else f[::-1])
            o.append(rigid(k.mesh_object('brow', V, F, None, m), 'Head'))
        return o
    return make


def patrol_vest(c):
    t, h = c['torso'], c['h']
    m = p.surf('hivis', (.62, .035, .025), rough=.8, noise=.12, scale=25, bump=.4, bump_scale=800, dirt=.12)
    ref = p.surf('reflective', (.62, .65, .66), rough=.35, noise=.08, bump=.4, bump_scale=900)
    dark = p.surf('gear_dark', (.025, .026, .028), rough=.5, noise=.1, bump=.2, wear=.5, edge=.002)
    cz = float(to_blender(h.pos['Chest'])[2])
    o = [t.panel('front', m, -1.1, 1.1, cz - .2, cz + .17, .010, .006, cut=.06, narrow=.3, bevel=.002),
         t.panel('back', m, math.pi - 1.15, math.pi + 1.15, cz - .2, cz + .2, .010, .006, cut=.06, narrow=.25, bevel=.002)]
    for s in (-1, 1):
        o.append(t.panel('side', m, s * .95, s * 2.15, cz - .2, cz - .02, .009, .005, nx=9, nz=8, bevel=.002))
        o.append(t.strap(s * .1, m, .075, .006))
    for z in (cz - .14, cz - .06):
        for a, b in ((-1.1, 1.1), (1.0, 2.1), (-2.1, -1.0), (math.pi - 1.1, math.pi + 1.1)):
            o.append(t.panel('strip', ref, a, b, z - .016, z + .016, .0225, .002, nx=16, nz=3, smooth=3, bevel=0))
    im = p.lettering('JANDARMA', f'{TMP}/patrol_back.png', (245, 246, 248), (205, 40, 32), (512, 120))
    pm = p.surf('patrol_patch', (1, 1, 1), rough=.6, noise=.04, diffuse=im)
    o.append(patch_on(o[1], t.y, math.pi, cz + .06, .22, .22 * 120 / 512, pm))
    o.append(patch_on(o[0], t.y, 0, cz + .06, .2, .2 * 120 / 512, pm))
    at, rot = t.on(.55, cz + .1, .032)
    o.append(rigid(p.box((.05, .032, .09), at, (0, 0, rot), dark, .006), 'Chest'))
    return o


def patrol_cap(c):
    ce = c['center']
    m = cordura('cap', (.035, .048, .09), dirt=.05)
    im = p.lettering('J', f'{TMP}/badge.png', (40, 30, 10), (222, 178, 70), (128, 128), pad=.2, border=(150, 110, 30))
    b = p.surf('badge', (1, 1, 1), rough=.35, noise=0, diffuse=im)
    return cap((ce[0], ce[1], ce[2] + .012), m, b)


def arm_patch(c):
    """Omuzda sarı çerçeveli birlik arması."""
    h = c['h']
    im = p.lettering('J', f'{TMP}/arm.png', (250, 205, 40), (20, 22, 26), (128, 160), pad=.18, border=(250, 205, 40))
    m = p.surf('armpatch', (1, 1, 1), rough=.85, noise=.05, diffuse=im)
    from mathutils.bvhtree import BVHTree
    me = c['cloth'].data
    tree = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(q.vertices) for q in me.polygons])
    out = []
    for s in 'LR':
        a, b = to_blender(h.pos['UpperArm.' + s]), to_blender(h.pos['Forearm.' + s])
        d = Vector(b - a).normalized()
        outward = Vector((1 if s == 'L' else -1, 0, .9))
        outward = (outward - d * outward.dot(d)).normalized()
        side = d.cross(outward).normalized()
        cc = Vector(a) + d * .11
        V, F, U = [], [], []
        n = 5
        for i in range(n):
            for j in range(n):
                u, v = i / (n - 1), j / (n - 1)
                q = cc + side * (u - .5) * .062 - d * (v - .5) * .076
                hit = tree.ray_cast(q + outward * .2, -outward, .3)
                V.append((hit[0] or q) + outward * .003)
        for i in range(n - 1):
            for j in range(n - 1):
                f = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                F.append(tuple(x * n + y for x, y in f))
                U += [(x / (n - 1), y / (n - 1)) for x, y in f]
        o = k.mesh_object('arm', V, F, U, m)
        # dış yüz dışa baksın; yazı ters düşerse u aynalanır
        me2 = o.data
        me2.update()
        if me2.polygons[0].normal.dot(outward) < 0:
            me2.flip_normals()
            for l in me2.uv_layers[0].data:
                l.uv.x = 1 - l.uv.x
        out.append(densify(rigid(o, 'UpperArm.' + s), 2.0))
    return out


def pads(color):
    def make(c):
        return knee_pads(c['h'], p.surf('kneepad', color, rough=.6, noise=.12, bump=.2, wear=.5, edge=.004, dirt=.35),
                         cordura('padstrap', color))
    return make


CAST = {
    'Commander': lambda: character('Commander', 'commander', 'male_casualsuit01', dict(camo=BLACK, dirt=.03, rough=.9, bump=.25, bump_scale=1100),
                                   dict(camo=BLACK, dirt=.1, rough=.9, bump=.25, bump_scale=1100), ('shoes04', (.5, .5, .53), 1.0),
                                   [carrier((.034, .036, .040), 'JANDARMA'), belt_kit((.03, .032, .035)), tactical_head(None, False),
                                    pads((.035, .036, .04)), arm_patch, brow(), beard((.045, .03, .022))], gloves=(.03, .031, .034)),
    'Operator': lambda: character('Operator', 'soldier', 'male_casualsuit01', dict(camo=BLACK, dirt=.03, rough=.9, bump=.25, bump_scale=1100),
                                  dict(camo=BLACK, dirt=.1, rough=.9, bump=.25, bump_scale=1100), ('shoes04', (.5, .5, .53), 1.0),
                                  [carrier((.034, .036, .040), 'JANDARMA'), belt_kit((.03, .032, .035)), balaclava((.028, .029, .032)),
                                   tactical_head(), pads((.035, .036, .04)), arm_patch], gloves=(.03, .031, .034)),
    'Patrol': lambda: character('Patrol', 'soldier', 'male_casualsuit01', dict(camo=NAVY, rough=.9, dirt=.12, bump=.25, bump_scale=1100),
                                dict(camo=NAVY, rough=.9, dirt=.22, bump=.25, bump_scale=1100), ('shoes04', (.5, .5, .55), 1.0),
                                [patrol_vest, belt_kit((.025, .025, .028), True), patrol_cap, brow()], hair=('short04', (.05, .035, .025)),
                                skin='skin_young_caucasian_male'),
    'HostileA': lambda: character('HostileA', 'hostile', 'male_casualsuit01', dict(camo=[(0, (.035, .034, .034)), (.55, (.05, .048, .046))], dirt=.3, rough=.92),
                                  dict(camo=[(0, (.30, .225, .13)), (.5, (.36, .275, .165))], dirt=.45, rough=.92), ('shoes02', (.8, .72, .62), 1.0),
                                  [carrier((.135, .095, .055), None, (.10, .072, .043), radio=False, name='rig'), belt_kit((.07, .05, .03), False),
                                   head_scarf((.36, .26, .15), (.09, .055, .035))]),
    'HostileB': lambda: character('HostileB', 'hostile', 'male_casualsuit05', dict(camo=[(0, (.085, .092, .055)), (.5, (.10, .105, .066))], dirt=.35, rough=.9),
                                  dict(camo=[(0, (.13, .115, .09)), (.5, (.16, .14, .11))], dirt=.45, rough=.92), ('shoes02', (.8, .72, .62), 1.0),
                                  [shemagh((.50, .46, .40), (.05, .05, .055)), beard((.03, .022, .017)), brow((.03, .022, .017)),
                                   belt_kit((.07, .055, .035), False)], hair=('short02', (.045, .032, .024))),
    'HostileC': lambda: character('HostileC', 'soldier', 'male_casualsuit03', dict(camo=[(0, (.20, .165, .11)), (.45, (.10, .095, .06)), (.6, (.055, .05, .035))], camo_scale=14, dirt=.3, rough=.92),
                                  dict(camo=[(0, (.20, .165, .11)), (.45, (.10, .095, .06)), (.6, (.055, .05, .035))], camo_scale=14, dirt=.4, rough=.92),
                                  ('shoes02', (.8, .72, .62), 1.0),
                                  [carrier((.05, .055, .035), None, (.06, .06, .04), side=False, radio=False, name='rig2'), belt_kit((.05, .045, .03), False),
                                   balaclava((.035, .034, .032))]),
}

if __name__ == '__main__':
    for n in (sys.argv[1:] or CAST):
        CAST[n]()
