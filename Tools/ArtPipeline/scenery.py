"""Karargah, yol kenarı ve depo nesneleri. Taban y=0, ölçüler oyundaki çarpışma kutularıyla aynıdır."""
from props import *


def metals(paint, **kw):
    p.forget()
    a = dict(rough=.5, noise=.1, scale=3, wear=.7, edge=.012, dirt=.45, dirt_height=.6, wear_color=(.26, .12, .06), dirt_color=(.25, .17, .1))
    a.update(kw)
    return p.surf('paint', paint, **a)


def container(name, paint, label=None):
    m = metals(paint, wear=.8)
    dark = p.surf('dark', (.05, .05, .05), rough=.6, noise=.2, wear=.4, edge=.005)
    wood = p.surf('floor', (.12, .09, .06), rough=.9, noise=.3)
    o = [box((2.3, 2.45, 5.85), (0, 1.3, 0), m, bevel=0)]
    # oluklu sac
    for s in (-1, 1):
        n = 21
        for i in range(n):
            z = -2.76 + (i + .5) * 5.52 / n
            o.append(box((.05, 2.3, .15), (s * 1.165, 1.3, z), m, bevel=.018, segments=2))
        o += [box((.1, .16, 6), (s * 1.17, .08, 0), m, bevel=.01), box((.1, .1, 6), (s * 1.17, 2.55, 0), m, bevel=.01)]
        for q in (-1, 1):
            o.append(box((.16, 2.6, .16), (s * 1.14, 1.3, q * 2.92), m, bevel=.012))
            for y in (.07, 2.53):
                o.append(box((.18, .14, .2), (s * 1.135, y, q * 2.91), dark, bevel=.012))
    for i in range(12):
        o.append(box((2.2, .03, .24), (0, 2.555, -2.6 + i * .473), m, bevel=.012))
    for i in range(9):
        o.append(box((.13, 2.3, .05), (-.96 + i * .24, 1.3, -2.93), m, bevel=.018))
    for q in (-1, 1):
        o += [box((2.3, .16, .1), (0, .08, q * 2.95), m, bevel=.01), box((2.3, .1, .1), (0, 2.55, q * 2.95), m, bevel=.01)]
        o.append(box((1.06, 2.28, .05), (q * .54, 1.3, 2.95), m, bevel=.012))
        for x in (.2, .82):
            o.append(rod((q * x, .16, 3.0), (q * x, 2.46, 3.0), .02, dark, 10))
            for y in (.3, 1.3, 2.3):
                o.append(box((.09, .05, .05), (q * x, y, 2.99), dark, bevel=.006))
            o.append(box((.3, .035, .02), (q * x + .1, 1.12, 3.03), dark, bevel=.005))
    o.append(box((.02, 2.26, .055), (0, 1.3, 2.952), wood, bevel=.002))
    if label:
        o += [decal(label, (2.3, .46), (s * 1.2, 1.78, .9), 'label', (225, 226, 218), (47, 78, 50), yaw=90 * s, px=(1024, 205)) for s in (-1, 1)]
    finish(name, dict(Body=o), 1024, dict(Body=2600), dict(Body=500), ao_distance=.35)


def barrel(name, paint):
    m = metals(paint, wear=.75, edge=.008, dirt=.4, dirt_height=.3)
    cap = p.surf('cap', (.2, .2, .2), rough=.4, metal=.8)
    prof = [(.0, .02), (.265, .02), (.285, .0), (.295, .0), (.295, .03), (.288, .05), (.288, .32), (.303, .335), (.303, .35), (.288, .365),
            (.288, .635), (.303, .65), (.303, .665), (.288, .68), (.288, .95), (.295, .97), (.295, 1), (.285, 1), (.265, .982), (0, .982)]
    o = [turned(prof, (0, 0, 0), (0, .9, 0), m, 30), rod((.15, .88, .08), (.15, .9, .08), .035, cap, 14), rod((-.16, .88, -.06), (-.16, .9, -.06), .02, cap, 12)]
    finish(name, dict(Body=o), 512, dict(Body=1100), dict(Body=180), ao_distance=.25)


def pallet():
    p.forget()
    w = p.surf('wood', (.9, .8, .68), rough=.9, noise=.25, diffuse=k.PACK + '/brown_planks_04_2k_jpg/brown_planks_04_diff_2k.jpg')
    o = [box((1.5, .022, .13), (0, .138, -.68 + i * .17), w, bevel=.003, segments=1) for i in range(9)]
    o += [box((.1, .09, 1.5), (x, .08, 0), w, bevel=.004, segments=1) for x in (-.7, 0, .7)]
    o += [box((1.5, .022, .12), (0, .022, z), w, bevel=.003, segments=1) for z in (-.68, 0, .68)]
    nail = p.surf('nail', (.15, .13, .12), rough=.5, metal=.7)
    o += [rod((x, .148, -.68 + i * .17), (x, .151, -.68 + i * .17), .008, nail, 6, bevel=0) for x in (-.7, 0, .7) for i in range(9)]
    finish('Pallet', dict(Body=o), 512, dict(Body=700), dict(Body=160), ao_distance=.15)


def crate():
    p.forget()
    w = p.surf('wood', (1, .86, .7), rough=.88, noise=.2, diffuse=k.PACK + '/brown_planks_04_2k_jpg/brown_planks_04_diff_2k.jpg')
    d = p.surf('edge', (.75, .6, .45), rough=.9, noise=.25, diffuse=k.PACK + '/brown_planks_04_2k_jpg/brown_planks_04_diff_2k.jpg')
    st = p.surf('steel', (.18, .17, .16), rough=.5, metal=.7, noise=.2)
    o = [box((.94, .94, .94), (0, .5, 0), w, bevel=.004, segments=1)]
    for a in (-1, 1):
        for b in (-1, 1):
            o += [box((.09, 1, .09), (a * .455, .5, b * .455), d, bevel=.006, segments=1), box((.82, .09, .05), (0, .5 + a * .455, b * .475), d, bevel=.005, segments=1),
                  box((.05, .09, .82), (b * .475, .5 + a * .455, 0), d, bevel=.005, segments=1), box((.12, .04, .12), (a * .45, .5 + .485 * b, .45), st, bevel=.004, segments=1)]
        o.append(box((.05, 1.08, .09), (a * .478, .5, 0), d, pitch=45, bevel=.005, segments=1))
        o.append(box((1.08, .09, .05), (0, .5, a * .478), d, roll=45, bevel=.005, segments=1))
    finish('Crate', dict(Body=o), 512, dict(Body=600), dict(Body=60), ao_distance=.2)


def jersey():
    p.forget()
    c = p.surf('concrete', (.4, .385, .35), rough=.9, noise=.22, scale=5, bump=.4, bump_scale=120, wear=.35, edge=.012, wear_color=(.55, .53, .49), dirt=.6, dirt_height=.4, dirt_color=(.2, .15, .1))
    y = p.surf('yellow', (.6, .4, .03), rough=.7, noise=.2, wear=.7, edge=.01, wear_color=(.4, .38, .35))
    o = [side([(-.33, 0), (-.33, .16), (-.16, .42), (-.1, 1.03), (.1, 1.03), (.16, .42), (.33, .16), (.33, 0)], 2.4, c, bevel=.02)]
    for i in range(6):
        if i % 2:
            o += [box((.36, .16, .006), (-1.0 + i * .4, .86, s * .124), y, pitch=s * -5.6, bevel=0) for s in (-1, 1)]
    o += [box((.3, .1, .7), (x, .05, 0), c, bevel=.01) for x in (-.8, .8)]
    finish('JerseyBarrier', dict(Body=o), 512, dict(Body=400), dict(Body=90), ao_distance=.3)


def hay():
    p.forget()
    m = p.surf('hay', (.46, .33, .13), rough=.95, noise=.5, scale=22, bump=1.2, bump_scale=160, dirt=.35, dirt_height=.35)
    twine = p.surf('twine', (.55, .5, .4), rough=.8)
    r = np.random.default_rng(3)
    o = [turned([(0, .0), (.4, .012), (.6, .0), (.65, .035), (.655, .3), (.645, .5), (.655, .7), (.65, .965), (.6, 1), (.4, .988), (0, 1)], (-.7, .65, 0), (.7, .65, 0), m, 40)]
    for i in range(7):
        x = -.55 + i * .185
        o.append(turned([(.651, 0), (.662, .5), (.651, 1)], (x - .008, .65, 0), (x + .008, .65, 0), twine, 40))
    for i in range(150):
        a, x = r.uniform(0, 6.28), r.uniform(-.68, .68)
        q = (x, .65 + .645 * math.sin(a), .645 * math.cos(a))
        t, l = a + r.normal(0, .5), r.uniform(.04, .1)
        o.append(rod(q, (x + r.normal(0, .06), q[1] + l * math.sin(t), q[2] + l * math.cos(t)), .005, m, 3, bevel=0))
    finish('HayBale', dict(Body=o), 1024, dict(Body=1700), dict(Body=220), ao_distance=.2)


def hose():
    m = metals((.33, .02, .014), wear=.6, dirt=.45, dirt_height=.4)
    d = p.surf('hose', (.035, .035, .037), rough=.7, noise=.25, dirt=.4, dirt_height=.9)
    st = p.surf('steel', (.3, .3, .3), rough=.4, metal=.8, noise=.2)
    o = [box((.1, .12, 2.2), (x, .45, 0), m, bevel=.012) for x in (-.7, .7)] + [box((1.5, .12, .1), (0, .45, z), m, bevel=.012) for z in (-1.05, -.3, .3, 1.05)]
    for s in (-1, 1):
        x = s * .6
        o.append(turned([(.75, 0), (.77, .3), (.77, .7), (.75, 1), (.68, 1), (.68, 0), (.75, 0)], (x - .03, 1.15, 0), (x + .03, 1.15, 0), m, 40))
        o += [rod((x, 1.15, 0), (x, 1.15 + .72 * math.sin(a), .72 * math.cos(a)), .018, m, 8) for a in np.linspace(0, math.tau, 9)[:-1]]
        o.append(rod((x - .05, 1.15, 0), (x + .05, 1.15, 0), .09, st, 18))
        o += [tube([(s * .7, .5, z), (s * .7, 1.15, 0)], .03, m, 8) for z in (-.45, .45)]
        o.append(turned([(.2, 0), (.34, .02), (.36, .15), (.36, .85), (.34, .98), (.2, 1)], (s * .8 - .1, .36, -.2), (s * .8 + .1, .36, -.2), d, 28))
        o.append(turned([(0, 0), (.19, 0), (.2, .5), (.19, 1), (0, 1)], (s * .8 - .08, .36, -.2), (s * .8 + .08, .36, -.2), st, 20))
    for layer, r_ in enumerate((.52, .58)):
        for i in range(12 - layer):
            x = -.5 + (i + layer * .5) * .091
            pts = [(x, 1.15 + r_ * math.sin(a), r_ * math.cos(a)) for a in np.linspace(0, math.tau, 21)]
            o.append(tube(pts, .046, d, 6))
    o.append(tube([(.3, .6, .4), (.32, .35, .8), (.25, .06, 1.2), (.5, .05, 1.5), (.3, .05, 1.8)], .046, d, 8))
    o += [box((.08, .08, .95), (0, .45, 1.5), m, bevel=.01), turned([(.05, 0), (.06, .5), (.05, 1), (.02, 1), (.02, 0), (.05, 0)], (0, .42, 2.0), (0, .48, 2.0), st, 16)]
    finish('HoseReel', dict(Body=o), 1024, dict(Body=4500), dict(Body=800), ao_distance=.3)


def guardrail():
    """4 m boyunda; direk z=0'da, ray z 0..4."""
    m = metals((.42, .43, .43), rough=.42, metal=.75, wear=.35, dirt=.4, dirt_height=.35, noise=.15, wear_color=(.24, .13, .07))
    red = p.surf('red', (.5, .02, .015), rough=.3)
    prof = [(.0, .155), (.035, .135), (.075, .09), (.075, .055), (.02, .018), (.02, -.018), (.075, -.055), (.075, -.09), (.035, -.135), (.0, -.155)]
    prof = prof + [(x - .012, y) for x, y in prof[::-1]]
    rail = p.loft([[U(.06 + x, .62 + y, z) for x, y in prof] for z in np.linspace(-.02, 4.02, 5)], m, bevel=0)
    o = [rail, box((.05, .95, .11), (-.02, .3, 0), m, bevel=.006), box((.09, .22, .11), (.035, .62, 0), m, bevel=.008), box((.02, .06, .06), (.1, .62, .02), red, bevel=.004)]
    o += [rod((.07, .62 + y, .0), (.095, .62 + y, .0), .014, m, 8) for y in (-.0,)]
    finish('Guardrail', dict(Body=o), 512, dict(Body=520), dict(Body=90), ao_distance=.12)


def tower():
    """Karargah gözetleme kulesi."""
    p.forget()
    st = p.surf('steel', (.12, .15, .11), rough=.6, noise=.15, wear=.6, edge=.01, wear_color=(.26, .13, .07))
    sb = p.surf('sand', (.42, .35, .24), rough=.95, noise=.3, scale=14, bump=.6, bump_scale=300, dirt=.3)
    gl = p.surf('glass', (.02, .03, .035), rough=.08, noise=0)
    o = []
    for a in (-1, 1):
        for b in (-1, 1):
            o.append(rod((a * 1.5, 0, b * 1.5), (a * 1.15, 5.2, b * 1.15), .07, st, 10))
            o.append(box((.09, 2.0, .09), (a * 1.25, 6.2, b * 1.25), st, bevel=.01))
        for y0, y1 in ((.2, 1.8), (1.8, 3.4), (3.4, 5.0)):
            f = lambda y: 1.5 - .35 * y / 5.2
            for s in (-1, 1):
                o.append(rod((s * f(y0), y0, a * f(y0)), (-s * f(y1), y1, a * f(y1)), .028, st, 6))
                o.append(rod((a * f(y0), y0, s * f(y0)), (a * f(y1), y1, -s * f(y1)), .028, st, 6))
            o += [rod((-f(y1), y1, a * f(y1)), (f(y1), y1, a * f(y1)), .035, st, 6), rod((a * f(y1), y1, -f(y1)), (a * f(y1), y1, f(y1)), .035, st, 6)]
        for i in range(3):
            for j in range(6):
                w = .46
                o.append(box((w * .98, .17, .26), (-1.15 + j * w + (i % 2) * .1 - .05, 5.4 + i * .16, a * 1.36), sb, bevel=.07, segments=3))
                o.append(box((.26, .17, w * .98), (a * 1.36, 5.4 + i * .16, -1.15 + j * w + (i % 2) * .1 - .05), sb, bevel=.07, segments=3))
    o += [box((3.0, .12, 3.0), (0, 5.22, 0), st, bevel=.02), box((3.4, .1, 3.4), (0, 7.24, 0), st, bevel=.03), box((2.6, .3, 2.6), (0, 7.4, 0), st, bevel=.1)]
    o += [rod((x, 0, 1.75), (x, 5.2, 1.3), .025, st, 6) for x in (-.22, .22)] + [rod((-.22, y, 1.75 - .45 * y / 5.2), (.22, y, 1.75 - .45 * y / 5.2), .016, st, 6) for y in np.arange(.3, 5.2, .32)]
    o += [rod((.9, 7.2, 1.5), (.9, 7.2, 1.75), .16, st, 16, r2=.2), rod((.9, 7.2, 1.74), (.9, 7.2, 1.76), .18, gl, 16)]
    finish('WatchTower', dict(Body=o), 1024, dict(Body=6000), dict(Body=1100), ao_distance=.4)


def sign(name, text, width, height, fg, bg, posts=True, bottom=2.6, border=True):
    p.forget()
    st = p.surf('steel', (.32, .33, .33), rough=.45, metal=.8, noise=.2, wear=.3, dirt=.3, dirt_height=.5)
    back = p.surf('back', (.38, .39, .4), rough=.5, metal=.6, noise=.15)
    y = bottom + height / 2
    o = [box((width, height, .03), (0, y, .02), back, bevel=.006)]
    if posts:
        for x in ((-width * .33, width * .33) if width > 1 else (0,)):
            o += [rod((x, -.3, .08), (x, bottom + height * .95, .08), .045, st, 14), box((.14, .05, .1), (x, bottom + height * .3, .05), st, bevel=.006), box((.14, .05, .1), (x, bottom + height * .75, .05), st, bevel=.006)]
    if border:
        o.append(decal(' ', (width, height), (0, y, .0035), 'rim', fg, fg, yaw=180, px=(64, 64)))
    d = .07 if border else 0
    o.append(decal(text, (width - d * 2, height - d * 2), (0, y, .002), 'face', fg, bg, yaw=180, px=(1024, int(1024 * (height - d * 2) / (width - d * 2))), pad=.12))
    finish(name, dict(Body=o), 1024, dict(Body=500), dict(Body=80), ao_distance=.1)


GREEN, WHITE, NAVY = (12, 92, 54), (238, 239, 236), (16, 48, 108)
JOBS = dict(SignYuva=lambda: sign('SignYuva', 'YUVA 12', 4.5, 1.4, WHITE, GREEN), SignVadi=lambda: sign('SignVadi', 'VADİ 8', 4.5, 1.4, WHITE, GREEN),
            SignViraj=lambda: sign('SignViraj', 'VİRAJ 2', 4.5, 1.4, WHITE, GREEN), SignLimit=lambda: sign('SignLimit', '50', .9, .9, (20, 20, 20), WHITE, bottom=1.9),
            SignBase=lambda: sign('SignBase', 'JANDARMA', 5, 1.4, WHITE, NAVY), SignFacade=lambda: sign('SignFacade', 'JANDARMA', 11, 1.5, WHITE, NAVY, False, 0, False),
            ContainerBlue=lambda: container('ContainerBlue', (.022, .075, .19)), ContainerGreen=lambda: container('ContainerGreen', (.03, .085, .035), 'SVK 116'),
            BarrelRed=lambda: barrel('BarrelRed', (.3, .028, .016)), BarrelBlue=lambda: barrel('BarrelBlue', (.02, .075, .2)),
            Pallet=pallet, Crate=crate, JerseyBarrier=jersey, HayBale=hay, HoseReel=hose, Guardrail=guardrail, WatchTower=tower)

if __name__ == '__main__':
    for n in (sys.argv[1:] or JOBS):
        k.reset()
        JOBS[n]()
        print(n, 'tamam', flush=True)
