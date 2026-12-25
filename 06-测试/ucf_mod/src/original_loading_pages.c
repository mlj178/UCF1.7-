/* original_loading_pages.c - original CF(2) loading backgrounds for the two added maps.
 *
 * Each DTX is 1024x1024; the actual page occupies the upper-left 800x600.
 * gen_original_loading_pages.py decoded the original LZMA-wrapped DXT1 data,
 * cropped that page and stored opaque RGB rows bottom-up. Here each page is
 * uploaded as a runtime UnityEngine.Texture2D (RGBA32, no mips, sRGB default)
 * and rooted with a gchandle. plugin.c writes the returned Texture pointers into
 * MapAsset.Map.loadingTex_BL (+0xC) and loadingTex_GR (+0x10) of the injected
 * entry. This mirrors UCF 1.7.1 native MapAsset entries, whose two loading
 * fields reference Texture2D objects of the same 800x600 size.
 *
 * No sharedassets file or other on-disk game asset is modified. Failure returns
 * 0 and leaves the template loading textures inherited by inject_one intact. */
#include "ucf.h"
#include "original_loading_pages.h"
#include "rf035_loading_sewer_gr_rgb.h"
#include "rf035_loading_sewer_bl_rgb.h"
#include "mexico205_loading_dust2_gr_rgb.h"
#include "mexico205_loading_dust2_bl_rgb.h"
#include "storm_loading_gr_rgb.h"
#include "storm_loading_bl_rgb.h"

typedef P (*olp_texctor_t)(P,int,int,int,int,void*);
typedef void (*olp_setpixels_t)(P,P,void*);
typedef void (*olp_apply_t)(P,void*);

typedef struct { int width, height; const unsigned char* rgb; const char* name; } OlpPage;
static const OlpPage g_olpPages[ORIGINAL_LOADING_PAGE_COUNT] = {
  { RF035_LOADING_SEWER_GR_W, RF035_LOADING_SEWER_GR_H, g_rf035_loading_sewer_gr_rgb, "CF(2) LOADINGSEWER_GR for KnifeDownTD035" },
  { RF035_LOADING_SEWER_BL_W, RF035_LOADING_SEWER_BL_H, g_rf035_loading_sewer_bl_rgb, "CF(2) LOADINGSEWER_BL for KnifeDownTD035" },
  { MEXICO205_LOADING_DUST2_GR_W, MEXICO205_LOADING_DUST2_GR_H, g_mexico205_loading_dust2_gr_rgb, "CF(2) LOADINGDUST2_GR for Desert205" },
  { MEXICO205_LOADING_DUST2_BL_W, MEXICO205_LOADING_DUST2_BL_H, g_mexico205_loading_dust2_bl_rgb, "CF(2) LOADINGDUST2_BL for Desert205" },
  { STORM_LOADING_GR_W, STORM_LOADING_GR_H, g_storm_loading_gr_rgb, "storm loading GR for Nano30_Storm" },
  { STORM_LOADING_BL_W, STORM_LOADING_BL_H, g_storm_loading_bl_rgb, "storm loading BL for Nano30_Storm" }
};

static P g_olpTex[ORIGINAL_LOADING_PAGE_COUNT];
static unsigned g_olpHandle[ORIGINAL_LOADING_PAGE_COUNT];

static P olp_create(int index) {
  const OlpPage* pg;
  P tex, colors, texCls, colCls;
  unsigned hc = 0;
  int i, count;
  float* f;
  if (index < 0 || index >= ORIGINAL_LOADING_PAGE_COUNT) return 0;
  if (g_olpTex[index] && uobj_live(g_olpTex[index])) return g_olpTex[index];
  g_olpTex[index] = 0;
  pg = &g_olpPages[index];
  count = pg->width * pg->height;
  if (!x_object_new || !x_array_new || !x_gchandle_new) { elog("original_loading: icall table lacks alloc for %s", pg->name); return 0; }
  texCls = find_cls("UnityEngine", "Texture2D"); colCls = find_cls("UnityEngine", "Color");
  if (!texCls || !colCls) { elog("original_loading: Texture2D/Color class missing for %s", pg->name); return 0; }
  tex = x_object_new(texCls); if (!tex) { elog("original_loading: Texture2D alloc failed for %s", pg->name); return 0; }
  ((olp_texctor_t)RVA(0x3F0D90))(tex, pg->width, pg->height, 4 /*RGBA32*/, 0 /*no mip*/, 0);
  if (!uobj_live(tex)) { elog("original_loading: Texture2D ctor failed for %s (%p)", pg->name, tex); return 0; }
  colors = x_array_new(colCls, (unsigned)count);
  if (!colors) { elog("original_loading: Color[] alloc failed for %s (%d pixels)", pg->name, count); return 0; }
  hc = x_gchandle_new(colors, 0);
  /* UnityEngine.Color[] managed data starts at +0x10, RGBA float32 x4 per pixel.
   * Header rows are already bottom-up for SetPixels; original pages are opaque. */
  f = (float*)((char*)colors + 0x10);
  for (i = 0; i < count; i++) {
    const unsigned char* s = pg->rgb + i * 3;
    f[i * 4 + 0] = (float)s[0] / 255.0f;
    f[i * 4 + 1] = (float)s[1] / 255.0f;
    f[i * 4 + 2] = (float)s[2] / 255.0f;
    f[i * 4 + 3] = 1.0f;
  }
  ((olp_setpixels_t)RVA(0x3F0AA0))(tex, colors, 0); /* Texture2D.SetPixels(Color[]) */
  ((olp_apply_t)RVA(0x3F02C0))(tex, 0);             /* Texture2D.Apply() */
  if (hc && x_gchandle_free) x_gchandle_free((P)hc);
  if (g_olpHandle[index] && x_gchandle_free) x_gchandle_free((P)g_olpHandle[index]);
  g_olpTex[index] = tex;
  g_olpHandle[index] = x_gchandle_new(tex, 0);
  elog("original_loading: %s created %dx%d RGBA32 opaque Texture2D from embedded original page tex=%p", pg->name, pg->width, pg->height, tex);
  return tex;
}

P original_loading_page(int page) {
  return olp_create(page);
}

