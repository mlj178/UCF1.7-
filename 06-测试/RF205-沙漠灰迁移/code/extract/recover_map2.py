#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从本机 CF 3.0 外服地图 217 - SANTORIA 的 RF217.rez 找回 RF205 缺失的 map2 贴图并转为 PNG。"""
import argparse
import hashlib
import json
import sys
from pathlib import Path
import rez_unpack
import dtx_to_png

DEFAULT_REZ = Path(r'D:\BaiduNetdiskDownload\《CF》3.0免虚拟机单机一键端\3.0可挑战\218.5.1.1117\可选择\地图\外服地图217 - SANTORIA\RF217.rez')
# 输出名 -> (归档内路径, 期望 MD5 前16, 用途)
RECOVER = {
    'italy_obj_box_001-1': ('MAP2/ITALY_OBJ_BOX_001-1.DTX', '2a8974ab5274d56d', '木板/木箱'),
    'sbox_01': ('MAP2/SBOX_01.DTX', '2e925c43cc3b985a', '绿色金属箱'),
    'sbox_02': ('MAP2/SBOX_02.DTX', '757a73b7429e7211', '绿色金属箱侧板'),
    'tboxtop': ('MAP2/TBOXTOP.DTX', 'c2b6f517d3ce995d', '风化木板顶面'),
}


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--rez', type=Path, default=DEFAULT_REZ)
    ap.add_argument('--out-dir', type=Path, required=True)
    args = ap.parse_args()
    header, _dirs, files = rez_unpack.parse_archive(args.rez)
    by_path = {f['path'].replace('\\', '/').upper(): f for f in files}
    args.out_dir.mkdir(parents=True, exist_ok=True)
    report = []
    with args.rez.open('rb') as fp:
        for name, (arc, expect, use) in RECOVER.items():
            f = by_path.get(arc.upper())
            if not f:
                raise RuntimeError('archive entry missing: ' + arc)
            fp.seek(f['data_offset']); data = fp.read(f['size'])
            md5 = hashlib.md5(data).hexdigest()
            if not md5.startswith(expect):
                raise RuntimeError('%s md5 %s does not start with %s' % (arc, md5, expect))
            img, hdr = dtx_to_png.decode_dtx(data)
            out = args.out_dir / (name + '.png')
            img.save(out)
            rec = {'name': name, 'archive': arc, 'source_rez': str(args.rez), 'dtx_bytes': len(data), 'md5': md5, 'png': str(out), 'size': list(img.size), 'format': hdr.get('bpp'), 'use': use}
            report.append(rec)
            print('%s <- %s  %d B  %dx%d  png=%s' % (name, arc, len(data), img.size[0], img.size[1], out))
    # ALPHA.DTX 只记录用途：16x16 全透明，作为不可见碰撞/遮罩，不作为可见贴图导入。
    alpha = by_path.get('MAP2/ALPHA.DTX')
    alpha_note = None
    if alpha:
        with args.rez.open('rb') as fp:
            fp.seek(alpha['data_offset']); ad = fp.read(alpha['size'])
        aimg, ah = dtx_to_png.decode_dtx(ad)
        ext = aimg.convert('RGBA').getextrema()
        alpha_note = {'archive': 'MAP2/ALPHA.DTX', 'dtx_bytes': len(ad), 'md5': hashlib.md5(ad).hexdigest(), 'size': list(aimg.size), 'alpha_extrema': list(ext[3]), 'action': 'not rendered; routed to collision-only Dirt tag'}
    (args.out_dir / 'recovered_map2.json').write_text(json.dumps({'files': report, 'alpha': alpha_note}, ensure_ascii=False, indent=2), encoding='utf-8')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
