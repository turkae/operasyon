"""Blender nesnesini Unity'nin çalışma anında okuduğu .bytes biçimine yazar.

Blender (sağ elli, -Y ileri, Z yukarı) -> Unity (sol elli, +Z ileri, Y yukarı): (-x, z, -y).
"""
import json, struct
import numpy as np


def to_unity(p):
    p = np.asarray(p, np.float64)
    return np.stack([-p[..., 0], p[..., 2], -p[..., 1]], -1)


def gather(ob, uv_layer=None, bones=None, colors=False):
    me = ob.data
    me.calc_loop_triangles()
    nl, nv, nt = len(me.loops), len(me.vertices), len(me.loop_triangles)
    co = np.empty(nv * 3, np.float32)
    me.vertices.foreach_get('co', co)
    mat = np.array(ob.matrix_world)
    co = co.reshape(-1, 3) @ mat[:3, :3].T + mat[:3, 3]
    lv = np.empty(nl, np.int32)
    me.loops.foreach_get('vertex_index', lv)
    no = np.empty(nl * 3, np.float32)
    me.corner_normals.foreach_get('vector', no)
    no = no.reshape(-1, 3) @ np.linalg.inv(mat[:3, :3])
    no /= np.maximum(np.linalg.norm(no, axis=1, keepdims=True), 1e-9)
    uv = np.zeros((nl, 2), np.float32)
    layer = me.uv_layers.get(uv_layer) if uv_layer else me.uv_layers.active
    if layer:
        buf = np.empty(nl * 2, np.float32)
        layer.data.foreach_get('uv', buf)
        uv = buf.reshape(-1, 2)
    col = np.full((nl, 4), 255, np.uint8)
    if colors and me.color_attributes:
        attr = me.color_attributes[0]
        buf = np.empty(len(attr.data) * 4, np.float32)
        attr.data.foreach_get('color', buf)
        buf = buf.reshape(-1, 4)
        col = (np.clip(buf if attr.domain == 'CORNER' else buf[lv], 0, 1) * 255 + .5).astype(np.uint8)
    tri = np.empty(nt * 3, np.int32)
    me.loop_triangles.foreach_get('loops', tri)
    tmat = np.empty(nt, np.int32)
    me.loop_triangles.foreach_get('material_index', tmat)
    skin = None
    if bones:
        index = {g.index: bones.index(g.name) for g in ob.vertex_groups if g.name in bones}
        w = np.zeros((nv, len(bones)), np.float32)
        for v in me.vertices:
            for g in v.groups:
                if g.group in index:
                    w[v.index, index[g.group]] = g.weight
        skin = w
    return dict(co=to_unity(co).astype(np.float32), lv=lv, no=to_unity(no).astype(np.float32), uv=uv, col=col,
                tri=tri.reshape(-1, 3)[:, ::-1], tmat=tmat, skin=skin,
                mats=[m.name if m else 'None' for m in me.materials] or ['None'])


def write(path, ob, uv_layer=None, bones=None, colors=False, meta=None, materials=None):
    g = gather(ob, uv_layer, bones, colors)
    key = np.concatenate([g['lv'][:, None].astype(np.float64), np.round(g['no'], 2), np.round(g['uv'], 5),
                          g['col'].astype(np.float64)], 1)
    _, first, inverse = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inverse = inverse.ravel()
    lv = g['lv'][first]
    pos, nor, uv, col = g['co'][lv], g['no'][first], g['uv'][first], g['col'][first]
    tri = inverse[g['tri']]
    used = sorted(set(g['tmat'].tolist()))
    subs = [tri[g['tmat'] == m].ravel().astype('<u4') for m in used]
    head = dict(vertexCount=len(lv), indexCounts=[len(s) for s in subs],
                materials=materials or [g['mats'][m] for m in used], skinned=bones is not None,
                min=pos.min(0).tolist(), max=pos.max(0).tolist())
    if meta:
        head.update(meta)
    blob = [pos.astype('<f4').tobytes(), nor.astype('<f4').tobytes(), uv.astype('<f4').tobytes(), col.tobytes()]
    if bones:
        w = g['skin'][lv]
        order = np.argsort(-w, 1)[:, :4]
        top = np.take_along_axis(w, order, 1)
        total = top.sum(1, keepdims=True)
        assert (total > 0).all(), 'ağırlıksız köşe'
        blob += [order.astype(np.uint8).tobytes(), (top / total).astype('<f4').tobytes()]
    blob += [s.tobytes() for s in subs]
    text = json.dumps(head).encode()
    text += b' ' * (-len(text) % 4)
    with open(path, 'wb') as f:
        f.write(b'JART' + struct.pack('<I', len(text)) + text + b''.join(blob))
    print('yazıldı', path.split('/')[-1], 'köşe', len(lv), 'üçgen', len(tri))
    return head


def load(path):
    raw = open(path, 'rb').read()
    n = struct.unpack_from('<I', raw, 4)[0]
    head = json.loads(raw[8:8 + n])
    o = 8 + n
    v = head['vertexCount']

    def take(dtype, count, width):
        nonlocal o
        a = np.frombuffer(raw, dtype, count * width, o).reshape(count, width)
        o += a.nbytes
        return a
    d = dict(head=head, pos=take('<f4', v, 3), nor=take('<f4', v, 3), uv=take('<f4', v, 2), col=take('u1', v, 4))
    if head['skinned']:
        d['bi'] = take('u1', v, 4)
        d['bw'] = take('<f4', v, 4)
    d['subs'] = [take('<u4', c // 3, 3) for c in head['indexCounts']]
    assert o == len(raw)
    return d
