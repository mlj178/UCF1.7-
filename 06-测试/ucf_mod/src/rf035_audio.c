/* RF035 R10: surface-specific footstep / jump sounds using original UCF SoundManager keys.
 * Native Player.PlayFootStepSound selects a key from groundMatName; custom RF035 collision gives no
 * usable metal/water ground name. While RF035 is active we temporarily redirect two native entry
 * points and call the original Player.Play3dSound facade with original resource keys:
 *   Left/RightFootStepWater, Left/RightFootStepMetal, JumpWater, JumpMetal
 * Original clips/assets are already loaded by the game (no external audio added).
 * Hooks are restored byte-for-byte on scene change / leave; other maps keep native sound behaviour.
 */
#include <windows.h>
#include "ucf.h"

#define R_AUDIO_PLAY3D      0xB52160u   /* Player.Play3dSound(string,int) */
#define R_AUDIO_FOOTSTEP    0xB522C0u   /* Player.PlayFootStepSound(bool) */
#define R_AUDIO_JUMPSOUND   0xB52390u   /* Player.PlayJumpSound(bool isDrop) */

typedef P (*rf_play3d_t)(P thisp, P sndName, int index, void* method);
extern int comp_pos(P comp, V3* out);   /* ucf_unity.c: Component -> transform -> world position */

static int g_rfAudOn, g_rfAudTried;
static unsigned char g_rfAudFootSave[5], g_rfAudJumpSave[5];
static P sLW=0,sRW=0,sLM=0,sRM=0,sLS=0,sRS=0,sJW=0,sJM=0,sJS=0;
static int g_rfAudLogs[4];              /* water, metal, jumpWater, jumpMetal counters */
static int g_rfAudStateLog;             /* last logged surface */

static P aud_str(P* slot, const char* text) {
  if (!*slot && x_string_new) {
    P s=x_string_new(text);
    if (s) { *slot=s; if (x_gchandle_new) x_gchandle_new(s,0); }
  }
  return *slot;
}

static int aud_install_one(unsigned rva, void* target, unsigned char save[5], const char* tag) {
  unsigned char* p=(unsigned char*)RVA(rva);
  DWORD prot=0;
  if (!p || !g_ga) return 0;
  if (!(p[0]==0x55 && p[1]==0x8B && p[2]==0xEC)) {
    elog("rf035_audio: hook %s refused bytes=%02X %02X %02X at RVA %X", tag,p[0],p[1],p[2],rva);
    return 0;
  }
  memcpy(save,p,5);
  if (!VirtualProtect(p,16,PAGE_EXECUTE_READWRITE,&prot)) {
    elog("rf035_audio: hook %s VirtualProtect failed err=%lu",tag,GetLastError()); return 0;
  }
  p[0]=0xE9;
  { int rel=(int)((unsigned char*)target-(p+5)); memcpy(p+1,&rel,4); }
  VirtualProtect(p,16,prot,&prot);
  FlushInstructionCache(GetCurrentProcess(),p,16);
  return 1;
}

static void aud_restore_one(unsigned rva, unsigned char save[5], const char* tag) {
  unsigned char* p=(unsigned char*)RVA(rva);
  DWORD prot=0;
  if (!p || !g_ga) return;
  if (p[0]!=0xE9) return;
  if (VirtualProtect(p,16,PAGE_EXECUTE_READWRITE,&prot)) {
    memcpy(p,save,5); VirtualProtect(p,16,prot,&prot); FlushInstructionCache(GetCurrentProcess(),p,16);
    elog("rf035_audio: hook %s restored native entry",tag);
  }
}

/* Original visible/collision geometry sampled from the DAT (meters, Unity world):
 * water polygrid rectangle under the basin; metal: outer bottom grating (_06), inner hazard rim (_18),
 * upper access deck panels (_14/_06). Everything else uses Stone concrete. */
static int aud_surface(V3 p) {
  const float r=sqrtf(p.x*p.x+p.z*p.z);
  if (p.y>11.0f && p.y<15.2f && p.x>-7.10f && p.x<7.95f && p.z>-7.27f && p.z<7.53f) return 1; /* Water */
  if (p.y>14.0f && p.y<18.2f && r>15.78f && r<17.05f) return 2;                                 /* bottom outer metal grating _06 */
  if (p.y>23.5f && p.y<28.5f && r>6.70f && r<7.90f) return 2;                                   /* lower hazard-trim metal rim _18 */
  if (p.y>164.5f && p.y<171.0f && r>6.70f && r<7.90f) return 2;                                 /* upper metal rim _18 */
  if (p.y>180.0f && p.y<185.5f) {
    if (r>13.70f && r<15.20f) return 2;                                                         /* top outer metal grate _06 */
    if (fabsf(p.z)<9.2f && fabsf(p.x)<14.6f && r>3.4f) return 2;                               /* top access deck panels _14 */
  }
  return 0; /* Stone/concrete default */
}
static const char* aud_name(int surf,int right,int jump) {
  if (jump) return surf==1?"JumpWater":(surf==2?"JumpMetal":"JumpStone");
  if (surf==1) return right?"RightFootStepWater":"LeftFootStepWater";
  if (surf==2) return right?"RightFootStepMetal":"LeftFootStepMetal";
  return right?"RightFootStepStone":"LeftFootStepStone";
}
static P aud_get(int surf,int right,int jump) {
  if (jump) return surf==1?aud_str(&sJW,"JumpWater"):(surf==2?aud_str(&sJM,"JumpMetal"):aud_str(&sJS,"JumpStone"));
  if (surf==1) return right?aud_str(&sRW,"RightFootStepWater"):aud_str(&sLW,"LeftFootStepWater");
  if (surf==2) return right?aud_str(&sRM,"RightFootStepMetal"):aud_str(&sLM,"LeftFootStepMetal");
  return right?aud_str(&sRS,"RightFootStepStone"):aud_str(&sLS,"LeftFootStepStone");
}
static void aud_play(P pl, int surf, int right, int jump) {
  const char* key=aud_name(surf,right,jump); P s=aud_get(surf,right,jump);
  if (!s) { elog("rf035_audio: managed key allocation failed (%s)",key); return; }
  ((rf_play3d_t)RVA(R_AUDIO_PLAY3D))(pl,s,-1,0);
  if (surf>0 && jump && g_rfAudLogs[jump+surf]<3) { g_rfAudLogs[jump+surf]++; elog("rf035_audio: surface=%s action=jump/drop key=%s",surf==1?"Water":"Metal",key); }
}
static void __cdecl rf_audio_foot_hook(P pl, int isRight, void* method) {
  V3 p; int surf;
  (void)method;
  if (!pl) return;
  if (!comp_pos(pl,&p)) { aud_play(pl,0,isRight,0); return; }
  surf=aud_surface(p);
  if (surf!=g_rfAudStateLog || (surf==1 && g_rfAudLogs[0]<4) || (surf==2 && g_rfAudLogs[1]<4)) {
    if (surf==1 && g_rfAudLogs[0]<4) g_rfAudLogs[0]++;
    if (surf==2 && g_rfAudLogs[1]<4) g_rfAudLogs[1]++;
    elog("rf035_audio: surface=%s pos=(%.2f,%.2f,%.2f) foot=%s key=%s",surf==1?"Water":(surf==2?"Metal":"Stone"),p.x,p.y,p.z,isRight?"R":"L",aud_name(surf,isRight,0));
    g_rfAudStateLog=surf;
  }
  aud_play(pl,surf,isRight,0);
}
static void __cdecl rf_audio_jump_hook(P pl, int isDrop, void* method) {
  V3 p; int surf;
  (void)method;
  if (!pl) return;
  if (!comp_pos(pl,&p)) { aud_play(pl,0,0,1); return; }
  surf=aud_surface(p);
  aud_play(pl,surf,0,1);
}
void rf035_audio_enter(void) {
  if (g_rfAudOn) return;
  if (!g_ga || !x_string_new || g_rfAudTried) return;
  g_rfAudTried=1;
  if (!aud_install_one(R_AUDIO_FOOTSTEP,(void*)&rf_audio_foot_hook,g_rfAudFootSave,"FootStep") ||
      !aud_install_one(R_AUDIO_JUMPSOUND,(void*)&rf_audio_jump_hook,g_rfAudJumpSave,"JumpSound")) {
    if (g_rfAudFootSave[0]) aud_restore_one(R_AUDIO_FOOTSTEP,g_rfAudFootSave,"FootStep");
    return;
  }
  g_rfAudOn=1; g_rfAudStateLog=-1;
  elog("rf035_audio: hooks installed FootStep@%X JumpSound@%X; original Water/Metal/Stone keys+clips",R_AUDIO_FOOTSTEP,R_AUDIO_JUMPSOUND);
}
void rf035_audio_leave(void) {
  if (g_rfAudTried && g_rfAudFootSave[0]) aud_restore_one(R_AUDIO_FOOTSTEP,g_rfAudFootSave,"FootStep");
  if (g_rfAudTried && g_rfAudJumpSave[0]) aud_restore_one(R_AUDIO_JUMPSOUND,g_rfAudJumpSave,"JumpSound");
  g_rfAudOn=0; g_rfAudTried=0; g_rfAudStateLog=-1;
}