#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Embed original titled UI/MapIcon card (rf192.rez: LobbyMap61.BIN, 203x75 RGBA) bottom-up for Unity SetPixels."""
from pathlib import Path
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]; UCF=ROOT.parent.parent/'ucf_mod'
SRC=ROOT/'work/reference/rez_mapicon/LobbyMap61_死亡隧道.png'
im=Image.open(SRC).convert('RGBA'); assert im.size==(203,75), im.size
w,h=im.size; px=list(im.get_flattened_data()); assert len(px)==w*h
rows=[px[y*w:(y+1)*w] for y in range(h)]
flat=[c for row in reversed(rows) for p in row for c in p]; assert len(flat)==w*h*4
out=['/* Auto-generated from original rf192.rez UI/MapIcon/LobbyMap61.BIN titled death-tunnel card by code/package/gen_rf035_icon_header.py. */','#pragma once','#define RF035_ICON_W %d'%w,'#define RF035_ICON_H %d'%h,'static const unsigned char g_rf035_icon_rgba[%d] = {'%len(flat)]
for i in range(0,len(flat),32): out.append(','.join(str(x) for x in flat[i:i+32])+',')
out.append('};'); text='\n'.join(out)+'\n'
(UCF/'src/rf035_icon_rgba.h').write_text(text,encoding='ascii'); (ROOT/'work/reference/rf035_icon_rgba.h').write_text(text,encoding='ascii'); print('generated',len(flat),'bytes header',len(text),'dims',w,h)
