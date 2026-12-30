"""Araç modelleri. Tekerlek konumları, tavan ve ölçüler oyundaki çarpışma kutularıyla aynıdır."""
from props import *
from mathutils.bvhtree import BVHTree


class Skin:
    """Gövde yüzeyine cam, kapı çizgisi, şerit ve yazı giydirir."""

    def __init__(self, objs):
        self.trees = []
        V, F = [], []
        for o in objs:
            n = len(V)
            V += [v.co.copy() for v in o.data.vertices]
            F += [tuple(i + n for i in q.vertices) for q in o.data.polygons]
        self.tree = BVHTree.FromPolygons(V, F)

    def _hit(self, a, b, axis, sign):
        # axis 'x': (z,y) düzlemi yandan; 'z': (x,y) düzlemi önden/arkadan; 'y': (x,z) üstten
        far = 6
        o = dict(x=(sign * far, b, a), z=(a, b, sign * far * 2), y=(a, sign * far, b))[axis]
        d = dict(x=(-sign, 0, 0), z=(0, 0, -sign), y=(0, -sign, 0))[axis]
        h = self.tree.ray_cast(U(*o), U(*d), 30)
        n = U(*[-q for q in d])
        self.lean = max(.35, abs(h[1].dot(n))) if h[0] is not None else 1
        return h[0], n

    def wrap(self, outline, mat, axis='x', sign=1, off=.004, thick=.004, cuts=0, uv=False, depth=None):
        bm = bmesh.new()
        f = bm.faces.new([bm.verts.new((a, b, 0)) for a, b in outline])
        if cuts:
            bmesh.ops.triangulate(bm, faces=[f])
            for _ in range(cuts):
                bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > .08], cuts=1, use_grid_fill=True)
                bmesh.ops.triangulate(bm, faces=[q for q in bm.faces if len(q.verts) > 3])
        bm.verts.ensure_lookup_table()
        bm.verts.index_update()
        A = [v.co.x for v in bm.verts]
        B = [v.co.y for v in bm.verts]
        P, leans = [], []
        for a, b in zip(A, B):
            q, n = self._hit(a, b, axis, sign)
            P.append((q, n))
            leans.append(self.lean)
        good = [q for q, n in P if q is not None]
        if not good:
            raise ValueError('yüzey yok')
        mean = sum((q for q in good), Vector()) / len(good)
        lean = sum(leans) / len(leans)
        verts = []
        for (q, n), a, b in zip(P, A, B):
            if q is None or (depth and abs((q - mean).dot(n)) > depth):
                base = U(*dict(x=(0, b, a), z=(a, b, 0), y=(a, 0, b))[axis])
                q = base + n * (mean.dot(n) - base.dot(n))
            verts.append(q + n * off / lean)
        faces = [[v.index for v in q.verts] for q in bm.faces]
        bm.free()
        a0, a1, b0, b1 = min(A), max(A), min(B), max(B)
        nrm = (Vector(verts[faces[0][1]]) - Vector(verts[faces[0][0]])).cross(Vector(verts[faces[0][2]]) - Vector(verts[faces[0][0]]))
        if nrm.dot(P[0][1]) < 0:
            faces = [q[::-1] for q in faces]
        # yazı izleyiciye düz okunur
        flip = dict(x=sign > 0, z=sign > 0, y=False)[axis]
        # Unity ekseninde: +x yüzünden bakınca ileri(z) sola düşer
        flip = {('x', 1): False, ('x', -1): True, ('z', 1): True, ('z', -1): False}.get((axis, sign), False)
        coords = []
        for q in faces:
            for i in q:
                u = (A[i] - a0) / max(a1 - a0, 1e-6)
                coords.append((1 - u if flip else u, (B[i] - b0) / max(b1 - b0, 1e-6)))
        ob = k.mesh_object('wrap', verts, faces, coords, mat, smooth=cuts > 0)
        if thick:
            m = ob.modifiers.new('s', 'SOLIDIFY')
            m.thickness, m.offset = thick, 1
        return ob

    def both(self, outline, mat, **kw):
        return [self.wrap(outline, mat, 'x', s, **kw) for s in (-1, 1)]

    def line(self, pts, mat, axis='x', signs=(-1, 1), w=.007, off=.0012, closed=False):
        out = []
        pts = list(pts) + ([pts[0]] if closed else [])
        for s in signs:
            for (a, b), (c, d) in zip(pts, pts[1:]):
                n = Vector((-(d - b), c - a, 0)).normalized() * w / 2
                t = Vector((c - a, d - b, 0)).normalized() * w / 2
                steps = max(1, int(math.hypot(c - a, d - b) / .35))
                for i in range(steps):
                    p0 = (a + (c - a) * i / steps, b + (d - b) * i / steps)
                    p1 = (a + (c - a) * (i + 1) / steps, b + (d - b) * (i + 1) / steps)
                    out.append(self.wrap([(p0[0] - t.x + n.x, p0[1] - t.y + n.y), (p1[0] + t.x + n.x, p1[1] + t.y + n.y),
                                          (p1[0] + t.x - n.x, p1[1] + t.y - n.y), (p0[0] - t.x - n.x, p0[1] - t.y - n.y)],
                                         mat, axis, s, off=off, thick=0, depth=.08))
        return out

    def text(self, text, center, size, name, fg, bg, axis='x', signs=(-1, 1), px=(1024, 192), off=.0035, cuts=1, **kw):
        im = p.lettering(text, f'{TMP}/{name}.png', fg, bg, px, **kw)
        m = p.surf(name, (1, 1, 1), rough=.45, noise=.04, diffuse=im)
        a, b = center
        w, h = size[0] / 2, size[1] / 2
        return [self.wrap([(a - w, b - h), (a + w, b - h), (a + w, b + h), (a - w, b + h)], m, axis, s, off=off, thick=0, cuts=cuts, depth=.1 if cuts == 1 else .5)
                for s in signs]


def rounded(outline, r=.05, n=4):
    """2B çokgen köşelerini yuvarlar."""
    out = []
    N = len(outline)
    for i in range(N):
        a, b, c = (Vector((*outline[(i + d) % N], 0)) for d in (-1, 0, 1))
        u, v = a - b, c - b
        q = min(r, u.length * .45, v.length * .45)
        s, e = b + u.normalized() * q, b + v.normalized() * q
        for j in range(n + 1):
            t = j / n
            w = s * (1 - t) ** 2 + b * 2 * t * (1 - t) + e * t * t
            out.append((w.x, w.y))
    return out


def shell_body(outline, half, mat, bevel=.05, segments=3, slope=0.0, belt=0.0, nose=0.0, nose_z=99, tail_z=-99, tail=0.0):
    """Yan profil + yukarı doğru daralma + burun/kuyruk daralması."""
    o = side(outline, 2, None, bevel=0)
    o.modifiers.clear()
    bm = bmesh.new()
    bm.from_mesh(o.data)
    # daralma başlangıçlarında bölünür; her yan yüz düzlemsel kalır
    for co, no in ((Vector((0, 0, belt)), Vector((0, 0, 1))), (Vector((0, -nose_z, 0)), Vector((0, 1, 0))), (Vector((0, -tail_z, 0)), Vector((0, 1, 0)))):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, dist=1e-4)
    for v in bm.verts:
        y, z = v.co.z, -v.co.y
        w = half - max(0, y - belt) * slope
        if z > nose_z:
            w -= (z - nose_z) * nose
        if z < tail_z:
            w -= (tail_z - z) * tail
        v.co.x = math.copysign(w, v.co.x)
    bm.to_mesh(o.data)
    bm.free()
    o.data.materials.clear()
    o.data.materials.append(mat)
    if bevel:
        m = o.modifiers.new('b', 'BEVEL')
        m.width, m.segments, m.angle_limit = bevel, segments, math.radians(28)
    w = o.modifiers.new('w', 'WEIGHTED_NORMAL')
    w.keep_sharp = True
    return o


def cut(target, cutters):
    for c in cutters:
        m = target.modifiers.new('c', 'BOOLEAN')
        m.operation, m.solver = 'DIFFERENCE', 'EXACT'
        m.object = c
        # kesim, ağırlıklı normallerden önce gelsin
    names = [m.name for m in target.modifiers if m.type == 'WEIGHTED_NORMAL']
    for n in names:
        target.modifiers.remove(target.modifiers[n])
    o = p.apply_all(target)
    for c in cutters:
        bpy.data.objects.remove(c)
    paint = next(q for q in o.data.materials if q)
    o.data.polygons.foreach_set('material_index', [0] * len(o.data.polygons))
    o.data.materials.clear()
    o.data.materials.append(paint)
    m = o.modifiers.new('w', 'WEIGHTED_NORMAL')
    m.keep_sharp = True
    return o


def solid(objs):
    """Işın testi için gövde parçalarını kalıcılaştırır."""
    return [p.apply_all(o) for o in objs]


def common(paint, **kw):
    p.forget()
    a = dict(rough=.42, noise=.06, scale=3, wear=.5, edge=.006, dirt=.35, dirt_height=.55, rough_noise=.08,
             wear_color=(.3, .29, .27), dirt_color=(.27, .2, .13))
    a.update(kw)
    return dict(
        paint=p.surf('paint', paint, **a),
        dark=p.surf('dark', (.035, .036, .037), rough=.65, noise=.15, bump=.3, bump_scale=500, wear=.35, edge=.004, dirt=.35, dirt_height=.4, dirt_color=(.27, .2, .13)),
        rubber=p.surf('rubber', (.03, .03, .031), rough=.88, noise=.2, dirt=.55, dirt_color=(.25, .19, .13)),
        glass=p.surf('glass', (.018, .024, .028), rough=.06, metal=.0, noise=0, rough_noise=.02, dirt=.0),
        gap=p.surf('gap', (.008, .008, .009), rough=.9, noise=0),
        steel=p.surf('rim', (.42, .42, .41), rough=.45, metal=.6, noise=.2, wear=.4, dirt=.25, dirt_color=(.22, .17, .12)),
        chrome=p.surf('chrome', (.6, .6, .6), rough=.15, metal=1, noise=.05),
        lamp=p.surf('lamp', (.75, .78, .8), rough=.08, metal=.35, noise=0, rough_noise=.02),
        red=p.surf('redlamp', (.42, .012, .01), rough=.15, noise=0, rough_noise=.02),
        amber=p.surf('amber', (.75, .24, .02), rough=.15, noise=0, rough_noise=.02),
        plate=None)


def wheel(m, radius, width, rim_r, lugs=22, spokes=6, bead=True, bolts=8, tread=.022):
    """Merkezi orijinde, dönme ekseni x; iki yüzü de görünür."""
    w = width / 2
    o = [turned([(rim_r, .04), (rim_r + .02, .0), (radius * .86, .0), (radius * .955, .06), (radius - tread, .16), (radius - tread, .84),
                 (radius * .955, .94), (radius * .86, 1), (rim_r + .02, 1), (rim_r, .96), (rim_r, .04)], (-w, 0, 0), (w, 0, 0), m['rubber'], 40)]
    for i in range(lugs):
        a = i * math.tau / lugs
        for s in (-1, 1):
            b = a + (math.pi / lugs if s > 0 else 0)
            q = p.box((w * .86, radius * math.tau / lugs * .56, tread * 1.7), (0, 0, 0), (0, 0, s * 12), m['rubber'], .005, 1)
            q.data.transform(Matrix.Rotation(b, 4, 'X') @ Matrix.Translation((s * w * .47, 0, radius - tread * .75)))
            o.append(q)
    o.append(turned([(rim_r * 1.0, 0), (rim_r * .93, .12), (rim_r * .9, .3), (rim_r * .9, .7), (rim_r * .93, .88), (rim_r, 1)], (-w * .93, 0, 0), (w * .93, 0, 0), m['steel'], 36))
    for s in (-1, 1):
        x = s * w * .55
        o.append(turned([(rim_r * .91, 0), (rim_r * .82, .3), (rim_r * .6, .75), (rim_r * .42, 1), (0, 1)], (x * .8, 0, 0), (x * 1.18, 0, 0), m['steel'], 36))
        o.append(turned([(rim_r * .24, 0), (rim_r * .22, .8), (rim_r * .1, 1), (0, 1)], (x * 1.15, 0, 0), (x * 1.5, 0, 0), m['dark'], 20))
        for i in range(bolts):
            a = i * math.tau / bolts
            o.append(rod((x * 1.14, rim_r * .36 * math.sin(a), rim_r * .36 * math.cos(a)), (x * 1.24, rim_r * .36 * math.sin(a), rim_r * .36 * math.cos(a)), rim_r * .035, m['chrome'], 6))
        for i in range(spokes):
            a = (i + .5) * math.tau / spokes
            o.append(rod((x * 1.02, rim_r * .68 * math.sin(a), rim_r * .68 * math.cos(a)), (x * 1.045, rim_r * .68 * math.sin(a), rim_r * .68 * math.cos(a)), rim_r * .11, m['gap'], 14))
    return o


def arch_cutters(half, z, y, r, deep=.5):
    out = []
    for s in (-1, 1):
        c = rod((s * (half - deep), y, z), (s * (half + .4), y, z), r, None, 36, bevel=0)
        c.modifiers.clear()
        out.append(c)
    return out


def arch_flare(half, z, y, r, m, w=.05, out=.035, a0=-.12, a1=math.pi + .12):
    res = []
    for s in (-1, 1):
        pts = [[U(s * (half + dx), y + (r + dr) * math.sin(t), z + (r + dr) * math.cos(t)) for dx, dr in ((-.03, 0), (out, 0), (out, w * .7), (0, w), (-.03, w))]
               for t in np.linspace(a0, a1, 25)]
        res.append(p.loft(pts, m, bevel=0))
    return res


def mirror_arm(x, y, z, m, size=(.17, .26, .08)):
    out = []
    for s in (-1, 1):
        out.append(tube([(s * x, y - .06, z), (s * (x + .1), y - .02, z + .03), (s * (x + .17), y, z + .03)], .014, m['dark'], 8))
        out.append(box(size, (s * (x + .2), y + .02, z + .03), m['dark'], bevel=.03, segments=3))
        out.append(box((size[0] * .84, size[1] * .84, .004), (s * (x + .2), y + .02, z + .03 - size[2] / 2 - .001), m['lamp'], bevel=.001, segments=1))
    return out


def light_bar(m, width, height=.12, depth=.26):
    """Kırmızı ve mavi lambalar ayrı parçadır; orijin lambanın merkezi."""
    red = p.surf('beacon_red', (.62, .015, .012), rough=.12, noise=0, rough_noise=.02)
    blue = p.surf('beacon_blue', (.012, .06, .7), rough=.12, noise=0, rough_noise=.02)
    return [box((width * .47, height, depth), (0, 0, 0), red, bevel=.03, segments=3)], [box((width * .47, height, depth), (0, 6, 0), blue, bevel=.03, segments=3)]


def armored():
    m = common((.085, .098, .048), rough=.72, wear=.55)
    parts = []
    hull = shell_body([(3.02, 1.02), (3.06, 1.42), (2.9, 1.62), (1.72, 1.86), (1.05, 2.5), (.8, 2.56), (-2.5, 2.56), (-2.72, 2.4), (-2.78, 1.0),
                       (-2.55, .72), (2.6, .74)], 1.24, m['paint'], .03, 2, slope=.13, belt=1.45, nose=.16, nose_z=1.7)
    hull = cut(hull, arch_cutters(1.24, 2.0, .66, .8, .62) + arch_cutters(1.24, -1.75, .66, .8, .62))
    body = solid([hull])
    s = Skin(body)
    parts += body
    # tekerlek yuvası iç yüzü ve V taban
    parts.append(side([(2.9, .8), (2.4, 1.5), (-2.6, 1.5), (-2.7, .8), (-1.2, .48), (1.3, .48)], 1.15, m['dark'], bevel=.02))
    # ön ve yan camlar: zırhlı kalın çerçeve
    for a, b in ((-.98, -.05), (.05, .98)):
        q = [(a, 1.98), (b, 1.98), (b * .97, 2.4), (a * .97, 2.4)]
        parts.append(s.wrap(rounded([(x + (-.05 if x == min(t[0] for t in q) else .05), y + (-.05 if y < 2.1 else .05)) for x, y in q], .05), m['paint'], 'z', 1, off=.0, thick=.04))
        parts.append(s.wrap(rounded(q, .04), m['glass'], 'z', 1, off=.042, thick=.006))
    for z0, z1, y0, y1 in ((.42, 1.02, 1.88, 2.3), (-.62, -.12, 1.92, 2.3), (-1.42, -.92, 1.92, 2.3), (-2.22, -1.72, 1.92, 2.3)):
        q = [(z0, y0), (z1, y0), (z1 - (.18 if z1 > .9 else 0), y1), (z0, y1)]
        c = Vector((sum(a for a, b in q) / 4, sum(b for a, b in q) / 4, 0))
        big = [(c.x + (a - c.x) * 1.0 + math.copysign(.055, a - c.x), b + math.copysign(.055, b - c.y)) for a, b in q]
        parts += s.both(rounded(big, .05), m['paint'], off=0, thick=.035)
        parts += s.both(rounded(q, .04), m['glass'], off=.036, thick=.005)
        if z1 < .5:
            for zz, sx in (((z0 + z1) / 2, 1),):
                for q_ in (-1, 1):
                    parts.append(rod((q_ * 1.2, y0 - .16, zz), (q_ * 1.27, y0 - .16, zz), .06, m['dark'], 20))
                    parts.append(rod((q_ * 1.26, y0 - .16, zz), (q_ * 1.285, y0 - .16, zz), .035, m['gap'], 16))
    # kapılar, menteşeler, basamaklar
    door = [(1.1, 1.18), (1.1, 1.86), (.95, 2.42), (.32, 2.42), (.32, 1.18)]
    parts += s.line(door, m['gap'], closed=True, w=.014)
    for q_ in (-1, 1):
        for y in (1.35, 2.0):
            parts.append(rod((q_ * 1.255 - q_ * max(0, y - 1.45) * .13, y - .08, .33), (q_ * 1.255 - q_ * max(0, y - 1.45) * .13, y + .08, .33), .022, m['dark'], 12))
        parts.append(box((.03, .03, .16), (q_ * 1.265, 1.55, .98), m['dark'], bevel=.008))
        parts.append(box((.3, .05, 1.2), (q_ * 1.2, .72, .45), m['dark'], bevel=.012))
        parts.append(box((.24, .04, .5), (q_ * 1.24, .48, .72), m['dark'], bevel=.01))
        for z in (.5, .94):
            parts.append(tube([(q_ * 1.2, .72, z), (q_ * 1.24, .5, z)], .018, m['dark'], 6))
        # sandıklar, tutamaklar, kürek
        parts.append(box((.24, .36, .82), (q_ * 1.22, 1.0, -.42), m['paint'], bevel=.02))
        parts.append(box((.02, .05, .1), (q_ * 1.35, 1.02, -.42), m['dark'], bevel=.006))
        parts.append(tube([(q_ * 1.14, 2.38, -2.45), (q_ * 1.22, 2.42, -2.4), (q_ * 1.22, 2.42, .2), (q_ * 1.14, 2.38, .25)], .018, m['dark'], 8))
        parts.append(box((.1, .16, .34), (q_ * 1.29, 1.5, 1.42), m['dark'], bevel=.02))
    parts += arch_flare(1.2, 2.0, .66, .8, m['dark'], .07, .07) + arch_flare(1.2, -1.75, .66, .8, m['dark'], .07, .07)
    # ön: tampon, vinç, farlar, ızgara, kanca
    parts.append(box((2.4, .32, .2), (0, .92, 3.06), m['dark'], bevel=.03))
    parts.append(box((1.0, .26, .24), (0, .72, 3.0), m['paint'], pitch=20, bevel=.03))
    parts.append(rod((-.32, .92, 3.2), (.32, .92, 3.2), .08, m['steel'], 24))
    for i in range(7):
        parts.append(box((1.24, .022, .05), (0, 1.14 + i * .046, 3.05), m['gap'], bevel=.005))
    for q_ in (-1, 1):
        parts.append(box((.36, .27, .07), (q_ * .82, 1.28, 3.045), m['dark'], bevel=.025, segments=3))
        parts.append(rod((q_ * .9, 1.29, 3.06), (q_ * .9, 1.29, 3.1), .088, m['chrome'], 28))
        parts.append(rod((q_ * .9, 1.29, 3.095), (q_ * .9, 1.29, 3.105), .078, m['lamp'], 28))
        parts.append(rod((q_ * .72, 1.29, 3.06), (q_ * .72, 1.29, 3.1), .05, m['amber'], 20))
        parts.append(turned([(.055, 0), (.055, 1), (.03, 1), (.03, 0), (.055, 0)], (q_ * .75 - .03, .74, 3.2), (q_ * .75 + .03, .74, 3.2), m['steel'], 20))
        for i in range(4):
            parts.append(tube([(q_ * .98 - i * q_ * .11, 1.13, 3.12), (q_ * .98 - i * q_ * .11, 1.45, 3.12)], .009, m['dark'], 6))
        parts.append(box((.16, .3, .05), (q_ * 1.06, 1.32, -2.8), m['dark'], bevel=.015))
        parts.append(box((.12, .12, .02), (q_ * 1.06, 1.39, -2.83), m['red'], bevel=.006))
        parts.append(box((.12, .07, .02), (q_ * 1.06, 1.27, -2.83), m['amber'], bevel=.006))
    parts.append(s.wrap([(-.7, 1.71), (.7, 1.71), (.62, 1.82), (-.62, 1.82)], m['dark'], 'z', 1, off=.002, thick=.01))
    parts += mirror_arm(1.12, 2.0, 1.3, m)
    parts += [tube([(q_ * .5, 1.99, 1.72), (q_ * .32, 2.2, 1.53)], .008, m['gap'], 5) for q_ in (-1, 1)]
    # arka kapı, stepne, merdiven
    parts += s.line([(-.72, 1.02), (-.72, 2.28), (.72, 2.28), (.72, 1.02)], m['gap'], 'z', (-1,), closed=True, w=.014)
    parts.append(s.wrap(rounded([(-.32, 1.86), (.32, 1.86), (.32, 2.14), (-.32, 2.14)], .04), m['glass'], 'z', -1, off=.01, thick=.01))
    parts.append(box((1.5, .05, .32), (0, .72, -2.86), m['dark'], bevel=.012))
    parts.append(box((2.4, .24, .14), (0, .92, -2.8), m['dark'], bevel=.02))
    for y in (1.2, 1.6, 2.05):
        parts.append(box((.05, .1, .06), (.74, y, -2.78), m['dark'], bevel=.01))
    # tavan: uzaktan kumandalı kule, kapaklar, antenler, sis havanları
    parts.append(turned([(.55, 0), (.55, .4), (.5, .6), (.5, 1), (0, 1)], (0, 2.54, -.95), (0, 2.68, -.95), m['paint'], 32))
    parts.append(box((.34, .3, .5), (0, 2.82, -.95), m['paint'], bevel=.03))
    parts.append(box((.2, .2, .34), (.3, 2.84, -.86), m['dark'], bevel=.02))
    parts.append(rod((.3, 2.88, -.7), (.3, 2.88, -.685), .055, m['lamp'], 20))
    parts.append(box((.16, .16, .62), (-.02, 2.95, -.72), m['dark'], bevel=.015))
    parts.append(rod((-.02, 2.95, -.45), (-.02, 2.95, .52), .024, m['steel'], 14))
    parts.append(rod((-.02, 2.95, .5), (-.02, 2.95, .6), .034, m['dark'], 14))
    parts.append(box((.2, .2, .28), (-.27, 2.86, -.9), m['paint'], bevel=.02))
    for x, z in ((.55, -2.0), (-.55, -2.0), (0, .35)):
        parts.append(turned([(.3, 0), (.3, .7), (.27, 1), (0, 1)], (x, 2.55, z), (x, 2.6, z), m['paint'], 26))
        parts.append(box((.12, .03, .03), (x, 2.62, z), m['dark'], bevel=.008))
    for x in (-.95, .9):
        parts.append(rod((x, 2.5, -2.4), (x, 2.64, -2.4), .03, m['dark'], 10))
        parts.append(rod((x, 2.64, -2.4), (x + .03, 4.0, -2.62), .008, m['dark'], 6, r2=.004))
    for q_ in (-1, 1):
        for i in range(3):
            parts.append(rod((q_ * (.72 + i * .12), 2.6, .92), (q_ * (.76 + i * .125), 2.74, 1.04), .036, m['dark'], 14))
    parts.append(box((1.5, .05, .34), (0, 2.585, .55), m['dark'], bevel=.012))
    wht, grn = (232, 234, 230), (81, 88, 62)
    parts += s.text('JANDARMA', (-1.0, 1.62), (1.7, .26), 'ej_j', wht, grn, px=(1024, 156), pad=.06)
    parts += s.text('JANDARMA', (0, 1.36), (1.1, .17), 'ej_b', wht, grn, 'z', (-1,), px=(1024, 158), pad=.06)
    parts += s.text('156', (.7, 1.42), (.42, .2), 'ej_n', wht, grn, px=(256, 122), pad=.06)
    parts += s.text('JANDARMA', (0, 1.55), (.0 + .9, .1), 'ej_f', wht, grn, 'z', (1,), px=(1024, 114), pad=.06)
    r, b = light_bar(m, 1.4)
    finish('Armored', dict(Body=parts, Wheel=wheel(m, .62, .44, .32, 20), BeaconRed=r, BeaconBlue=b), 2048,
           dict(Body=30000, Wheel=3200, BeaconRed=140, BeaconBlue=140), dict(Body=7000, Wheel=600), pivots=dict(BeaconBlue=(0, 6, 0)), ao_distance=.4)


def patrol_van():
    m = common((.018, .062, .24), rough=.28, wear=.15, dirt=.18, dirt_height=.5)
    white = p.surf('white', (.72, .73, .72), rough=.3, noise=.04, dirt=.15)
    parts = []
    out = [(2.02, .42), (2.1, .62), (2.08, .86), (1.98, 1.02), (1.6, 1.12), (1.2, 1.2), (.62, 1.72), (.35, 1.86), (0, 1.91), (-1.7, 1.93), (-2.05, 1.86),
           (-2.18, 1.4), (-2.22, .9), (-2.22, .45), (-2.05, .32), (1.9, .3)]
    hull = shell_body(rounded(out, .1, 3), .91, m['paint'], .055, 3, slope=.17, belt=1.12, nose=.13, nose_z=1.35, tail=.05, tail_z=-1.8)
    hull = cut(hull, arch_cutters(.91, 1.25, .36, .43, .34) + arch_cutters(.91, -1.55, .36, .43, .34))
    body = solid([hull])
    s = Skin(body)
    parts += body
    parts.append(box((1.25, .5, 3.9), (0, .5, -.1), m['dark'], bevel=.02))
    parts.append(s.wrap(rounded([(-.78, 1.24), (.78, 1.24), (.68, 1.72), (-.68, 1.72)], .08), m['glass'], 'z', 1, off=.003, thick=.004, cuts=2))
    parts += s.both(rounded([(.98, 1.2), (.52, 1.68), (.18, 1.76), (.18, 1.2)], .06), m['glass'], off=.003, thick=.003, cuts=1)
    parts += s.both(rounded([(.1, 1.2), (.1, 1.76), (-.86, 1.78), (-.86, 1.2)], .06), m['glass'], off=.003, thick=.003, cuts=1)
    parts += s.both(rounded([(-.98, 1.2), (-.98, 1.78), (-1.86, 1.76), (-1.92, 1.22)], .07), m['glass'], off=.003, thick=.003, cuts=1)
    parts.append(s.wrap(rounded([(-.68, 1.28), (.68, 1.28), (.62, 1.74), (-.62, 1.74)], .08), m['glass'], 'z', -1, off=.004, thick=.004, cuts=1))
    parts += s.line([(1.05, 1.14), (.92, .5)], m['gap'])
    parts += s.line([(.14, 1.78), (.14, .42)], m['gap']) + s.line([(-.92, 1.8), (-.92, .42)], m['gap'])
    parts += s.line([(.9, .42), (-.98, .42)], m['gap']) + s.line([(-.95, 1.13), (-2.1, 1.13)], m['gap'], w=.012)
    parts += s.line([(-.78, .72), (-.78, 1.82), (.78, 1.82), (.78, .72)], m['gap'], 'z', (-1,), closed=True)
    parts += s.line([(0, .72), (0, 1.26)], m['gap'], 'z', (-1,))
    parts += s.line([(-.72, 1.03), (.72, 1.03)], m['gap'], 'z', (1,))
    # şeritler ve yazılar
    parts += s.both([(1.5, 1.0), (-2.1, 1.0), (-2.1, 1.09), (1.42, 1.09)], white, off=.0024, thick=0, cuts=2)
    redm = p.surf('stripe', (.55, .02, .015), rough=.3, noise=.03)
    parts += s.both([(1.56, .93), (-2.12, .93), (-2.12, .985), (1.52, .985)], redm, off=.0024, thick=0, cuts=2)
    blue = (36, 69, 134)
    parts += s.text('JANDARMA', (-.42, .78), (1.5, .22), 'van_j', (240, 241, 240), blue, px=(1024, 150), pad=.06)
    parts += s.text('112 ACİL', (-.4, .56), (.75, .13), 'van_a', (240, 241, 240), blue, px=(768, 133), pad=.06)
    parts += s.text('JANDARMA', (0, .98), (1.0, .15), 'van_b', (240, 241, 240), blue, 'z', (-1,), px=(1024, 154), pad=.06)
    # tamponlar, ızgara, farlar, plakalar
    parts.append(box((1.7, .24, .2), (0, .48, 2.04), m['dark'], bevel=.05, segments=3))
    parts.append(box((1.78, .26, .16), (0, .48, -2.2), m['dark'], bevel=.05, segments=3))
    parts.append(box((.86, .2, .05), (0, .78, 2.09), m['dark'], bevel=.02))
    for i in range(4):
        parts.append(box((.8, .012, .02), (0, .71 + i * .045, 2.12), m['chrome'], bevel=.003, segments=1))
    for q_ in (-1, 1):
        parts.append(s.wrap(rounded([(q_ * .46, .74), (q_ * .8, .78), (q_ * .8, .98), (q_ * .5, .93)][::q_], .05), m['dark'], 'z', 1, off=.0, thick=.02, cuts=2))
        parts.append(s.wrap(rounded([(q_ * .48, .755), (q_ * .78, .795), (q_ * .78, .965), (q_ * .52, .915)][::q_], .045), m['lamp'], 'z', 1, off=.021, thick=.006, cuts=2))
        parts.append(rod((q_ * .62, .47, 2.13), (q_ * .62, .47, 2.15), .055, m['lamp'], 20))
        parts.append(s.wrap(rounded([(q_ * .8, .92), (q_ * .88, .92), (q_ * .82, 1.5), (q_ * .74, 1.5)][::q_], .03), m['red'], 'z', -1, off=.0, thick=.02, cuts=2))
        parts.append(box((.018, .03, .16), (q_ * .915, 1.02, .32), m['dark'], bevel=.008))
        parts.append(box((.018, .03, .16), (q_ * .915, 1.02, -.72), m['dark'], bevel=.008))
        parts.append(box((.07, .1, 1.9), (q_ * .87, .33, -.15), m['dark'], bevel=.02))
        parts.append(tube([(q_ * .66, 1.92, .1), (q_ * .67, 1.99, -.05), (q_ * .67, 1.99, -1.6), (q_ * .66, 1.93, -1.75)], .016, m['dark'], 8))
    parts += mirror_arm(.8, 1.24, .82, m, (.15, .18, .09))
    parts += arch_flare(.885, 1.25, .36, .43, m['dark'], .045, .03) + arch_flare(.885, -1.55, .36, .43, m['dark'], .045, .03)
    for z, sg in ((2.15, 1), (-2.29, -1)):
        parts += [decal('JA 112 156', (.5, .11), (0, .5, z), 'van_plate', (15, 15, 15), (235, 235, 230), yaw=0 if sg > 0 else 180, px=(512, 112))]
    parts.append(box((1.24, .05, .3), (0, 2.02, -.1), m['dark'], bevel=.015))
    parts.append(tube([(-.35, 1.23, 1.2), (.1, 1.31, 1.1)], .008, m['gap'], 5))
    parts.append(tube([(.25, 1.23, 1.2), (.62, 1.31, 1.08)], .008, m['gap'], 5))
    r, b = light_bar(m, 1.2, .12, .26)
    finish('PatrolVan', dict(Body=parts, Wheel=wheel(m, .36, .22, .205, 30, 5, bolts=5, tread=.012), BeaconRed=r, BeaconBlue=b), 2048,
           dict(Body=20000, Wheel=2400, BeaconRed=140, BeaconBlue=140), dict(Body=5000, Wheel=500), pivots=dict(BeaconBlue=(0, 6, 0)), ao_distance=.3)


def pickup():
    m = common((.62, .61, .58), rough=.38, wear=.55, dirt=.5, dirt_height=.95)
    parts = []
    cab = shell_body(rounded([(2.35, .82), (2.4, 1.05), (2.36, 1.38), (2.2, 1.46), (1.1, 1.54), (.98, 1.6), (.42, 2.12), (.2, 2.2), (-.55, 2.2), (-.68, 2.12), (-.76, 1.5), (-.76, .8), (-.6, .72), (2.2, .72)], .07, 3),
                     .98, m['paint'], .045, 3, slope=.2, belt=1.5, nose=.1, nose_z=1.4)
    cab = cut(cab, arch_cutters(.98, 1.55, .6, .64, .42))
    bed = shell_body(rounded([(-.82, .8), (-.82, 1.5), (-2.62, 1.5), (-2.66, .8)], .03, 2), .98, m['paint'], .025, 2)
    bed = cut(bed, [box((1.72, 1.2, 1.7), (0, 1.66, -1.72), None, bevel=0)] + arch_cutters(.98, -1.65, .6, .64, .2))
    body = solid([cab, bed])
    s = Skin(body)
    parts += body
    parts.append(box((1.0, .34, 4.8), (0, .72, -.12), m['dark'], bevel=.03))
    parts.append(box((1.7, .04, 1.72), (0, 1.075, -1.72), m['dark'], bevel=.005))
    for i in range(9):
        parts.append(box((.05, .02, 1.7), (-.72 + i * .18, 1.1, -1.72), m['dark'], bevel=.006, segments=1))
    parts.append(s.wrap(rounded([(-.8, 1.63), (.8, 1.63), (.7, 2.07), (-.7, 2.07)], .07), m['glass'], 'z', 1, off=.003, thick=.004, cuts=2))
    parts += s.both(rounded([(.82, 1.6), (.38, 2.06), (.12, 2.1), (.12, 1.6)], .05), m['glass'], off=.003, thick=.003)
    parts += s.both(rounded([(.04, 1.6), (.04, 2.1), (-.56, 2.1), (-.62, 1.6)], .05), m['glass'], off=.003, thick=.003)
    parts += s.line([(.95, 1.55), (.86, .92), (.08, .84), (.08, 2.12)], m['gap']) + s.line([(.08, .84), (-.66, .84), (-.66, 1.5)], m['gap'])
    parts += s.line([(-.8, 1.44), (.8, 1.44)], m['gap'], 'z', (1,)) + s.line([(2.15, 1.36), (1.0, 1.47)], m['gap'])
    parts += s.line([(-.92, .86), (-.92, 1.46)], m['gap'], 'z', (-1,)) + s.line([(.92, .86), (.92, 1.46)], m['gap'], 'z', (-1,))
    parts.append(box((1.96, .26, .2), (0, .82, 2.42), m['dark'], bevel=.04, segments=3))
    parts.append(tube([(-.78, .82, 2.52), (-.78, 1.28, 2.56), (-.6, 1.36, 2.56), (.6, 1.36, 2.56), (.78, 1.28, 2.56), (.78, .82, 2.52)], .032, m['dark'], 10))
    parts.append(tube([(-.78, 1.08, 2.56), (.78, 1.08, 2.56)], .024, m['dark'], 10))
    parts.append(box((1.0, .28, .05), (0, 1.2, 2.385), m['gap'], bevel=.02))
    for i in range(5):
        parts.append(box((.98, .02, .03), (0, 1.1 + i * .05, 2.41), m['dark'], bevel=.004, segments=1))
    for q_ in (-1, 1):
        parts.append(box((.3, .2, .08), (q_ * .7, 1.21, 2.36), m['dark'], bevel=.02))
        parts.append(box((.26, .16, .03), (q_ * .7, 1.21, 2.405), m['lamp'], bevel=.012, segments=3))
        parts.append(box((.05, .16, .05), (q_ * .88, 1.21, 2.36), m['amber'], bevel=.01))
        parts.append(box((.1, .34, .03), (q_ * .9, 1.2, -2.665), m['red'], bevel=.01))
        parts.append(box((.02, .035, .16), (q_ * .985, 1.42, .28), m['dark'], bevel=.008))
        parts.append(box((.02, .035, .16), (q_ * .985, 1.42, -.42), m['dark'], bevel=.008))
        parts.append(box((.2, .05, 1.5), (q_ * .98, .62, .06), m['dark'], bevel=.015))
        parts.append(tube([(q_ * .84, 1.5, -.92), (q_ * .8, 2.0, -.98), (q_ * .7, 2.24, -1.0), (0, 2.26, -1.0)], .034, m['dark'], 10))
        parts.append(tube([(q_ * .84, 1.5, -1.9), (q_ * .8, 1.98, -1.05)], .026, m['dark'], 8))
        parts.append(rod((q_ * .42, 2.34, -.98), (q_ * .42, 2.34, -.9), .08, m['chrome'], 20))
        parts.append(rod((q_ * .42, 2.34, -.905), (q_ * .42, 2.34, -.895), .07, m['lamp'], 20))
    parts += mirror_arm(.9, 1.66, .74, m, (.17, .2, .09))
    parts += arch_flare(.955, 1.55, .6, .64, m['dark'], .07, .06) + arch_flare(.955, -1.65, .6, .64, m['dark'], .07, .06)
    parts.append(box((1.9, .16, .14), (0, .78, -2.7), m['dark'], bevel=.03))
    parts += [tube([(-.4, 1.62, .98), (.1, 1.7, .9)], .009, m['gap'], 5), tube([(.25, 1.62, .98), (.7, 1.7, .9)], .009, m['gap'], 5)]
    # yük: bidon, sandık, yedek lastik
    crate = p.surf('crate', (.9, .75, .55), rough=.85, noise=.2, diffuse=k.PACK + '/brown_planks_04_2k_jpg/brown_planks_04_diff_2k.jpg')
    parts.append(box((.66, .34, .44), (-.42, 1.27, -1.2), crate, bevel=.01))
    for x in (.36, .62):
        parts.append(box((.2, .44, .34), (x, 1.32, -1.15), m['dark'], bevel=.04, segments=3))
    for w_ in wheel(m, .5, .28, .24, 16, bolts=6):
        w_.data.transform(Matrix.Translation(U(.2, 1.24, -2.05)) @ Matrix.Rotation(math.pi / 2, 4, 'Y'))
        parts.append(w_)
    finish('Pickup', dict(Body=parts, Wheel=wheel(m, .55, .34, .26, 18, bolts=6, tread=.026)), 2048, dict(Body=20000, Wheel=3000), dict(Body=5000, Wheel=600), ao_distance=.35)


def helicopter():
    m = common((.052, .058, .062), rough=.62, wear=.2, dirt=.12, dirt_height=.0)
    m['paint'] = p.surf('paintheli', (.052, .058, .062), rough=.6, noise=.08, scale=2.5, wear=.25, edge=.006, dirt=.1)
    yellow = p.surf('yellow', (.75, .47, .02), rough=.45, noise=.06)
    parts = []

    def ring(z, w, y0, y1, e=3.2, n=36, top=None):
        cy, h = (y0 + y1) / 2, (y1 - y0) / 2
        out = []
        for t in np.linspace(0, math.tau, n + 1)[:-1]:
            c, s_ = math.cos(t), math.sin(t)
            q = 2 / (top if top and s_ > 0 else e)
            out.append(U(w * math.copysign(abs(c) ** q, c), cy + h * math.copysign(abs(s_) ** q, s_), z))
        return out
    fus = p.loft([ring(z, w, a, b, e) for z, w, a, b, e in (
        (3.92, .06, 1.12, 1.26, 2), (3.86, .3, .96, 1.42, 2.1), (3.68, .56, .84, 1.6, 2.3), (3.35, .82, .76, 1.78, 2.6), (2.95, .98, .72, 1.98, 2.9), (2.55, 1.07, .7, 2.32, 3.2),
        (2.1, 1.13, .7, 2.58, 3.6), (1.6, 1.17, .7, 2.7, 4.2), (.8, 1.19, .7, 2.74, 4.6), (-.6, 1.19, .7, 2.74, 4.6), (-1.8, 1.17, .72, 2.74, 4.4), (-2.6, 1.0, .9, 2.74, 3.8),
        (-3.3, .74, 1.3, 2.72, 3.2), (-4.2, .5, 1.68, 2.66, 2.8), (-5.4, .38, 1.92, 2.6, 2.6), (-6.6, .3, 2.05, 2.56, 2.5), (-7.3, .24, 2.12, 2.62, 2.4))], m['paint'])
    dog = p.loft([ring(z, w, a, b, e) for z, w, a, b, e in (
        (1.35, .3, 2.6, 2.72, 2.5), (1.0, .62, 2.55, 2.95, 2.8), (.5, .74, 2.5, 3.12, 3), (-.4, .8, 2.5, 3.18, 3), (-1.3, .78, 2.5, 3.12, 3), (-2.2, .6, 2.5, 2.98, 2.8), (-3.2, .34, 2.4, 2.86, 2.5), (-4.1, .14, 2.4, 2.7, 2.3))], m['paint'])
    fin = side([(-7.1, 2.2), (-6.7, 2.62), (-7.55, 4.1), (-8.2, 4.1), (-7.95, 3.0), (-7.75, 2.2)], .16, m['paint'], bevel=.06, segments=3)
    body = solid([fus, dog, fin])
    s = Skin(body)
    parts += body
    for q_ in (-1, 1):
        parts.append(turned([(.2, 0), (.3, .06), (.33, .2), (.33, .7), (.27, .9), (.2, 1), (.16, 1), (.14, .8)], (q_ * .82, 2.86, .75), (q_ * .86, 2.84, -1.75), m['paint'], 30))
        parts.append(rod((q_ * .82, 2.86, .74), (q_ * .82, 2.86, .7), .23, m['gap'], 24))
        parts.append(rod((q_ * .86, 2.84, -1.74), (q_ * .92, 2.82, -2.1), .15, m['dark'], 20, r2=.17))
        # sabitleyici kanat
        parts.append(p.prism([(6.75, 0), (6.8, .05), (7.35, .035), (7.45, 0), (7.35, -.03), (6.8, -.04)], 2.0, U(q_ * 1.1, 2.4, 0), mat=m['paint'], bevel=.01))
    # kokpit camları
    parts.append(s.wrap(rounded([(-.8, 1.74), (-.05, 1.8), (-.05, 2.38), (-.72, 2.32)], .07), m['glass'], 'z', 1, off=.006, thick=.006, cuts=3))
    parts.append(s.wrap(rounded([(.05, 1.8), (.8, 1.74), (.72, 2.32), (.05, 2.38)], .07), m['glass'], 'z', 1, off=.006, thick=.006, cuts=3))
    parts += s.both(rounded([(2.92, 1.52), (2.86, 1.92), (2.3, 2.38), (1.86, 2.42), (1.86, 1.52)], .07), m['glass'], off=.006, thick=.006, cuts=2)
    for q_ in (-1, 1):
        parts.append(s.wrap(rounded([(q_ * .2, 1.06), (q_ * .56, 1.1), (q_ * .56, 1.42), (q_ * .24, 1.4)][::q_], .05), m['glass'], 'z', 1, off=.004, thick=.006, cuts=2))
    parts += s.both(rounded([(1.45, 1.62), (1.45, 2.3), (.98, 2.3), (.98, 1.62)], .07), m['glass'], off=.004, thick=.006)
    # açık yan kapı: karanlık kabin boşluğu ve çerçeve
    cab = [(.72, .86), (.72, 2.36), (-1.02, 2.36), (-1.02, .86)]
    parts += s.both(rounded([(a + math.copysign(.05, a + .15), b + math.copysign(.05, b - 1.6)) for a, b in cab], .08), m['dark'], off=.0, thick=.02)
    parts += s.both(rounded(cab, .06), m['gap'], off=.021, thick=.002)
    parts += [box((.02, .06, 3.1), (q_ * 1.21, 2.42, -1.0), m['dark'], bevel=.008) for q_ in (-1, 1)]
    door = s.both(rounded([(-1.1, .9), (-1.1, 2.34), (-2.5, 2.3), (-2.5, 1.02)], .08), m['paint'], off=.03, thick=.05, cuts=1)
    parts += door
    sd = [p.apply_all(o.copy()) if False else o for o in door]
    for z0 in (-1.28, -1.92):
        parts += [box((.02, .56, .48), (q_ * 1.262 - q_ * max(0, -1.6 - z0) * .16, 1.86, z0 - .1), m['glass'], bevel=.02, yaw=q_ * -(6 if z0 < -1.5 else 0)) for q_ in (-1, 1)]
    for a in ([(1.78, .82), (1.78, 2.5), (2.6, 2.3)], [(1.55, .8), (1.55, 2.5)], [(-2.7, .95), (-2.7, 2.6)], [(-4.6, 1.75), (-4.6, 2.62)], [(-6.3, 2.05), (-6.3, 2.55)]):
        parts += s.line(a, m['gap'], w=.012)
    parts += s.both([(1.5, 1.42), (.8, 1.42), (.8, 1.52), (1.5, 1.52)], yellow, off=.003, thick=0)
    parts += s.both([(-2.55, 1.36), (-4.9, 1.98), (-4.9, 2.08), (-2.55, 1.5)], yellow, off=.003, thick=0, cuts=2)
    grey = (62, 66, 68)
    parts += s.text('JANDARMA', (-4.0, 2.32), (1.7, .26), 'heli_j', (238, 239, 236), grey, px=(1024, 156), pad=.05, off=.012, cuts=3)
    # iniş takımı
    for q_ in (-1, 1):
        parts.append(rod((q_ * 1.05, 1.3, 1.25), (q_ * 1.3, .42, 1.55), .07, m['paint'], 16))
        parts.append(rod((q_ * 1.05, .95, .4), (q_ * 1.28, .42, 1.5), .06, m['paint'], 14))
        for w_ in wheel(m, .35, .24, .17, 1, bolts=6, tread=.006):
            w_.data.transform(Matrix.Translation(U(q_ * 1.42, .35, 1.55)))
            parts.append(w_)
        parts.append(rod((q_ * .3, 3.0, 1.0), (q_ * .3, 3.0, 1.02), .12, m['gap'], 18))
        parts.append(tube([(q_ * .16, 1.22, 3.9), (q_ * .16, 1.2, 4.35)], .014, m['steel'], 8))
        parts.append(box((.24, .05, .5), (q_ * 1.32, .72, 1.0), m['dark'], bevel=.015))
    parts.append(rod((0, 2.1, -6.6), (0, .42, -7.0), .06, m['paint'], 14))
    for w_ in wheel(m, .24, .16, .12, 1, bolts=5, tread=.005):
        w_.data.transform(Matrix.Translation(U(.12, .3, -7.02)))
        parts.append(w_)
    parts.append(turned([(.32, 0), (.24, .3), (.2, 1)], (0, 3.12, -.4), (0, 3.42, -.4), m['dark'], 24))
    parts.append(rod((0, 2.72, -4.6), (0, 3.2, -4.75), .01, m['dark'], 6))
    parts.append(box((.03, .22, .5), (0, .62, -1.2), m['dark'], bevel=.01))
    parts.append(rod((0, .66, 2.4), (0, .56, 2.4), .16, m['lamp'], 20))
    # rotorlar (ayrı parça, orijinde)
    rot = [turned([(.2, 0), (.24, .3), (.3, .5), (.3, .75), (.16, .85), (.12, 1), (0, 1)], (0, -.2, 0), (0, .24, 0), m['dark'], 24)]
    for i in range(4):
        q = [rod((0, .03, .2), (0, .05, .95), .06, m['steel'], 14), box((.18, .1, .3), (0, .05, .95), m['dark'], bevel=.02),
             tube([(.12, -.15, .12), (.2, .02, .8)], .018, m['steel'], 6)]
        secs = []
        for z, c, dy in ((1.0, .26, .05), (1.5, .5, .055), (3.5, .53, .03), (5.9, .53, -.05), (6.5, .3, -.08)):
            secs.append([U(-c * .28, dy, z), U(-c * .12, dy + .024, z), U(c * .3, dy + .02, z), U(c * .72, dy, z), U(c * .3, dy - .008, z), U(-c * .12, dy - .014, z)])
        q.append(p.loft(secs, m['dark']))
        secs = [[a + Vector((0, 0, 0)) for a in [U(-c * .29, dy, z), U(-c * .12, dy + .026, z), U(c * .3, dy + .022, z), U(c * .73, dy, z), U(c * .3, dy - .01, z), U(-c * .12, dy - .016, z)]]
                for z, c, dy in ((5.85, .53, -.048), (6.15, .43, -.06))]
        q.append(p.loft(secs, yellow))
        for o in q:
            o.data.transform(Matrix.Rotation(i * math.pi / 2, 4, 'Z'))
        rot += q
    tail = [rod((-.1, 0, 0), (.12, 0, 0), .1, m['dark'], 18)]
    for i in range(4):
        q = [p.loft([[U(dx, z_, w_ * a) for dx, a in ((.0, -.5), (.018, -.1), (0, .5), (-.018, -.1))] for z_, w_ in ((.1, .1), (.35, .22), (1.55, .22), (1.6, .12))], m['dark']),
             p.loft([[U(dx, z_, w_ * a) for dx, a in ((.0, -.52), (.02, -.1), (0, .52), (-.02, -.1))] for z_, w_ in ((1.25, .222), (1.4, .222))], yellow)]
        for o in q:
            o.data.transform(Matrix.Rotation(i * math.pi / 2, 4, 'X'))
        tail += q
    for o in rot:
        o.data.transform(Matrix.Translation(U(0, 20, 0)))
    for o in tail:
        o.data.transform(Matrix.Translation(U(0, 30, 0)))
    finish('Helicopter', dict(Body=parts, MainRotor=rot, TailRotor=tail), 2048, dict(Body=26000, MainRotor=3000, TailRotor=700), dict(Body=6000),
           pivots=dict(MainRotor=(0, 20, 0), TailRotor=(0, 30, 0)), ao_distance=.5)


ALL = dict(Armored=armored, PatrolVan=patrol_van, Pickup=pickup, Helicopter=helicopter)
if __name__ == '__main__':
    for n in (sys.argv[1:] or ALL):
        k.reset()
        ALL[n]()
