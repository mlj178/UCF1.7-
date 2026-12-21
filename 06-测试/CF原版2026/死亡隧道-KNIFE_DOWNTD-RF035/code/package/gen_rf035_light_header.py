#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Generate C light-position/color table for ucf_mod runtime RF035 point lights."""
import json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
UCF=ROOT.parent.parent/'ucf_mod'
meta=json.loads((ROOT/'work/geometry/map_meta.json').read_text(encoding='utf-8'))
lights=meta['lights']
assert len(lights)==68
lines=['/* Auto-generated from work/geometry/map_meta.json by code/package/gen_rf035_light_header.py. Do not hand edit. */','#pragma once','typedef struct { float x,y,z; float r,g,b; float radius; float brightness; } RfLight;','static const RfLight g_rf035_lights[68] = {']
for l in lights:
    x,y,z=l['position']; c=l['color']; rad=float(l['radius']); br=float(l['brightness'])
    lines.append('  { %.6ff, %.6ff, %.6ff, %.6ff, %.6ff, %.6ff, %.3ff, %.4ff },' % (x,y,z,c[0]/255.0,c[1]/255.0,c[2]/255.0,rad,br))
lines.append('};')
text='\n'.join(lines)+'\n'
(UCF/'src/rf035_lights_data.h').write_text(text,encoding='utf-8')
(ROOT/'work/geometry/rf035_lights_data.h').write_text(text,encoding='utf-8')
print('generated',len(lights),'lights header',len(text),'bytes')
