"""Oyun içi silah modelleri (yalnızca görsel mesh). Kök: tabanca kabzası, +Z namlu."""
from props import *


def mats():
    p.forget()
    return dict(
        steel=p.surf('steel', (.075, .078, .082), rough=.42, metal=.85, noise=.12, scale=60, wear=.9, edge=.0012, wear_color=(.36, .36, .37), rough_noise=.14),
        park=p.surf('park', (.085, .087, .088), rough=.58, metal=.6, noise=.14, scale=90, wear=.8, edge=.001, wear_color=(.32, .32, .33)),
        poly=p.surf('poly', (.04, .041, .043), rough=.62, noise=.12, scale=120, bump=.35, bump_scale=2200, wear=.3, edge=.001, wear_color=(.1, .1, .1)),
        olive=p.surf('olive', (.105, .118, .052), rough=.6, noise=.16, scale=60, bump=.3, bump_scale=1800, wear=.45, edge=.0014, wear_color=(.2, .21, .12), dirt=.12),
        wood=p.surf('wood', (.85, .5, .3), rough=.45, noise=.2, scale=35, diffuse=k.PACK + '/Wood027_2K-JPG/Wood027_2K_Color.jpg', gain=2.4, wear=.6, edge=.0016, wear_color=(.42, .25, .12)),
        lens=p.surf('lens', (.05, .015, .03), rough=.05, metal=.2, noise=0, rough_noise=0),
        brass=p.surf('brass', (.55, .37, .13), rough=.3, metal=1))


def grip(m, h=.112, lean=16, w=.032, d=.05):
    a = math.radians(lean)
    pts = [(.024, .024), (-.03, .024), (-.036, .0), (-.03 - math.sin(a) * h * .5, -h * .45),
           (-.028 - math.sin(a) * h, -h * .95), (.024 - math.sin(a) * h, -h), (.026 - math.sin(a) * h * .7, -h * .7),
           (.019 - math.sin(a) * h * .4, -h * .42), (.022, -.012)]
    o = [side(pts, w, m, bevel=.009, segments=3)]
    return o


def guard(m, z0=.02, z1=.092, drop=.034):
    return [tube([(0, .02, z1), (0, -drop + .012, z1 - .003), (0, -drop, z1 - .016), (0, -drop, z0 + .012), (0, -drop + .012, z0)], .0038, m, 8),
            side([(.052, .02), (.044, .02), (.046, .0), (.052, -.014), (.057, -.016), (.052, .002)], .007, m, bevel=.0015)]


def rail(m, z0, z1, y, w=.021):
    out = [box((w * .75, .008, z1 - z0), (0, y - .003, (z0 + z1) / 2), m, bevel=.001)]
    n = int((z1 - z0) / .01)
    for i in range(n):
        out.append(box((w, .005, .0052), (0, y + .0022, z0 + (i + .5) * (z1 - z0) / n), m, bevel=.0008, segments=1))
    return out


def red_dot(m, z, y):
    o = [box((.034, .012, .062), (0, y + .006, z), m['poly'], bevel=.002),
         box((.012, .014, .03), (.021, y + .008, z), m['steel'], bevel=.002),
         turned([(.0178, 0), (.02, .02), (.02, .3), (.0185, .34), (.0185, .66), (.02, .7), (.02, .98), (.0178, 1), (.0162, 1), (.0162, 0), (.0178, 0)],
                (0, y + .036, z - .034), (0, y + .036, z + .038), m['poly'], 28),
         rod((0, y + .036, z + .024), (0, y + .036, z + .0255), .0163, m['lens'], 24),
         rod((0, y + .054, z - .004), (0, y + .063, z - .004), .008, m['poly'], 16),
         rod((.018, y + .036, z - .004), (.028, y + .036, z - .004), .0075, m['poly'], 16)]
    return o


def battle_rifle():
    m = mats()
    b = []
    # preslenmiş çelik gövde ve kurma borusu
    b.append(side([(-.105, .026), (-.105, .083), (-.09, .094), (.24, .094), (.262, .088), (.262, .026), (.18, .022), (-.02, .022)], .042, m['park'], bevel=.005, segments=3))
    for x in (-.0215, .0215):
        b.append(box((.003, .012, .27), (x, .062, .07), m['park'], bevel=.0014))
        b.append(box((.003, .008, .2), (x, .038, .06), m['park'], bevel=.0014))
    b.append(box((.004, .022, .062), (.0215, .073, .128), m['steel'], bevel=.001))
    b.append(side([(.098, .024), (.176, .024), (.172, -.022), (.104, -.022)], .036, m['park'], bevel=.003))
    b += rail(m['park'], -.02, .16, .104)
    b.append(rod((0, .092, .25), (0, .092, .522), .0125, m['park'], 20))
    b.append(rod((0, .092, .522), (0, .092, .532), .0135, m['steel'], 20))
    b.append(rod((-.012, .094, .34), (-.05, .1, .34), .0055, m['steel'], 12))
    b.append(rod((-.044, .099, .34), (-.058, .101, .34), .0075, m['poly'], 14))
    # el kundağı
    sec = []
    for z, w, h0, h1 in ((.262, .026, .018, .083), (.275, .029, .013, .083), (.38, .029, .012, .083), (.5, .027, .018, .082), (.512, .024, .023, .08)):
        cy, hh = (h0 + h1) / 2, (h1 - h0) / 2
        sec.append([U(w * math.copysign(abs(math.cos(t)) ** .55, math.cos(t)), cy + hh * math.copysign(abs(math.sin(t)) ** .6, math.sin(t)), z) for t in np.linspace(0, math.tau, 29)[:-1]])
    b.append(p.loft(sec, m['olive']))
    for i in range(6):
        for x in (-.0285, .0285):
            b.append(box((.003, .009, .022), (x, .048, .3 + i * .034), m['poly'], bevel=.0012, segments=1))
    for y in (.03, .066):
        for x in (-.0282, .0282):
            b.append(box((.0025, .0035, .2), (x, y, .385), m['olive'], bevel=.001, segments=1))
    # namlu, arpacık halkası, alev gizleyen
    b.append(rod((0, .056, .5), (0, .056, .7), .0085, m['steel'], 20))
    b.append(turned([(.0085, 0), (.0115, .03), (.0115, .25), (.0098, .3), (.0098, .36), (.0115, .4), (.0115, .95), (.0095, 1), (.006, 1), (.006, .8)], (0, .056, .69), (0, .056, .77), m['steel'], 22))
    for i in range(6):
        a = i * math.tau / 6
        b.append(box((.0025, .0025, .035), (.0112 * math.cos(a), .056 + .0112 * math.sin(a), .742), m['poly'], bevel=.0005, segments=1))
    b.append(side([(.502, .046), (.53, .046), (.528, .108), (.507, .108)], .014, m['park'], bevel=.002))
    b.append(turned([(.013, 0), (.013, 1), (.0105, 1), (.0105, 0), (.013, 0)], (0, .116, .51), (0, .116, .523), m['park'], 24))
    b.append(box((.002, .012, .003), (0, .111, .516), m['steel'], bevel=.0004, segments=1))
    b.append(turned([(.013, 0), (.0145, .1), (.0145, .9), (.013, 1), (.006, 1), (.006, 0), (.013, 0)], (-.013, .108, -.075), (.013, .108, -.075), m['park'], 20))
    b += red_dot(m, .07, .107)
    # kabza grubu
    b.append(side([(.098, .024), (-.05, .024), (-.05, .004), (-.03, -.006), (.02, -.006), (.03, .002), (.098, .008)], .031, m['poly'], bevel=.004))
    b += grip(m['poly'], .118)
    b += guard(m['poly'])
    b.append(rod((-.0165, .008, -.008), (.0165, .008, -.008), .006, m['steel'], 14))
    b.append(box((.004, .007, .026), (-.0175, .006, -.0), m['steel'], pitch=28, bevel=.0014))
    # sabit dipçik
    stock = [(-.1, .092), (-.135, .09), (-.35, .072), (-.355, -.04), (-.342, -.047), (-.24, -.006), (-.15, .018), (-.1, .024)]
    b.append(side(stock, .036, m['olive'], bevel=.011, segments=4))
    b.append(side([(-.35, .074), (-.368, .072), (-.374, .02), (-.37, -.044), (-.35, -.043)], .038, m['poly'], bevel=.006, segments=3))
    b.append(box((.039, .05, .02), (0, .058, -.108), m['park'], bevel=.003))
    b.append(rod((-.02, .03, -.2), (.02, .03, -.2), .008, m['steel'], 16))
    mag = [side([(.107, .02), (.169, .02), (.172, -.04), (.178, -.115), (.176, -.125), (.112, -.118), (.112, -.05)], .0265, m['park'], bevel=.003),
           side([(.111, -.112), (.18, -.12), (.18, -.129), (.11, -.12)], .031, m['park'], bevel=.0015)]
    for i in range(3):
        for x in (-.0138, .0138):
            mag.append(box((.0015, .1, .006), (x, -.055, .126 + i * .017), m['park'], pitch=-3, bevel=.0006, segments=1))
    for i in range(2):
        mag.append(rod((0, .022, .116), (0, .022, .16), .005, m['brass'], 12))
    finish('BattleRifle', dict(Body=b, Magazine=mag), 2048, dict(Body=13000, Magazine=900), dict(Body=2600, Magazine=200), ao_distance=.05)


def assault_rifle():
    m = mats()
    b = []
    b.append(side([(-.085, .022), (-.085, .066), (.215, .066), (.232, .06), (.232, .022)], .034, m['steel'], bevel=.003))
    sec = [[U(.0168 * math.copysign(abs(math.cos(t)) ** .7, math.cos(t)), .062 + s * max(0, math.sin(t)) ** .8 * .031, z) for t in np.linspace(0, math.pi, 17)] + [U(-.0168, .058, z), U(.0168, .058, z)]
           for z, s in ((-.085, .75), (-.078, 1), (.13, 1), (.136, .95))]
    b.append(p.loft(sec, m['park'], bevel=.001))
    for i in range(6):
        b.append(tube([(.0172 * math.cos(t), .062 + .0318 * math.sin(t), -.05 + i * .027) for t in np.linspace(.1, math.pi - .1, 11)], .0018, m['park'], 6))
    b.append(side([(.12, .066), (.2, .066), (.2, .092), (.18, .1), (.15, .1), (.12, .088)], .026, m['steel'], bevel=.003))
    b.append(box((.012, .008, .06), (0, .104, .162), m['steel'], pitch=-3, bevel=.002))
    b.append(box((.003, .015, .062), (.0175, .073, .09), m['steel'], bevel=.001))
    b.append(rod((.016, .072, .06), (.044, .076, .06), .0045, m['steel'], 12))
    b.append(side([(.045, .03), (-.05, .033), (-.054, .04), (-.05, .045), (.045, .046), (.052, .038)], .002, m['steel'], x=.0185, bevel=.0008))
    for z in (-.06, .02, .19):
        for x in (-.0172, .0172):
            b.append(rod((x * .95, .045, z), (x * 1.06, .045, z), .0032, m['park'], 10))
    lower = [[U(w * math.copysign(abs(math.cos(t)) ** .6, math.cos(t)), cy + h * math.copysign(abs(math.sin(t)) ** .7, math.sin(t)), z) for t in np.linspace(0, math.tau, 25)[:-1]]
             for z, w, cy, h in ((.232, .021, .04, .021), (.25, .0245, .036, .025), (.33, .025, .035, .025), (.39, .0215, .042, .02))]
    b.append(p.loft(lower, m['wood']))
    b.append(turned([(.017, 0), (.0195, .08), (.0195, .92), (.016, 1)], (0, .085, .225), (0, .085, .378), m['wood'], 20))
    b.append(box((.044, .05, .014), (0, .058, .396), m['steel'], bevel=.004))
    b.append(rod((0, .055, .39), (0, .055, .625), .0078, m['steel'], 18))
    b.append(rod((0, .086, .378), (0, .086, .455), .009, m['steel'], 16))
    b.append(side([(.44, .045), (.468, .045), (.462, .097), (.45, .097)], .017, m['steel'], bevel=.002))
    b.append(side([(.565, .045), (.592, .045), (.585, .088), (.574, .088)], .016, m['steel'], bevel=.002))
    b.append(turned([(.011, 0), (.011, 1), (.0085, 1), (.0085, 0), (.011, 0)], (0, .098, .574), (0, .098, .585), m['steel'], 20))
    b.append(rod((0, .05, .395), (0, .042, .62), .0025, m['steel'], 8))
    b.append(turned([(.0078, 0), (.0105, .1), (.0105, .8), (.009, 1), (.005, 1)], (0, .055, .618), (0, .055, .655), m['steel'], 18))
    b += grip(m['wood'], .105, 20, .028)
    b += guard(m['steel'], .018, .098, .03)
    stock = [(-.082, .062), (-.1, .062), (-.33, .034), (-.335, -.072), (-.322, -.076), (-.2, -.02), (-.11, .016), (-.082, .022)]
    b.append(side(stock, .034, m['wood'], bevel=.011, segments=4))
    b.append(side([(-.33, .036), (-.339, .034), (-.344, -.074), (-.334, -.074)], .032, m['steel'], bevel=.003))
    mag = []
    pts_out, pts_in = [], []
    for i in range(9):
        t = i / 8
        a = t * .72
        zc, yc = .118 + .3 * (1 - math.cos(a)) * 1.0, .018 - .3 * math.sin(a) * .95
        pts_in.append((zc - .031 * math.cos(a * .9), yc - .031 * math.sin(a * .9)))
        pts_out.append((zc + .031 * math.cos(a * .9), yc + .031 * math.sin(a * .9)))
    mag.append(side(pts_in + pts_out[::-1], .025, m['park'], bevel=.003))
    for x in (-.0131, .0131):
        for f in (.3, .7):
            mag.append(tube([(x, pi[1] + (po[1] - pi[1]) * f, pi[0] + (po[0] - pi[0]) * f) for pi, po in zip(pts_in[1:], pts_out[1:])], .0022, m['park'], 6))
    finish('AssaultRifle', dict(Body=b, Magazine=mag), 1024, dict(Body=9000, Magazine=1100), dict(Body=1900, Magazine=250), ao_distance=.05)


def pistol(suppressed):
    m = mats()
    b = []
    b.append(side([(-.052, .04), (-.05, .072), (.14, .072), (.147, .066), (.147, .042), (.1, .04)], .0265, m['steel'], bevel=.0035, segments=3))
    for i in range(7):
        for x in (-.0134, .0134):
            b.append(box((.0014, .022, .0025), (x, .057, -.043 + i * .0052), m['poly'], pitch=8, bevel=.0004, segments=1))
    b.append(box((.0015, .013, .034), (.0133, .062, .045), m['park'], bevel=.0006))
    b.append(box((.01, .005, .006), (0, .0745, -.044), m['poly'], bevel=.0008))
    b.append(box((.004, .005, .006), (0, .0745, .136), m['poly'], bevel=.0008))
    b.append(side([(-.05, .041), (.142, .041), (.142, .028), (.09, .024), (.03, .02), (-.03, .02), (-.058, .034), (-.062, .041)], .0245, m['poly'], bevel=.002))
    b.append(rod((0, .056, .14), (0, .056, .152), .0072, m['steel'], 18))
    b += grip(m['poly'], .1, 17, .0285)
    b += guard(m['poly'], .022, .075, .02)
    tip = .152
    if suppressed:
        b.append(turned([(.013, 0), (.0178, .03), (.0178, .3), (.0172, .31), (.0178, .32), (.0178, .96), (.016, 1), (.006, 1), (.006, .9)], (0, .056, .15), (0, .056, .325), m['poly'], 28))
    mag = [side([(-.063, -.092), (-.012, -.1), (-.011, -.106), (-.066, -.1)], .0265, m['poly'], bevel=.002),
           side([(-.02, .0), (.012, .0), (-.018, -.096), (-.056, -.092)], .02, m['steel'], bevel=.002)]
    finish('SuppressedPistol' if suppressed else 'Pistol', dict(Body=b, Magazine=mag), 1024, dict(Body=5000, Magazine=400), dict(Body=1100, Magazine=100), ao_distance=.03)


def sniper():
    m = mats()
    b = []
    b.append(side([(-.075, .03), (-.075, .08), (.21, .08), (.225, .072), (.225, .03)], .036, m['steel'], bevel=.004))
    b.append(box((.004, .02, .07), (.0185, .068, .09), m['park'], bevel=.001))
    b.append(rod((.016, .07, .05), (.046, .068, .05), .0048, m['steel'], 12))
    b.append(p.box((.014, .014, .014), U(.05, .068, .05), (0, 0, 0), m['steel'], .006, 3))
    lower = [[U(w * math.copysign(abs(math.cos(t)) ** .6, math.cos(t)), cy + h * math.copysign(abs(math.sin(t)) ** .7, math.sin(t)), z) for t in np.linspace(0, math.tau, 25)[:-1]]
             for z, w, cy, h in ((.2, .024, .046, .026), (.23, .026, .044, .029), (.42, .025, .046, .027), (.47, .02, .052, .02))]
    b.append(p.loft(lower, m['wood']))
    for i in range(4):
        for x in (-.025, .025):
            b.append(box((.004, .008, .03), (x, .055, .26 + i * .042), m['poly'], bevel=.0015, segments=1))
    b.append(rod((0, .06, .45), (0, .06, .8), .0095, m['steel'], 20, r2=.0085))
    b.append(rod((0, .086, .45), (0, .086, .56), .008, m['steel'], 16))
    b.append(side([(.548, .05), (.575, .05), (.57, .1), (.556, .1)], .016, m['steel'], bevel=.002))
    b.append(turned([(.0085, 0), (.012, .08), (.0125, .9), (.0105, 1), (.006, 1)], (0, .06, .795), (0, .06, .865), m['steel'], 20))
    # dürbün ve ayaklar
    b.append(turned([(.019, 0), (.0215, .02), (.0215, .16), (.0165, .22), (.0165, .6), (.0165, .68), (.0275, .84), (.0285, .98), (.0265, 1), (.025, 1), (.025, .96), (.0, .96)],
                    (0, .135, -.09), (0, .135, .25), m['poly'], 32))
    b.append(rod((0, .135, .235), (0, .135, .239), .0245, m['lens'], 24))
    b.append(rod((0, .135, -.0905), (0, .135, -.088), .0175, m['lens'], 24))
    b.append(rod((0, .15, .055), (0, .168, .055), .0105, m['poly'], 18))
    b.append(rod((.015, .135, .055), (.034, .135, .055), .0105, m['poly'], 18))
    for z in (.0, .115):
        b.append(turned([(.0215, 0), (.0215, 1), (.0162, 1), (.0162, 0), (.0215, 0)], (0, .135, z - .009), (0, .135, z + .009), m['steel'], 24))
        b.append(box((.02, .035, .018), (0, .1, z), m['steel'], bevel=.002))
    b += grip(m['wood'], .1, 22, .031)
    b += guard(m['steel'], .02, .092, .03)
    stock = [(-.07, .07), (-.13, .066), (-.19, .078), (-.3, .078), (-.36, .062), (-.366, -.06), (-.35, -.066), (-.2, -.03), (-.12, .0), (-.07, .02)]
    b.append(side(stock, .036, m['wood'], bevel=.011, segments=4))
    b.append(side([(-.36, .064), (-.376, .06), (-.382, -.06), (-.363, -.063)], .036, m['poly'], bevel=.005, segments=3))
    mag = [side([(.082, .034), (.148, .034), (.15, -.035), (.088, -.028)], .027, m['park'], bevel=.003)]
    finish('SniperRifle', dict(Body=b, Magazine=mag), 1024, dict(Body=9000, Magazine=300), dict(Body=1900, Magazine=80), ao_distance=.05)


ALL = dict(BattleRifle=battle_rifle, AssaultRifle=assault_rifle, Pistol=lambda: pistol(False), SuppressedPistol=lambda: pistol(True), SniperRifle=sniper)
if __name__ == '__main__':
    for n in (sys.argv[1:] or ALL):
        k.reset()
        ALL[n]()
