#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""RF035 原始渲染区深度读取：保留 LightAnim 压缩数据、顶点附加字段和三角形附加字段。"""
import struct
from pathlib import Path
import sys
HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path: sys.path.insert(0, str(HERE))
import dat_base

def parse_full(data: bytes):
    """按 dat_base 已验证的游标顺序读取，额外保存被跳过的原始字节。"""
    r = dat_base.DatReader(data, struct.unpack_from("<I", data, 24)[0])
    def rstr(): return r.rstr()
    def node(name):
        center = [r.f32() for _ in range(6)]
        sections = []
        for i in range(r.u32()):
            t0 = r.rstr(); t1 = r.rstr(); shader = r.data[r.pos]; r.pos += 1
            tri_count = r.u32(); tex_effect = r.rstr(); w = r.u32(); h = r.u32(); size = r.u32()
            off = r.pos; payload = r.data[off:off + size]; r.pos += size
            sections.append({"index": i, "texture0": t0, "texture1": t1, "shader": shader, "triangle_count": tri_count, "tex_effect": tex_effect, "lm_w": w, "lm_h": h, "lm_size": size, "lm_offset": off, "lm_data": payload})
        vc = r.u32(); vertices = []
        for i in range(vc):
            pos = r.pos; raw = r.data[pos:pos + 68]; r.pos += 68
            x, y, z, u, v = struct.unpack_from("<5f", raw, 0)
            vertices.append({"xyzuv": [x, y, z, u, v], "tail": raw[20:], "offset": pos})
        tc = r.u32(); triangles = []
        for i in range(tc):
            pos = r.pos; raw = r.data[pos:pos + 16]; r.pos += 16
            a, b, c, poly = struct.unpack_from("<4I", raw, 0)
            triangles.append({"abc": [a, b, c], "poly": poly, "tail": b"", "offset": pos})
        for _ in range(r.u32()):
            cnt = r.data[r.pos]; r.pos += 1 + cnt * 12 + 16
        for _ in range(r.u32()):
            cnt = r.data[r.pos]; r.pos += 1 + cnt * 12 + 20
        light_groups = []
        for _ in range(r.u32()):
            gname = r.rstr(); ghead = r.data[r.pos:r.pos + 12]; r.pos += 12
            isz = r.u32(); ints = r.data[r.pos:r.pos + isz]; r.pos += isz
            slms = []
            for _ in range(r.u32()):
                subs = []
                for _ in range(r.u32()):
                    subhead = r.data[r.pos:r.pos + 16]; r.pos += 16
                    dl = r.u32(); subdata = r.data[r.pos:r.pos + dl]; r.pos += dl
                    subs.append({"head": subhead, "data": subdata})
                slms.append(subs)
            light_groups.append({"name": gname, "head": ghead, "intensity": ints, "sections": slms})
        child = r.data[r.pos:r.pos + 9]; r.pos += 9
        return {"name": name, "center_half": center, "sections": sections, "vertices": vertices, "triangles": triangles, "light_groups": light_groups, "child": child}
    nodes = [node("RenderNode %d" % (i + 1)) for i in range(r.u32())]
    wms = []
    for _ in range(r.u32()):
        name = r.rstr(); ns = []
        for j in range(r.u32()): ns.append(node(name + " #%d" % (j + 1)))
        r.pos += 4; wms.append({"name": name, "nodes": ns})
    world_groups = []
    for _ in range(r.u32()):
        gname = r.rstr(); head = r.data[r.pos:r.pos + 24]; r.pos += 24
        sx, sy, sz = r.f32(), r.f32(), r.f32()
        size = int(round(sx)) * int(round(sy)) * int(round(sz)); vals = r.data[r.pos:r.pos + size]; r.pos += size
        world_groups.append({"name": gname, "head": head, "dims": [sx, sy, sz], "data": vals})
    if r.pos != len(data): raise ValueError("render parse ended at %d len %d" % (r.pos, len(data)))
    return {"nodes": nodes, "world_models": wms, "world_groups": world_groups}

if __name__ == "__main__":
    raw = Path(sys.argv[1]).read_bytes(); full = parse_full(raw)
    print("nodes", len(full["nodes"]), "world models", [(w["name"], len(w["nodes"])) for w in full["world_models"]], "world groups", len(full["world_groups"]))
    for i, n in enumerate(full["nodes"][:2]):
        print(n["name"], "center_half", n["center_half"])
        for s in n["sections"]:
            if s["texture0"] == "LightAnim_BASE": print("  LM", s["index"], s["lm_w"], s["lm_h"], s["lm_size"], s["lm_data"][:32].hex())
        v = n["vertices"][0]; print("  vertex", v["xyzuv"], "tail hex", v["tail"].hex())
        t = n["triangles"][0]; print("  tri", t["abc"], t["poly"], "tail", t["tail"].hex())
        print("  light groups", [(g["name"], len(g["intensity"]), len(g["sections"])) for g in n["light_groups"]])