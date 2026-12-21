/* mexico205_icon.c - original titled UI/MapIcon card for Desert205 injection.
 * Source: base CF(2) rez/rf192.rez entry UI/MapIcon/LobbyMap12.BIN (203x75 RGBA, caption 沙漠-灰 / 沙漠灰).
 * Pixels embedded bottom-up, converted to Unity Sprite in lobby without depending on scene assets.
 * Failure returns 0; plugin.c then keeps the template icon. RF035 icon stays in rf035_fx.c. */
#include "ucf.h"
#include "mexico205_icon_rgba.h"
typedef struct { float x,y,width,height; } MxRect;
typedef P (*mx_spritecreate_t)(P, MxRect, V2, float, void*);
typedef P (*mx_texctor_t)(P,int,int,int,int,void*);
typedef void (*mx_setpixels_t)(P,P,void*);
typedef void (*mx_apply_t)(P,void*);
static P g_mxIconSprite, g_mxIconTex;
static unsigned g_mxIconHandle, g_mxIconTexHandle;
P mexico205_icon_sprite(void) {
  P tex, colors, sp, colCls, texCls;
  unsigned hc = 0;
  int i, count = MEXICO205_ICON_W * MEXICO205_ICON_H;
  float* f; MxRect rc; V2 pivot;
  if (g_mxIconSprite && uobj_live(g_mxIconSprite)) return g_mxIconSprite;
  g_mxIconSprite = 0;
  if (!x_object_new || !x_array_new || !x_gchandle_new) { elog("mexico205_icon: icall table lacks alloc"); return 0; }
  texCls = find_cls("UnityEngine", "Texture2D"); colCls = find_cls("UnityEngine", "Color");
  if (!texCls || !colCls) { elog("mexico205_icon: Texture2D/Color class missing"); return 0; }
  tex = x_object_new(texCls); if (!tex) { elog("mexico205_icon: Texture2D alloc failed"); return 0; }
  ((mx_texctor_t)RVA(0x3F0D90))(tex, MEXICO205_ICON_W, MEXICO205_ICON_H, 4 /*RGBA32*/, 0 /*no mip*/, 0);
  if (!uobj_live(tex)) { elog("mexico205_icon: Texture2D ctor failed (%p)", tex); return 0; }
  g_mxIconTex = tex; g_mxIconTexHandle = x_gchandle_new(tex, 0);
  colors = x_array_new(colCls, (unsigned)count);
  if (!colors) { elog("mexico205_icon: Color[] alloc failed (%d)", count); return 0; }
  hc = x_gchandle_new(colors, 0);
  f = (float*)((char*)colors + 0x10);
  for (i = 0; i < count; i++) {
    const unsigned char* s = &g_mexico205_icon_rgba[i * 4];
    f[i*4+0] = (float)s[0] / 255.0f; f[i*4+1] = (float)s[1] / 255.0f;
    f[i*4+2] = (float)s[2] / 255.0f; f[i*4+3] = (float)s[3] / 255.0f;
  }
  ((mx_setpixels_t)RVA(0x3F0AA0))(tex, colors, 0);
  ((mx_apply_t)RVA(0x3F02C0))(tex, 0);
  if (hc && x_gchandle_free) x_gchandle_free((P)hc);
  rc.x=0.0f; rc.y=0.0f; rc.width=(float)MEXICO205_ICON_W; rc.height=(float)MEXICO205_ICON_H; pivot.x=0.5f; pivot.y=0.5f;
  sp = ((mx_spritecreate_t)RVA(0x3EC540))(tex, rc, pivot, 100.0f, 0);
  if (!sp || !uobj_live(sp)) { elog("mexico205_icon: Sprite.Create failed (%p)", sp); return 0; }
  g_mxIconSprite = sp; g_mxIconHandle = x_gchandle_new(sp, 0);
  elog("mexico205_icon: original titled LobbyMap12 Sprite created from embedded %dx%d RGBA pixels tex=%p sprite=%p", MEXICO205_ICON_W, MEXICO205_ICON_H, tex, sp);
  return sp;
}
