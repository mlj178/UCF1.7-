#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R15 原版资料提取：烘焙光页、顶点法线/颜色、原版小地图对照素材。只读 CF(2)。"""
import sys, os, json, struct, hashlib
from pathlib import Path
import numpy as np
from PIL import Image
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import dat_light

def decode_lightanim(payload, w, h):
    i = 0; out = bytearray()
    while i < len(payload):
        c = payload[i]; i += 1
        if c & 0x80:
            n = (c & 0x7f) + 1; out += payload[i:i+3] * n; i += 3
        else:
            n = c + 1; out += payload[i:i+3*n]; i += 3*n
    if len(out) != w*h*3: raise ValueError("lightanim decoded %d expected %d" % (len(out), w*h*3))
    return np.frombuffer(out, np.uint8).reshape(h, w, 3)

def main():
    raw = (ROOT / "work/extracted/raw/KNIFE_DOWNTD.DAT").read_bytes()
    full = dat_light.parse_full(raw)
    out = ROOT / "work/original_light"; pages = out / "pages"; pages.mkdir(parents=True, exist_ok=True)
    records = []
    for ni, n in enumerate(full["nodes"][:15]):
        cur = 0
        for s in n["sections"]:
            tris = n["triangles"][cur:cur+s["triangle_count"]]; cur += s["triangle_count"]
            if s["texture0"] != "LightAnim_BASE": continue
            a = decode_lightanim(s["lm_data"], s["lm_w"], s["lm_h"])
            name = "rn%02d_s%02d.png" % (ni+1, s["index"]); Image.fromarray(a).save(pages / name)
            records.append({"node": ni+1, "section": s["index"], "width": s["lm_w"], "height": s["lm_h"], "bytes": len(s["lm_data"]), "triangles": len(tris), "mean_rgb": [round(float(x),2) for x in a.mean(axis=(0,1))], "min": int(a.min()), "max": int(a.max()), "png": "pages/"+name})
    report = {"format": "LightAnim_BASE / shader 2", "codec": "control byte c: bit7 repeat ((c&127)+1) RGB triples; else literal (c+1) RGB triples", "pages": len(records), "total_payload_bytes": sum(r["bytes"] for r in records), "records": records}
    (out / "lightanim_report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    # original MiniMap61 decoded RGBA + dark preview
    sys.path.insert(0, str(HERE)); import rez_compat, zstandard
    p = Path(r"D:\Program Files\CF(2)\rez\rf192.rez"); h, ds, es = rez_compat.parse_archive(p); e = next(x for x in es if x["path"].lower().endswith("minimap61.bin"))
    with p.open("rb") as f: f.seek(e["data_offset"]); b = f.read(e["size"])
    w, hh, ch, n = struct.unpack_from("<4I", b, 0); rawim = zstandard.ZstdDecompressor().decompress(b[16:], max_output_size=w*hh*ch)
    im = Image.frombytes("RGBA", (w, hh), rawim, "raw", "RGBA", 0, 1)
    od = ROOT / "work/reference/original"; od.mkdir(parents=True, exist_ok=True); im.save(od / "MiniMap61_original_RGBA.png")
    bg = Image.new("RGBA", im.size, (20,26,36,255)); bg.alpha_composite(im); bg.convert("RGB").save(od / "MiniMap61_original_on_dark.png")
    print("decoded pages", len(records), "payload", report["total_payload_bytes"], "minimap", w, hh, "RGBA", len(rawim))
if __name__ == "__main__": main()