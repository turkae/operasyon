"""Zemin, gökyüzü ve yol dokuları (kaynaklar: Poly Haven / ambientCG, CC0)."""
import os, sys, math
import numpy as np
from PIL import Image, ImageFilter
import bpy

PACK = '/tmp/claude-0/s/894759732157/scratchpad/npm/aframe-enviropacks/asset'
OUT = os.environ.get('ART_OUT', '/home/user/operasyon/Assets/_Project/Art') + '/Textures/'
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(1907)
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 1e-9, None) ** (1 / 2.4) - .055)


def rgb(path, size):
    return np.asarray(Image.open(path).convert('RGB').resize((size, size), Image.LANCZOS), np.float32) / 255


def save(a, name, q=90):
    im = Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8))
    im.save(OUT + name, **(dict(quality=q, subsampling=0) if name.endswith('jpg') else dict(optimize=True)))


def fbm(size, cells, octaves=5, gain=.55, seed=0):
    """Döşenebilir değer gürültüsü."""
    r = np.random.default_rng(seed)
    out, amp, total = np.zeros((size, size), np.float32), 1., 0.
    for o in range(octaves):
        n = min(size, cells * 2 ** o)
        g = r.random((n, n), dtype=np.float32)
        t = np.arange(size) / size * n
        i = t.astype(int)
        f = t - i
        f = f * f * (3 - 2 * f)
        a, b = i % n, (i + 1) % n
        fx, fy = f[None, :], f[:, None]
        out += amp * ((g[a][:, a] * (1 - fx) + g[a][:, b] * fx) * (1 - fy) + (g[b][:, a] * (1 - fx) + g[b][:, b] * fx) * fy)
        total += amp
        amp *= gain
    return out / total


def normal_from(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    n = np.stack([-dx, dy, np.ones_like(dx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * .5 + .5


def terrain():
    def layer(folder, diff, nor, target, name, mix=.55, size=1024, contrast=1.0):
        a = lin(rgb(f'{PACK}/{folder}/{diff}', size))
        mean = a.mean((0, 1))
        lum = a.mean(-1, keepdims=True) / a.mean()
        toned = np.asarray(target) * lum ** contrast
        out = a / mean * np.asarray(target) * (1 - mix) + toned * mix
        height = np.clip((lum[..., 0] - .4) / 1.4, 0, 1)
        save(np.concatenate([srgb(np.clip(out, 0, 1)), height[..., None]], -1), name + '_d.png')
        save(rgb(f'{PACK}/{folder}/{nor}', size), name + '_n.jpg', 92)
    layer('aerial_grass_rock_2k_jpg', 'aerial_grass_rock_diff_2k.jpg', 'aerial_grass_rock_nor_2k.jpg', (.150, .142, .062), 'GroundGrass', .72)
    layer('sandstone_cracks_2k_jpg' if os.path.isdir(PACK + '/sandstone_cracks_2k_jpg') else next(d for d in os.listdir(PACK) if 'sandstone' in d),
          'sandstone_cracks_diff_2k.jpg', 'sandstone_cracks_nor_2k.jpg', (.335, .155, .075), 'GroundSoil', .35, contrast=1.3)
    layer(next(d for d in os.listdir(PACK) if d.startswith('rock_05')), 'rock_05_diff_2k.jpg', 'rock_05_nor_2k.jpg', (.26, .21, .165), 'GroundRock', .2)
    layer('forrest_ground_03_2k_jpg', 'forrest_ground_03_diff_2k.jpg', 'forrest_ground_03_nor_2k.jpg', (.21, .155, .095), 'GroundForest', .15)


SUN_ELEVATION = None


def sky():
    img = bpy.data.images.load(PACK + '/hdris/abandoned_tank_farm_02_2k.hdr')
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(h, w, 4)[::-1, :, :3]
    lum = a.mean(-1)
    y, x = np.unravel_index(np.argmax(lum[:h // 2]), (h // 2, w))
    elev = 90 - y / h * 180
    print('güneş', x / w, 'yükseklik', elev)
    # Güneş görüntünün ortasına alınır; malzeme, ışığın yönüne göre döndürür.
    a = np.roll(a, w // 2 - x, 1)
    top = a[:h // 2].copy()
    # Ağaç ve direk sütunları, iki yanındaki gökyüzünden doldurulur.
    r0, r1 = int(h / 2 * .5), h // 2
    for u0, u1 in ((.0, .095), (.585, .69), (.76, .875)):
        c0, c1 = int(u0 * w), int(u1 * w)
        t = np.linspace(0, 1, c1 - c0)[None, :, None]
        a0, a1 = top[r0:r1, c0 - 6:c0 + 1].mean(1, keepdims=True) if c0 else top[r0:r1, -8:].mean(1, keepdims=True), top[r0:r1, c1:c1 + 6].mean(1, keepdims=True)
        fill = a0 * (1 - t) + a1 * t
        fade = np.clip((np.arange(r1 - r0) - 0) / 40, 0, 1)[:, None, None] * np.clip(np.minimum(t, 1 - t) * 12, 0, 1)
        top[r0:r1, c0:c1] = top[r0:r1, c0:c1] * (1 - fade) + fill * fade
    # Ufuktaki bina ve ağaçlar yerine gökyüzünün alt şeridi uzatılır.
    line = int(h / 2 * (1 - 17 / 90))
    band = top[line - 24:line].mean(0)
    k = np.ones(161) / 161
    band = np.stack([np.convolve(np.r_[band[-80:, c], band[:, c], band[:80, c]], k, 'valid') for c in range(3)], -1)
    n = h // 2 - line
    haze = np.array([.62, .70, .78]) * band.mean() * 1.12
    for i in range(n):
        t = i / (n - 1)
        top[line + i] = band * (1 - t) + (haze * .75 + band * .25) * t
    f = np.linspace(0, 1, 40)[:, None, None]
    top[line - 40:line] = top[line - 40:line] * (1 - f) + band * f
    up = np.cos(np.linspace(0, np.pi / 2, h // 2))[:, None]
    print('gök ortalaması', (np.minimum(top, 6) * up[..., None]).mean((0, 1)) / up.mean(), 'ufuk', band.mean(0))
    scale = .52 / np.percentile(top.mean(-1), 50)
    q = top * scale
    q = np.where(q > .8, .8 + (1 - np.exp(-(q - .8) / .6)) * .2, q)
    im = Image.fromarray((np.clip(srgb(q), 0, 1) * 255 + .5).astype(np.uint8))
    im = clear_wires(im)
    im.save(OUT + 'Sky.jpg', quality=93, subsampling=0)
    # yansıma için tam küre
    full = np.zeros((256, 512, 3), np.float32)
    small = np.asarray(im.resize((512, 128), Image.LANCZOS), np.float32) / 255
    full[:128] = small
    ground = srgb(np.array([.16, .14, .10]))
    for i in range(128):
        t = min(1, i / 14)
        full[128 + i] = small[-1] * (1 - t) + ground * t
    save(full, 'SkyReflection.png')


def clear_wires(im):
    """Fotoğraftaki elektrik tellerini siler: ince koyu çizgiler morfolojik kapamayla dolar."""
    from PIL import ImageFilter
    w, h = im.size
    wide = Image.new('RGB', (w + 64, h))
    wide.paste(im.crop((w - 32, 0, w, h)), (0, 0)), wide.paste(im, (32, 0)), wide.paste(im.crop((0, 0, 32, h)), (w + 32, 0))
    closed = wide.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(3))
    a, b = np.asarray(wide, np.float32), np.asarray(closed, np.float32)
    mask = Image.fromarray((((b - a).max(-1) > 4) * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.5))
    m = np.asarray(mask, np.float32)[..., None] / 255
    return Image.fromarray((a * (1 - m) + b * m + .5).astype(np.uint8)).crop((32, 0, w + 32, h))


def road():
    """15 m x 15 m: banket, asfalt, çizgiler; v boyunca döşenir."""
    S = 2048
    m = S / 15
    x = (np.arange(S) + .5) / m - 7.5
    X = np.broadcast_to(x, (S, S))
    fine = rng.random((S, S), dtype=np.float32)
    fine = fine * .6 + np.asarray(Image.fromarray((fine * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6)), np.float32) / 255 * .8
    broad, mid = fbm(S, 5, 5, seed=1), fbm(S, 24, 4, seed=2)
    base = .052 + (fine - .7) * .06 + (broad - .5) * .035 + (mid - .5) * .016
    # teker izleri ve şerit ortası yağ lekesi
    for lane in (-2.9, 2.9):
        for off in (-.85, .85):
            base = base * (1 - .2 * np.exp(-((X - lane - off) / .33) ** 2))
        base = base * (1 - .16 * np.exp(-((X - lane) / .28) ** 2) * (mid * 1.4))
    height = fine * .55 + mid * .5
    # çatlak ağı: gürültü sıfır geçişleri
    cr = np.zeros((S, S), np.float32)
    for sd, c, w, th in ((11, 3, .0028, .60), (12, 7, .004, .68)):
        nz = fbm(S, c, 5, .5, seed=sd)
        mask = np.clip((fbm(S, 6, 2, seed=sd + 40) - th + .16) / .08, 0, 1)
        cr = np.maximum(cr, np.clip(1 - np.abs(nz - .5) / w, 0, 1) * mask)
    base = base * (1 - cr * .5)
    height = height - cr * 1.4
    color = np.stack([base * 1.02, base, base * .97], -1)
    # çizgiler (aşınmış)
    worn = np.clip((fbm(S, 40, 4, .6, seed=5) * .7 + fine * .42 - .42) / .14, 0, 1) * (1 - cr)

    def stripe(cx, w, tone, strength):
        nonlocal color
        e = np.clip((w / 2 - np.abs(X - cx + (mid - .5) * .012)) / .012, 0, 1) * worn * strength
        color = color * (1 - e[..., None]) + np.asarray(tone) * (.8 + .3 * fine[..., None]) * e[..., None]
    for c in (-.16, .16):
        stripe(c, .12, (.55, .33, .035), .92)
    for c in (-5.6, 5.6):
        stripe(c, .14, (.56, .55, .5), .9)
    # banket: kırık asfalt kenarı ve çakıl
    edge = 6.02 + (fbm(S, 14, 5, .6, seed=8) - .5) * .75
    g = np.clip((np.abs(X) - edge) / .05, 0, 1)
    stones = lin(rgb(f'{PACK}/forrest_ground_03_2k_jpg/forrest_ground_03_diff_2k.jpg', S))
    grit = fbm(S, 200, 3, .7, seed=9)
    gravel = stones * np.array([.95, 1.0, 1.08]) * (.45 + 1.1 * grit[..., None]) * .85
    color = color * (1 - g[..., None]) + gravel * g[..., None]
    dust = np.clip((np.abs(X) - 4.9) / 1.3, 0, 1) * np.clip((broad - .35) * 2.2, 0, 1) * .5 * (1 - g)
    color = color * (1 - dust[..., None]) + np.array([.2, .15, .1]) * dust[..., None]
    height = height * (1 - g) + (grit * 3 - .8) * g
    alpha = np.clip((7.45 - np.abs(X) + (fbm(S, 30, 4, .6, seed=20) - .5) * 1.4) / .25, 0, 1)
    save(np.concatenate([srgb(np.clip(color, 0, 1)), alpha[..., None]], -1), 'Road_d.png')
    im = Image.fromarray((np.clip(normal_from(height, .55), 0, 1) * 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS)
    im.save(OUT + 'Road_n.jpg', quality=92, subsampling=0)


def surfaces():
    """Tekrarlı yapı yüzeyleri: beton, sıva, sac, asfalt meydan."""
    S = 1024
    f, mid, br = rng.random((S, S), dtype=np.float32), fbm(S, 16, 5, seed=31), fbm(S, 3, 5, seed=32)
    c = .30 + (br - .5) * .12 + (mid - .5) * .1 + (f - .5) * .04
    pits = np.clip((fbm(S, 220, 2, seed=33) - .80) / .06, 0, 1)
    c = c * (1 - pits * .45)
    line = np.zeros((S, S), np.float32)
    for q in (0, S // 2):
        line[:, q:q + 4] = 1
        line[q:q + 4, :] = 1
    c = c * (1 - line * .5)
    save(srgb(np.stack([c * 1.02, c, c * .95], -1)), 'Concrete_d.jpg')
    save(normal_from(mid * 1.2 + f * .25 - pits * 1.3 - line * 2, .8), 'Concrete_n.jpg')
    a = .07 + (br - .5) * .05 + (f - .5) * .035 + (mid - .5) * .025
    cr = np.clip(1 - np.abs(fbm(S, 5, 5, .5, seed=35) - .5) / .006, 0, 1) * np.clip((br - .45) * 8, 0, 1)
    a = a * (1 - cr * .6)
    save(srgb(np.stack([a * 1.03, a, a * .96], -1)), 'Yard_d.jpg')
    save(normal_from(f * .7 + mid * .4 - cr * 1.5, .6), 'Yard_n.jpg')


def built():
    """Sac, tahta, şehir cephesi."""
    S = 1024
    f, mid, br = rng.random((S, S), dtype=np.float32), fbm(S, 14, 5, seed=51), fbm(S, 3, 5, seed=52)
    streak = np.asarray(Image.fromarray((fbm(S, 60, 3, seed=53) * 255).astype(np.uint8)).resize((S, 24)).resize((S, S), Image.BICUBIC), np.float32) / 255
    x = np.arange(S) / S * 10                                   # 2 m genişlikte 10 oluk
    wave = np.clip(np.abs((x % 1) - .5) * 4 - .5, 0, 1)
    wave = np.broadcast_to(wave * wave * (3 - 2 * wave), (S, S))
    seam = np.zeros((S, S), np.float32)
    seam[:10] = 1
    rust = np.clip((mid * .6 + streak * .55 + seam * .22 - .70) / .10, 0, 1)
    paint = np.array([.17, .235, .30]) * (.75 + .5 * br[..., None]) * (.9 + .2 * streak[..., None])
    c = paint * (1 - rust[..., None]) + np.array([.17, .075, .035]) * (.6 + .8 * f[..., None]) * rust[..., None]
    c = c * (.72 + .28 * wave[..., None]) * (1 - .5 * seam[..., None])
    save(srgb(c), 'Sheet_d.jpg')
    save(normal_from(wave * 9 - rust * .3 - seam * 2, .5), 'Sheet_n.jpg', 92)
    for a, b in (('diff', 'd'), ('nor', 'n')):
        Image.open(f'{PACK}/brown_planks_04_2k_jpg/brown_planks_04_{a}_2k.jpg').convert('RGB').resize((1024, 1024), Image.LANCZOS).save(OUT + f'Planks_{b}.jpg', quality=90)
    # 12 m x 12 m apartman cephesi
    S = 512
    c = np.ones((S, S, 3), np.float32) * np.array([.52, .47, .39]) * (.86 + .28 * fbm(S, 5, 5, seed=61))[..., None]
    p = S // 4
    r = np.random.default_rng(6)
    for i in range(4):
        for j in range(4):
            y0, x0 = i * p + int(p * .22), j * p + int(p * .26)
            h, w = int(p * .5), int(p * .48)
            c[y0 - 3:y0 + h + 3, x0 - 3:x0 + w + 3] = .62
            c[y0:y0 + h, x0:x0 + w] = np.array([.05, .065, .08]) * r.uniform(.6, 2.2)
            c[y0:y0 + h, x0 + w // 2 - 1:x0 + w // 2 + 1] = .5
            if j % 2:
                c[y0 + h - 14:y0 + h + 10, x0 - 14:x0 + w + 14] = np.array([.4, .37, .32])
                c[y0 + h + 10:y0 + h + 16, x0 - 14:x0 + w + 14] = .16
        c[i * p:i * p + 3] *= .7
    save(srgb(c), 'City_d.jpg')


if __name__ == '__main__':
    for n in (sys.argv[1:] or ['terrain', 'sky', 'road', 'surfaces', 'built']):
        globals()[n]()
        print(n, 'tamam', flush=True)
