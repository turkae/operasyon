"""Çam, çalı, ot ve kaya: dokular + ağlar + uzak görünüm kartları."""
import sys, math, os
from props import *
from PIL import Image, ImageDraw, ImageFilter

TEX, MESH = OUT + '/Textures/', OUT + '/Meshes/'
os.makedirs(TEX, exist_ok=True)
os.makedirs(MESH, exist_ok=True)


def bleed(img, base):
    """Saydam bölgelere yaprak rengi taşırılır; kenarda beyaz/siyah hale oluşmaz."""
    a = np.asarray(img, np.float32) / 255
    rgb, al = a[..., :3], a[..., 3:]
    acc, wt = rgb * al, al
    for r in (2, 4, 8, 16, 32):
        f = lambda c: np.asarray(Image.fromarray((np.clip(c, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255
        acc = acc + np.stack([f(acc[..., i]) for i in range(3)], -1) * .05
        wt = wt + f(wt[..., 0])[..., None] * .05
    fill = np.where(wt > 1e-3, acc / np.maximum(wt, 1e-3), np.asarray(base) / 255)
    out = np.concatenate([rgb * al + fill * (1 - al), al], -1)
    return Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')


# ---------------------------------------------------------------- Dokular

def needles():
    """İki çam dalı (sol/sağ yarı). Dipten uca aşağıdan yukarı."""
    W, H, Q = 1024, 1024, 3
    r = np.random.default_rng(11)
    img = Image.new('RGBA', (W * Q, H * Q), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def tuft(x, y, ang, length, n, spread, depth):
        for i in range(n):
            t = i / n
            a = ang + r.normal(0, spread)
            l = length * r.uniform(.7, 1.1)
            g = depth * r.uniform(.72, 1.25)
            hue = r.random()
            c = (int(np.clip((62 + 44 * hue) * g, 0, 255)), int(np.clip((82 + 30 * hue) * g, 0, 255)), int(np.clip((36 + 12 * hue) * g, 0, 255)), 255)
            bend = r.normal(0, .12)
            x1, y1 = x + math.sin(a) * l * .55, y - math.cos(a) * l * .55
            x2, y2 = x1 + math.sin(a + bend) * l * .45, y1 - math.cos(a + bend) * l * .45
            d.line([(x, y), (x1, y1), (x2, y2)], c, int(Q * r.uniform(1.5, 2.6)))

    def shoot(x, y, ang, length, depth, width):
        n = int(length / (7 * Q))
        pts = [(x, y)]
        for i in range(n):
            ang += r.normal(0, .05)
            pts.append((pts[-1][0] + math.sin(ang) * length / n, pts[-1][1] - math.cos(ang) * length / n))
        d.line(pts, (int(78 * depth), int(58 * depth), int(42 * depth), 255), max(2, int(width)))
        for i, (px, py) in enumerate(pts):
            t = i / len(pts)
            if t < .12:
                continue
            tuft(px, py, ang + r.choice((-1, 1)) * r.uniform(.25, .95), (46 + 16 * (1 - abs(t - .5))) * Q, 9, .30, depth)
        tuft(*pts[-1], ang, 58 * Q, 34, .34, depth * 1.12)
        return pts
    for k_ in range(2):
        cx = (W * .25 + k_ * W * .5) * Q
        for depth, scale in ((.55, 1.0), (.78, .94), (1.0, .88)):
            main = []
            x, y, a = cx, H * Q - 4, r.normal(0, .02)
            for i in range(60):
                a = a * .9 + r.normal(0, .02)
                main.append((x, y))
                x += math.sin(a) * H * Q * .0146
                y -= math.cos(a) * H * Q * .0146
            d.line(main, (int(88 * depth), int(66 * depth), int(50 * depth), 255), int(9 * Q * depth))
            for i in range(10, 58, 4 if depth < 1 else 5):
                t = i / 60
                l = W * .19 * Q * (1 - .55 * t) * r.uniform(.75, 1.1) * scale
                for s in (-1, 1):
                    px, py = main[min(59, i + int(r.integers(0, 3)))]
                    shoot(px, py, s * r.uniform(.75, 1.05), l, depth, 4 * Q)
            shoot(*main[-1], 0, H * .05 * Q, depth, 4 * Q)
    img = img.resize((W, H), Image.LANCZOS)
    bleed(img, (70, 84, 40)).save(TEX + 'PineNeedles_d.png', optimize=True)


def leaves():
    """Maki çalısı: küçük sert yapraklı sürgünler."""
    W, Q = 512, 4
    r = np.random.default_rng(5)
    img = Image.new('RGBA', (W * Q, W * Q), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for depth in (.55, .78, 1.0):
        for b in range(17):
            a = (b - 8) / 8 * 1.15 + r.normal(0, .06)
            x, y = W * Q * .5, W * Q * .995
            pts = [(x, y)]
            L = W * Q * (.93 - abs(a) * .27) * r.uniform(.72, 1)
            for i in range(26):
                a += r.normal(0, .05)
                x += math.sin(a) * L / 26
                y -= math.cos(a) * L / 26
                pts.append((x, y))
            d.line(pts, (int(92 * depth), int(72 * depth), int(52 * depth), 255), 2 * Q)
            for i, (px, py) in enumerate(pts[5:]):
                for s in (-1, 1):
                    t = a + s * r.uniform(.5, 1.2)
                    l, w = 25 * Q * r.uniform(.7, 1.1), 6.5 * Q * r.uniform(.8, 1.2)
                    u, v = (math.sin(t), -math.cos(t)), (math.cos(t), math.sin(t))
                    g, h = depth * r.uniform(.75, 1.25), r.random()
                    c = lambda m: (int((70 + 45 * h) * g * m), int((88 + 26 * h) * g * m), int((38 + 14 * h) * g * m), 255)
                    P = lambda f, o: (px + u[0] * l * f + v[0] * w * o, py + u[1] * l * f + v[1] * w * o)
                    d.polygon([P(0, 0), P(.35, .5), P(.7, .42), P(1, 0)], c(1.08))
                    d.polygon([P(0, 0), P(.35, -.5), P(.7, -.42), P(1, 0)], c(.86))
    img = img.resize((W, W), Image.LANCZOS)
    bleed(img, (72, 84, 40)).save(TEX + 'Shrub_d.png', optimize=True)


def grass():
    """Dört öbek: yeşil, kuru, başaklı, seyrek."""
    W, H, Q = 1024, 512, 4
    r = np.random.default_rng(8)
    img = Image.new('RGBA', (W * Q, H * Q), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    kinds = (((92, 104, 46), (150, 146, 78), 150, 0), ((136, 116, 66), (198, 174, 110), 120, 0), ((112, 108, 54), (190, 166, 100), 95, .4), ((84, 100, 44), (168, 152, 86), 70, .12))
    for q, (c0, c1, n, ear) in enumerate(kinds):
        cx = (q + .5) * W / 4 * Q
        for i in range(n):
            depth = .6 + .5 * i / n
            x = cx + r.normal(0, W * .035) * Q
            a = (x - cx) / (W * .125 * Q) * .55 + r.normal(0, .13)
            L = H * Q * r.uniform(.45, .93) * (1 - abs(a) * .35)
            w = r.uniform(3.2, 5.6) * Q
            curl = a * r.uniform(.3, 1.4) + r.normal(0, .2)
            m = 9
            P, y, ang = [], H * Q, a
            xx = x
            for j in range(m + 1):
                P.append((xx, y, w * (1 - (j / m) ** 1.6)))
                ang = a + curl * (j / m) ** 2
                xx += math.sin(ang) * L / m
                y -= math.cos(ang) * L / m
            lo, hi = (q * W / 4 + 3) * Q, ((q + 1) * W / 4 - 3) * Q
            for j in range(m):
                (xa, ya, wa), (xb, yb, wb) = P[j], P[j + 1]
                t = (j + .5) / m
                g = depth * r.uniform(.96, 1.04)
                c = tuple(int(np.clip((c0[e] * (1 - t) + c1[e] * t) * g * (.55 + .45 * min(1, t * 2.5)), 0, 255)) for e in range(3)) + (255,)
                cl = lambda v: min(max(v, lo), hi)
                d.polygon([(cl(xa - wa / 2), ya), (cl(xa + wa / 2), ya), (cl(xb + wb / 2), yb), (cl(xb - wb / 2), yb)], c)
            if r.random() < ear:
                for e in range(16):
                    t = e / 16
                    ex, ey = P[-1][0] - math.sin(ang) * 60 * Q * t, P[-1][1] + math.cos(ang) * 60 * Q * t
                    s = (-1) ** e
                    d.line([(ex, ey), (ex + s * 7 * Q, ey - 11 * Q)], (int(196 * depth), int(166 * depth), int(104 * depth), 255), 3 * Q)
    img = img.resize((W, H), Image.LANCZOS)
    bleed(img, (130, 120, 66)).save(TEX + 'Grass_d.png', optimize=True)


def bark():
    for a, b in (('diff', 'd'), ('nor', 'n')):
        im = Image.open(f'{k.PACK}/bark_brown_02_2k_jpg/bark_brown_02_{a}_2k.jpg').convert('RGB').resize((512, 512), Image.LANCZOS)
        if b == 'd':
            q = np.asarray(im, np.float32) / 255
            q = q * np.array([1.12, .98, .9]) * .95
            im = Image.fromarray((np.clip(q, 0, 1) * 255).astype(np.uint8))
        im.save(TEX + f'Bark_{b}.jpg', quality=90, subsampling=0)


# ---------------------------------------------------------------- Ağlar

class Cards:
    """Köşe normali ve rengi elle verilen ağ (Unity ekseni)."""

    def __init__(self):
        self.v, self.n, self.c, self.uv, self.f, self.m = [], [], [], [], [], []

    def add(self, pts, normals, colors, uvs, faces, mat):
        o = len(self.v)
        self.v += pts
        self.n += normals
        self.c += colors
        self.uv += uvs
        self.f += [tuple(i + o for i in f) for f in faces]
        self.m += [mat] * len(faces)

    def strip(self, A, B, uva, uvb, normal, color, mat):
        """A[i]-B[i] kenarları arasında bant."""
        n = len(A)
        pts = [q for a, b in zip(A, B) for q in (a, b)]
        uv = [q for a, b in zip(uva, uvb) for q in (a, b)]
        self.add(pts, [normal(q) for q in pts], [color(q, i // 2 / max(1, n - 1)) for i, q in enumerate(pts)], uv,
                 [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n - 1)], mat)

    def trunk(self, path, radii, sides, mat, tile=(2, 1.6)):
        rings = []
        for (q, r) in zip(path, radii):
            rings.append([(Vector((math.cos(t), 0, math.sin(t))), q, r) for t in np.linspace(0, math.tau, sides + 1)])
        pts = [q + d * r for ring in rings for d, q, r in ring]
        nor = [d for ring in rings for d, q, r in ring]
        uv = [(i / sides * tile[0], q.y / tile[1]) for ring in rings for i, (d, q, r) in enumerate(ring)]
        s = sides + 1
        faces = [(a * s + i, (a + 1) * s + i, (a + 1) * s + i + 1, a * s + i + 1) for a in range(len(path) - 1) for i in range(sides)]
        ao = [(0, 1, 0, 1) if q.y < 3 else (0, .75, 0, 1) for q in pts]
        self.add(pts, nor, ao, uv, faces, mat)

    def build(self, name, mats):
        loops = [i for f in self.f for i in f]
        ob = k.mesh_object(name, [U(*v) for v in self.v], self.f, [self.uv[i] for i in loops], None)
        me = ob.data
        for m in mats:
            me.materials.append(m)
        me.polygons.foreach_set('material_index', self.m)
        col = me.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT')
        col.data.foreach_set('color', np.asarray(self.c, np.float32).ravel())
        me.normals_split_custom_set_from_vertices([U(*n.normalized()) for n in self.n])
        return ob


def lit(name, tex, alpha=True, rough=.8):
    return k.material(name, diffuse=TEX + tex, alpha=alpha, rough=rough)


def pine(seed, height, bare, spread):
    r = np.random.default_rng(seed)
    lean = Vector((r.normal(0, .25), 0, r.normal(0, .25)))
    axis = lambda y: Vector((lean.x * math.sin(y / height * 2.2) + .12 * math.sin(y * .9 + seed), y, lean.z * math.sin(y / height * 1.9)))
    radius = lambda y: (.21 * (1 - y / height) ** .8 + .1 * math.exp(-y / .35)) * height / 13 + .02
    whorls, y = [], height * bare
    while y < height * .985:
        t = (y - height * bare) / (height * (1 - bare))
        L = spread * (math.sin(math.pi * min(1, .22 + t * .8)) ** .8) * r.uniform(.8, 1.1) + .25
        whorls.append((y, L, t, r.uniform(0, 6.28), int(r.integers(4, 7)) if t < .85 else 4))
        y += height * .05 * (1.05 - t * .55) * r.uniform(.8, 1.2)
    centre = Vector((0, height * (bare + (1 - bare) * .42), 0))

    def make(level):
        c = Cards()
        ys = np.linspace(-.4, height * .97, (9, 4)[level])
        c.trunk([axis(max(0, q)) + Vector((0, min(0, q), 0)) for q in ys], [radius(max(0, q)) for q in ys], (10, 5)[level], 0)
        rr = np.random.default_rng(seed + 1)
        for y, L, t, a0, n in whorls:
            for b in range(n):
                a = a0 + b * math.tau / n + rr.normal(0, .22)
                l = L * rr.uniform(.72, 1.12)
                up = .28 + t * .5 + rr.normal(0, .1)
                droop = .34 * (1 - t)
                side_, half = rr.integers(0, 2), .0
                o = axis(y)
                out = Vector((math.cos(a), 0, math.sin(a)))
                tan = Vector((-math.sin(a), 0, math.cos(a)))
                segs = 3 if level == 0 else 2
                line = [o + out * (l * s) + Vector((0, l * (up * s - droop * s * s * 1.6 + .25 * s ** 4), 0)) for s in np.linspace(0, 1, segs + 1)]
                wide = l * (.40 if level == 0 else .52) + .22
                u0 = .5 * side_
                for cross in ((0, 1) if level == 0 else (0,)):
                    A, B, UA, UB = [], [], [], []
                    for s, q in zip(np.linspace(0, 1, segs + 1), line):
                        lift = Vector((0, 1, 0))
                        w = (tan * .94 + lift * rr.uniform(-.1, .1)) if cross == 0 else (lift * .9 + tan * .3)
                        ww = wide * (1 if cross == 0 else .72)
                        A.append(q - w * ww + Vector((0, -.16 * ww, 0)))
                        B.append(q + w * ww + Vector((0, -.16 * ww, 0)))
                        UA.append((u0 + .01, .01 + .98 * s))
                        UB.append((u0 + .49, .01 + .98 * s))
                    ph = rr.random()
                    c.strip(A, B, UA, UB, lambda q: (q - centre) * Vector((1, .8, 1)) + Vector((0, .9, 0)),
                            lambda q, s: (min(1, .15 + .85 * s) * min(1, q.y / height), min(1, .42 + .62 * ((q - axis(q.y)).xz.length / max(L, .8))), ph, 1), 1)
        # tepe sürgünü
        top = axis(height * .97)
        for e in range(2 if level == 0 else 1):
            w = Vector((math.cos(e * 1.57), 0, math.sin(e * 1.57))) * .38
            c.strip([top - w + Vector((0, -.7, 0)), top - w + Vector((0, .75, 0))], [top + w + Vector((0, -.7, 0)), top + w + Vector((0, .75, 0))],
                    [(.01, .01), (.01, .99)], [(.49, .01), (.49, .99)], lambda q: q - centre, lambda q, s: (1, 1, .5, 1), 1)
        return c
    return make


def impostor(ob, name, height, half, size=(512, 1024)):
    """Uzaktaki ağaç için yandan çekilmiş saydam resim (ışıksız, yalnız renk ve örtülme)."""
    sc = bpy.context.scene
    for m in ob.data.materials:
        nt = m.node_tree
        b = nt.nodes.get('Principled BSDF')
        out = nt.nodes.get('Material Output')
        tex = next(n for n in nt.nodes if n.type == 'TEX_IMAGE')
        em, tr, mix = nt.nodes.new('ShaderNodeEmission'), nt.nodes.new('ShaderNodeBsdfTransparent'), nt.nodes.new('ShaderNodeMixShader')
        at, mul, sep = nt.nodes.new('ShaderNodeAttribute'), nt.nodes.new('ShaderNodeMix'), nt.nodes.new('ShaderNodeSeparateColor')
        at.attribute_name = 'Color'
        mul.data_type, mul.blend_type = 'RGBA', 'MULTIPLY'
        mul.inputs['Factor'].default_value = 1
        nt.links.new(at.outputs['Color'], sep.inputs[0])
        nt.links.new(tex.outputs['Color'], mul.inputs[6])
        nt.links.new(sep.outputs[1], mul.inputs[7])
        nt.links.new(mul.outputs[2], em.inputs['Color'])
        if m.name.startswith('Bark'):
            nt.links.new(em.outputs[0], out.inputs['Surface'])
        else:
            nt.links.new(tex.outputs['Alpha'], mix.inputs[0])
            nt.links.new(tr.outputs[0], mix.inputs[1])
            nt.links.new(em.outputs[0], mix.inputs[2])
            nt.links.new(mix.outputs[0], out.inputs['Surface'])
    sc.render.engine = 'CYCLES'
    sc.cycles.samples, sc.cycles.transparent_max_bounces = 24, 40
    sc.cycles.use_denoising = False
    sc.render.film_transparent = True
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.image_settings.file_format, sc.render.image_settings.color_mode = 'PNG', 'RGBA'
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = height + .6
    cam.location, cam.rotation_euler = (0, -40, (height + .6) / 2 - .1), (math.pi / 2, 0, 0)
    sc.camera = cam
    sc.render.filepath = f'{TMP}/{name}.png'
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    im = Image.open(f'{TMP}/{name}.png').convert('RGBA')
    bleed(im, (62, 74, 38)).save(TEX + name + '_d.png', optimize=True)


def pines():
    specs = dict(PineA=(3, 13.5, .30, 2.5), PineB=(9, 11.0, .20, 2.3), PineC=(21, 6.5, .06, 1.75))
    for name, (seed, h, bare, spread) in specs.items():
        k.reset()
        mats = [lit('Bark', 'Bark_d.jpg', False), lit('PineNeedles', 'PineNeedles_d.png')]
        make = pine(seed, h, bare, spread)
        meta = dict(height=h)
        for level in (0, 1):
            ob = make(level).build(name, mats)
            export.write(f'{MESH}{name}{"_lod1" if level else ""}.bytes', ob, colors=True, materials=['Bark', 'PineNeedles'], meta=meta)
            if level:
                bpy.data.objects.remove(ob)
            else:
                keep = ob
        W = (h + .6) / 2
        W = max(W, spread * 2.5)
        impostor(keep, name + '_Far', h, W / 2, (int(1024 * W / (h + .6)), 1024))
        bpy.data.objects.remove(keep)
        c = Cards()
        for a in (0, math.pi / 2):
            d = Vector((math.cos(a), 0, math.sin(a))) * W / 2
            up = Vector((0, h + .6 - .4, 0))
            lo = Vector((0, -.4, 0))
            c.strip([lo - d, up - d], [lo + d, up + d], [(0, 0), (0, 1)], [(1, 0), (1, 1)],
                    lambda q: (q - Vector((0, h * .5, 0))) * Vector((1, .5, 1)) + Vector((0, h * .25, 0)), lambda q, s: (0, 1, .5, 1), 0)
        export.write(f'{MESH}{name}_lod2.bytes', c.build(name, [k.material('far', (1, 1, 1))]), colors=True, materials=[name + '_Far'], meta=meta)


def shrubs():
    for name, seed, h, n in (('ShrubA', 4, 1.15, 13), ('ShrubB', 6, .75, 10)):
        k.reset()
        r = np.random.default_rng(seed)
        for level in (0, 1):
            c = Cards()
            for i in range(n if level == 0 else 4):
                a = i * 2.4 + r.normal(0, .2)
                tilt = r.uniform(.08, .75) * (i / n) ** .5 if level == 0 else .2
                o = Vector((math.cos(a), 0, math.sin(a))) * r.uniform(0, .22) * h
                up = Vector((math.cos(a) * math.sin(tilt), math.cos(tilt), math.sin(a) * math.sin(tilt)))
                w = up.cross(Vector((math.cos(a + r.uniform(-.6, .6)), 0, math.sin(a + .1)))).normalized() * h * .55
                l = h * r.uniform(.75, 1.05)
                c.strip([o - w - Vector((0, .06, 0)), o - w + up * l], [o + w - Vector((0, .06, 0)), o + w + up * l], [(0, 0), (0, 1)], [(1, 0), (1, 1)],
                        lambda q: q * 1.0 + Vector((0, h * .5, 0)), lambda q, s: (s * .7, .45 + .55 * s, a % 1, 1), 0)
            export.write(f'{MESH}{name}{"_lod1" if level else ""}.bytes', c.build(name, [lit('Shrub', 'Shrub_d.png')]), colors=True, materials=['Shrub'])
    for q in range(4):
        k.reset()
        c = Cards()
        for i in range(3):
            a = i * math.pi / 3 + .2
            d = Vector((math.cos(a), 0, math.sin(a))) * .34
            t = Vector((-math.sin(a), 0, math.cos(a))) * (.05 if i % 2 else -.05)
            h = (.5, .46, .62, .42)[q]
            lo = Vector((0, -.03, 0))
            c.strip([lo - d, Vector((0, h, 0)) - d * 1.05 + t], [lo + d, Vector((0, h, 0)) + d * 1.05 + t], [(q / 4, .0), (q / 4, 1)], [((q + 1) / 4, 0), ((q + 1) / 4, 1)],
                    lambda p_: Vector((p_.x * .3, 1, p_.z * .3)), lambda p_, s: (s, .5 + .5 * s, .5, 1), 0)
        export.write(f'{MESH}Grass{q}.bytes', c.build('g', [lit('Grass', 'Grass_d.png')]), colors=True, materials=['Grass'])


def rocks():
    from mathutils import noise
    for i, (name, seed, flat, ridg) in enumerate((('RockA', 1, .72, .42), ('RockB', 5, .55, .5), ('RockC', 12, .95, .36))):
        k.reset()
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=6, radius=1)
        ob = bpy.context.object
        off = Vector((seed * 7.3, seed * 1.7, 3.1))
        for v in ob.data.vertices:
            d = v.co.normalized()
            cell = noise.voronoi(d * 1.15 + off)[0]
            f = 1 + ridg * (cell[1] - cell[0]) - .28
            f += .2 * noise.noise(d * 1.6 + off) + .07 * noise.noise(d * 5 + off) + .025 * noise.noise(d * 13 + off)
            f += .05 * abs(noise.noise(d * 3.3 + off * 2))
            q = d * f
            q.x *= 1.12
            q.z *= flat
            v.co = q
        for level, tris in ((0, 900), (1, 160)):
            o = ob.copy()
            o.data = ob.data.copy()
            bpy.context.scene.collection.objects.link(o)
            m = o.modifiers.new('d', 'DECIMATE')
            m.ratio = tris / len(o.data.polygons)
            o = p.apply_all(o)
            o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons))
            # tepede toprak/iğne birikintisi, dipte kir
            col = o.data.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT')
            data = []
            for v in o.data.vertices:
                top = max(0, min(1, (v.normal.z - .72) / .25)) * (.6 + .4 * noise.noise(v.co * 3))
                data += [0, max(0, top * .75), max(0, min(.7, (-v.co.z / flat) * .9)), 1]
            col.data.foreach_set('color', data)
            export.write(f'{MESH}{name}{"_lod1" if level else ""}.bytes', o, colors=True, materials=['Rock'])


if __name__ == '__main__':
    for n in (sys.argv[1:] or ['needles', 'leaves', 'grass', 'bark', 'pines', 'shrubs', 'rocks']):
        globals()[n]()
        print(n, 'tamam', flush=True)
