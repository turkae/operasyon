"""CC0 MakeHuman verisini (ara3d-data npm paketi, yalnızca veri dosyaları) okur."""
import gzip, json, struct, os
import numpy as np

DATA = os.environ.get('MH_DATA', '/tmp/claude-0/s/894759732157/scratchpad/npm/ara3d-data/assets')
TYPES = {'Uint32Array': '<u4', 'Float32Array': '<f4', 'Uint8Array': 'u1', 'Uint16Array': '<u2',
         'Int16Array': '<i2', 'Int32Array': '<i4', 'Int8Array': 'i1'}


def read(name):
    raw = gzip.open(os.path.join(DATA, name)).read()
    size = struct.unpack_from('<I', raw, 4)[0]
    head = json.loads(raw[8:8 + size])
    start = 8 + size
    arrays = {}
    for a in head['arrays']:
        arrays[a['name']] = np.frombuffer(raw, TYPES[a['type']], a['length'], start + a['offset'])
    return head['meta'], arrays


def proxy_vertices(meta, arrays, base):
    refs = arrays['refs'].reshape(-1, 3)
    weights = arrays['weights'].reshape(-1, 3)
    offsets = arrays['offsets'].reshape(-1, 3)
    scale = np.array([abs(base[a, i] - base[b, i]) / d for i, (a, b, d) in enumerate(meta['scale'])])
    return (base[refs] * weights[..., None]).sum(1) + offsets * scale


def faces(arrays):
    """(köşe dizini, uv dizini) çiftlerinden yüzler; üçgen veya dörtgen."""
    fv = arrays['faceVerts'].reshape(-1, 4)
    sizes = arrays['faceSizes'] if 'faceSizes' in arrays else np.full(len(fv), 4, np.uint8)
    ft = arrays['faceUVs'].reshape(-1, 4)
    return sizes, fv, ft


_targets = None


def apply_target(positions, name, weight=1.0):
    global _targets
    if _targets is None:
        _targets = read('targets.pack')
    meta, a = _targets
    start, count, scale = meta['targets'][name]
    s = slice(start, start + count)
    delta = np.empty((count, 3), np.float32)
    for axis, key in enumerate('xyz'):
        value = a[key + 'lo'][s].astype(np.uint16) | (a[key + 'hi'][s].astype(np.uint16) << 8)
        delta[:, axis] = np.cumsum(value.astype(np.int64)).astype(np.uint16).astype(np.int16) * scale
    index = np.cumsum(a['idx'][s].astype(np.int64))
    positions[index] += delta * weight
