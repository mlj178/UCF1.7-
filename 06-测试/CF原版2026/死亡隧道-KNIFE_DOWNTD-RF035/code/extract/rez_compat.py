#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""RF205 REZ 解包脚本：LithTech RezMgr v1 + CF 加密目录表。"""
import argparse
import hashlib
import json
import struct
import sys
from pathlib import Path

KEYS = bytes.fromhex(
    "f0f09d090a66ad6a851dfd3f5123e7f3b10e78ecd1507b6b173f61c5790c57321af3b86b68de2a5f01ba983a99c0540224f7"
    "9b098723c46f0e6c44fadbfbe885abc2653c0ec493f66d0b8ad6118de38f71525d6efcfd2982b01d1311ae5cd5a91bf8cefc"
    "799c5ad6cefd0c64ca601612315b083acf043eea23dc28fa20a5c0b821735e6c6a2b31e96dbd9a73114cb1433a8e28cedc9b"
    "d431cf771de49f8a8b0ab24ec08ddd740b56cfb7eed574a7b51ba1a985cb4568ff1f59fbcd42daff593705e7dc9e12bd1b87"
    "bb97029ac20466d3bea72c11664e10bda8b354c2c0398d1791dae021868ad324374a10130a3845e226c666c0de739b53e22d"
    "0a577eacc9c40c0433d5fa9fe5158afd95cf9a571602b281be398c3a726a6f348a2f840eee966d8083bc6a0245843a1c49a0"
    "01b7da2c7696ff1d8e49a7caf5d6b0bd7f512125eaacb71516f624d70e5427960decd496c900334d43838c7b595e96af5fac"
    "c34af923fc627bfff5b90c916a01cdc987bb43fca4e7490db5c7c35a95f75291781d52c4bc635ae46a117bff8d728e64b553"
    "b807dd4e7f4df43599964ac6c6b720f6eba9a118afa77707e20b49bae112605541dda82103e55b8f811e8d8b6a11e06ff92f"
    "96c1ba8e4d0606629ae89266ccfb347b114234bc3ddc633e7af72cd41960f5f3c5e1f91d5fb4efefba4eb1357bbd261d61d0"
    "b0f42c6564846bfb3c746de193d298362a185ffae2e1237c8c932e53ee40232c56f3fbb3ecbcfac706a6c04bcce8bbc14c84"
    "410167a28f43b2d6eab6a4a021f7455ebc8e9ff203cc3b5f3536d49118c39ea6363244e0fab2f191ef1f9d396610da18c2fe"
    "66739fbac8d22c7b236ad9bd9e02b2357e879e1b589ac10670493d9ab4469f4d67cb2a82dc754a327050686e0a5c65f25ec4"
    "f60e34042324f34b30f3b24e260207c83d54e5fb6fb4b05e71d8e1b944926902bb5c162416703efd09bdf2d269e7ee74b3a1"
    "925ac0991af2dd3a625e817d66f0e914ca8fdd24a65ad4d8d3b8bb03031da619d1c69eba25a8d8160bcf8d5c5b78b9886019"
    "fbb8c1a0d965f324af9f6a4f72acd2b3ac2f875ccb2b9ad01c188fc7a74726d632e5684aa5c4317c16448cd8b08c01d6cd51"
    "372b627b0f6620d8884b6c23ab1c84a2af150195ac6203bb0fc23c290f2422b96b728646a6d6cb060eb0042cbd7e3529edfe"
    "f9b9c1bcc90ad85b2f33e9d00f3e9acc630ce0a3914a25e1a9b36bd2c6f2ba41d5510faefb7c0f30e49abe5036f97a17628e"
    "7b94238c150cd548022bfbb6eb5b22be759e6a991a0df690fc577943016f2fcd74ab74f5659d43bb13ded56d9708a99e112e"
    "2a29a0fd3f8452dbfbb46730b3080b2db7eeda41ed1c6a7f984f144575d442448c34864fd928af101e2522f71ac0bea05d1e"
    "7ce30fbe17e4c5d5f94dd07fa7"
)


def decode_table(buf: bytes, file_offset: int) -> bytes:
    """按 CF RezCrypto 规则解密目录表：value = (key ^ ~value) + 73。"""
    out = bytearray(len(buf))
    klen = len(KEYS)
    pos = file_offset
    for i, b in enumerate(buf):
        v = KEYS[pos % klen] ^ (~b & 0xff)
        v = (v + 73) & 0xff
        out[i] = v
        pos += 1
    return bytes(out)


def read_header(fp):
    fp.seek(0)
    head = fp.read(168)
    if len(head) < 168:
        raise ValueError('file too small for REZ header')
    if head[0] != 0x0D or head[1] != 0x0A:
        raise ValueError('not a REZ file (missing CR LF signature)')
    file_type = head[2:62].decode('latin1').rstrip('\x00 ').strip()
    if not file_type.startswith('RezMgr Version'):
        raise ValueError('unexpected REZ file type: ' + file_type)
    version = struct.unpack_from('<i', head, 127)[0]
    root_pos = struct.unpack_from('<i', head, 131)[0]
    root_size = struct.unpack_from('<i', head, 135)[0]
    if version != 1:
        raise ValueError('unsupported REZ version: %d' % version)
    return {'file_type': file_type, 'version': version, 'root_dir_pos': root_pos, 'root_dir_size': root_size}


def parse_archive(rez_path: Path):
    files = []
    dirs = []
    with rez_path.open('rb') as fp:
        file_len = rez_path.stat().st_size
        header = read_header(fp)
        seen = set()

        def parse_range(offset, size, prefix):
            if size <= 0:
                return
            key = (offset, size)
            if key in seen:
                return
            seen.add(key)
            if offset < 0 or offset + size > file_len:
                raise ValueError('range outside file: %s' % (key,))
            fp.seek(offset)
            raw = fp.read(size)
            buf = decode_table(raw, offset)
            p = 0
            while p + 4 <= len(buf):
                tag = struct.unpack_from('<i', buf, p)[0]
                p += 4
                if tag == 0:
                    if p + 28 > len(buf):
                        break
                    data_offset, file_size, time_id, obj_id = struct.unpack_from('<iiii', buf, p)
                    p += 16
                    ext_raw = buf[p:p + 4].decode('latin1').rstrip('\x00 ')
                    p += 4
                    ext = ext_raw[::-1]
                    _unknown = struct.unpack_from('<i', buf, p)[0]
                    p += 4
                    name_len = struct.unpack_from('<i', buf, p)[0]
                    p += 4
                    if name_len < 0 or p + name_len + 34 > len(buf):
                        break
                    name = buf[p:p + name_len].decode('latin1')
                    p += name_len
                    p += 2
                    stored_md5 = buf[p:p + 32].decode('latin1')
                    p += 32
                    fname = name + ('.' + ext if ext else '')
                    rel = (prefix + '/' + fname) if prefix else fname
                    files.append({
                        'path': rel,
                        'data_offset': data_offset,
                        'size': file_size,
                        'time_id': time_id,
                        'id': obj_id,
                        'extension': ext,
                        'stored_md5': stored_md5.lower(),
                    })
                elif tag == 1:
                    if p + 12 > len(buf):
                        break
                    table_offset, table_size, _unknown = struct.unpack_from('<iii', buf, p)
                    p += 12
                    name_len = struct.unpack_from('<i', buf, p)[0]
                    p += 4
                    if name_len < 0 or p + name_len + 1 > len(buf):
                        break
                    name = buf[p:p + name_len].decode('latin1')
                    p += name_len + 1
                    new_prefix = (prefix + '/' + name) if prefix else name
                    dirs.append(new_prefix)
                    parse_range(table_offset, table_size, new_prefix)
                else:
                    break
        parse_range(header['root_dir_pos'], header['root_dir_size'], '')
    return header, dirs, files


def extract(rez_path: Path, out_dir: Path, manifest_path: Path | None):
    header, dirs, files = parse_archive(rez_path)
    out_dir.mkdir(parents=True, exist_ok=True)
    results = []
    bad = []
    with rez_path.open('rb') as fp:
        for f in files:
            target = out_dir / f['path']
            target.parent.mkdir(parents=True, exist_ok=True)
            if f['data_offset'] < 0 or f['data_offset'] + f['size'] > rez_path.stat().st_size:
                bad.append({'path': f['path'], 'reason': 'data range outside file'})
                continue
            fp.seek(f['data_offset'])
            data = fp.read(f['size'])
            if len(data) != f['size']:
                bad.append({'path': f['path'], 'reason': 'short read'})
                continue
            target.write_bytes(data)
            actual_md5 = hashlib.md5(data).hexdigest()
            f['actual_md5'] = actual_md5
            f['md5_ok'] = (actual_md5 == f['stored_md5'])
            results.append(f)
    summary = {
        'source_rez': str(rez_path),
        'source_size': rez_path.stat().st_size,
        'header': header,
        'directory_count': len(dirs),
        'file_count': len(files),
        'extracted_count': len(results),
        'total_bytes': sum(f['size'] for f in results),
        'md5_mismatch': [f['path'] for f in results if not f.get('md5_ok')],
        'bad': bad,
        'files': [{k: f[k] for k in ('path','size','extension','stored_md5','data_offset','time_id','id','md5_ok')} for f in results],
    }
    if manifest_path is not None:
        manifest_path.parent.mkdir(parents=True, exist_ok=True)
        manifest_path.write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding='utf-8')
    return summary


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('rez', type=Path, help='RF205.REZ 路径')
    ap.add_argument('out_dir', type=Path, help='解包输出目录')
    ap.add_argument('--manifest', type=Path, default=None, help='输出清单 JSON 路径')
    args = ap.parse_args()
    summary = extract(args.rez, args.out_dir, args.manifest)
    print('extracted: %d / %d files, %d dirs, %d bytes' % (summary['extracted_count'], summary['file_count'], summary['directory_count'], summary['total_bytes']))
    if summary['md5_mismatch']:
        print('MD5 mismatch: %d' % len(summary['md5_mismatch']), file=sys.stderr)
    if summary['bad']:
        print('bad entries: %d' % len(summary['bad']), file=sys.stderr)
    return 0 if not summary['bad'] and not summary['md5_mismatch'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
