/* storm_icon.c - original CF(2) lobby title icon for hidden map 飓风危城 (Nano30_Storm).
 *
 * Source: base CF(2) rez/rf192.rez entry UI/MapIcon/LobbyMap438.BIN.
 * MAP.CFT row _id=439 maps nano30_storm.dat to UI/MapIcon/LobbyMap438.png.
 * The original 203x75 pixels are stored as BGRA; storm_icon_rgba.h holds the
 * decoded RGBA values in bottom-up row order for UnityEngine.Texture2D.SetPixels.
 * A rooted Sprite is returned to plugin.c, which writes MapAsset.Map.mapIcon(+8)
 * on the hidden map entry. Failure returns 0 and keeps the template icon. */
#include "ucf.h"
#include "storm_icon_rgba.h"
typedef struct { float x, y, width, height; } StRect;
typedef P (*st_spritecreate_t)(P, StRect, V2, float, void*);
typedef P (*st_texctor_t)(P, int, int, int, int, void*);
typedef void (*st_setpixels_t)(P, P, void*);
typedef void (*st_apply_t)(P, void*);
static P g_stIconSprite, g_stIconTex;
static unsigned g_stIconHandle, g_stIconTexHandle;
P storm_icon_sprite(void) {
  P tex, colors, sp, colCls, texCls;
  unsigned hc = 0;
  int i, count = STORM_ICON_W * STORM_ICON_H;
  float* f; StRect rc; V2 pivot;
  if (g_stIconSprite && uobj_live(g_stIconSprite)) return g_stIconSprite;
  g_stIconSprite = 0;
  if (!x_object_new || !x_array_new || !x_gchandle_new) { elog("storm_icon: icall table lacks alloc"); return 0; }
  texCls = find_cls("UnityEngine", "Texture2D"); colCls = find_cls("UnityEngine", "Color");
  if (!texCls || !colCls) { elog("storm_icon: Texture2D/Color class missing"); return 0; }
  tex = x_object_new(texCls); if (!tex) { elog("storm_icon: Texture2D alloc failed"); return 0; }
  ((st_texctor_t)RVA(0x3F0D90))(tex, STORM_ICON_W, STORM_ICON_H, 4 /*RGBA32*/, 0 /*no mip*/, 0);
  if (!uobj_live(tex)) { elog("storm_icon: Texture2D ctor failed (%p)", tex); return 0; }
  g_stIconTex = tex; g_stIconTexHandle = x_gchandle_new(tex, 0);
  colors = x_array_new(colCls, (unsigned)count);
  if (!colors) { elog("storm_icon: Color[] alloc failed (%d)", count); return 0; }
  hc = x_gchandle_new(colors, 0);
  f = (float*)((char*)colors + 0x10);
  for (i = 0; i < count; i++) {
    const unsigned char* s = &g_storm_icon_rgba[i * 4];
    f[i*4+0] = (float)s[0] / 255.0f; f[i*4+1] = (float)s[1] / 255.0f;
    f[i*4+2] = (float)s[2] / 255.0f; f[i*4+3] = (float)s[3] / 255.0f;
  }
  ((st_setpixels_t)RVA(0x3F0AA0))(tex, colors, 0);
  ((st_apply_t)RVA(0x3F02C0))(tex, 0);
  if (hc && x_gchandle_free) x_gchandle_free((P)hc);
  rc.x = 0.0f; rc.y = 0.0f; rc.width = (float)STORM_ICON_W; rc.height = (float)STORM_ICON_H; pivot.x = 0.5f; pivot.y = 0.5f;
  sp = ((st_spritecreate_t)RVA(0x3EC540))(tex, rc, pivot, 100.0f, 0);
  if (!sp || !uobj_live(sp)) { elog("storm_icon: Sprite.Create failed (%p)", sp); return 0; }
  g_stIconSprite = sp; g_stIconHandle = x_gchandle_new(sp, 0);
  elog("storm_icon: original titled LobbyMap438 Sprite created from embedded %dx%d RGBA pixels tex=%p sprite=%p", STORM_ICON_W, STORM_ICON_H, tex, sp);
  return sp;
}

