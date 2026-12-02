/* ucf_guard.c - 内存可读性探测、崩溃现场（VEH）、GC 根、日志
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ucf_guard.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */

static int g_vehOn;

static P g_rootObj[ROOTS_MAX];

static P g_rootH[ROOTS_MAX];

/* ---- 本文件内部用的前置声明 ---- */
static void log_ring_push(const char* s);
static unsigned mod_off(const void* a, const char** nmOut, int needCode);
static int safe_name(P k, char* out, int cap);
static void probe_obj(const char* tag, P p);
static LONG CALLBACK ed_veh(EXCEPTION_POINTERS* ep);


/* UnityEngine.Object.m_CachedPtr (+0x8) is cleared when the native object is
 * destroyed.  Touching a destroyed component from native code raises a managed
 * MissingReferenceException; IL2CPP cannot unwind into C, so it aborts. */
int uobj_live(P o) { return o && *(P*)((char*)o + 0x8) != 0; }

/* Conservative readability probe.  Any mangled pointer inside the il2cpp heap
 * turns a plain dereference into an access violation, and IL2CPP cannot unwind
 * back into C - the game just disappears.  Walk the page tables first.
 * 2026-11-16: Ctrl+V crashed at 'mov (%ebx),%ecx' in read_nav (crash.dmp
 * 0x68985C60): a PointNode's connections array had a garbage length and the
 * scan walked 40k entries past it into an uncommitted page. */
int mem_ok(const void* p, size_t n) {
  MEMORY_BASIC_INFORMATION mbi;
  const char* q = (const char*)p;
  size_t left = n;
  if (!p || !n) return 0;
  while (left) {
    size_t avail;
    if (!VirtualQuery((LPCVOID)q, &mbi, sizeof(mbi))) return 0;
    if (mbi.State != MEM_COMMIT) return 0;
    if (mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) return 0;
    avail = (size_t)((const char*)mbi.BaseAddress + mbi.RegionSize - q);
    if (avail > left) avail = left;
    left -= avail;
    q += avail;
  }
  return 1;
}

static void log_ring_push(const char* s) {
  int i = g_ringN % LOG_RING, n = 0;
  while (s[n] && n < (int)sizeof(g_ring[0]) - 1) { g_ring[i][n] = s[n]; n++; }
  g_ring[i][n] = 0;
  g_ringN++;
}
void elog(const char* fmt, ...) {
  char buf[512];
  va_list ap;
  va_start(ap, fmt);
  vsnprintf(buf, sizeof buf, fmt, ap);
  va_end(ap);
  if (g_log[0]) {
    FILE* f = fopen(g_log, "a");
    if (f) {
      SYSTEMTIME st;
      GetLocalTime(&st);
      fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d [edit] %s\n",
              st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond, buf);
      fclose(f);
    }
  }
  log_ring_push(buf);
}

/* ---------------- 崩溃现场记录（VEH）---------------------------------------
 * 2026-11-17 10:22/10:23 两次闪退都落在 GameAssembly.dll+0x1290b1/c1，
 * 崩溃线程栈上一个 ucf_mod 帧都没有 —— 说明崩的是游戏代码，但很可能是我们之
 * 前放进去的对象/数据触发的。这里挂一个向量异常处理：崩的瞬间把「异常地址、
 * 读取/写入哪个地址、栈上所有落在模块里的返回地址、以及最近 24 条日志」写进
 * ucf_mod.log，下次再崩就能直接看到是谁调用的。只记录，不改变异常走向。
 * ---------------------------------------------------------------------- */
static unsigned mod_off(const void* a, const char** nmOut, int needCode) {
  static const char* names[] = { "GameAssembly.dll", "UnityPlayer.dll", "ucf_mod.dll" };
  int i;
  for (i = 0; i < 3; i++) {
    HMODULE h = GetModuleHandleA(names[i]);
    const unsigned char* base;
    const IMAGE_DOS_HEADER* dos;
    const IMAGE_NT_HEADERS* nt;
    unsigned size, off;
    if (!h) continue;
    base = (const unsigned char*)h;
    dos = (const IMAGE_DOS_HEADER*)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) continue;
    nt = (const IMAGE_NT_HEADERS*)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) continue;
    size = nt->OptionalHeader.SizeOfImage;
    if ((const unsigned char*)a < base || (const unsigned char*)a >= base + size) continue;
    off = (unsigned)((const unsigned char*)a - base);
    if (needCode) {
      /* 只认可执行节里的地址。不检查的话 .rdata 里的常数也会被当成返回地址，
       * 10:35 那次的日志里整串 UnityPlayer+0x1478f74 就是这种假帧，把真栈淹了。 */
      const IMAGE_SECTION_HEADER* s = IMAGE_FIRST_SECTION(nt);
      int k, ok = 0;
      for (k = 0; k < nt->FileHeader.NumberOfSections; k++, s++) {
        unsigned va = s->VirtualAddress;
        unsigned vs = s->Misc.VirtualSize ? s->Misc.VirtualSize : s->SizeOfRawData;
        if (off < va || off >= va + vs) continue;
        if (s->Characteristics & IMAGE_SCN_MEM_EXECUTE) ok = 1;
        break;
      }
      if (!ok) continue;
    }
    *nmOut = names[i];
    return off;
  }
  *nmOut = 0;
  return 0;
}

/* 只读「已提交且可读」的内存：VEH 里绝不能因为自己再崩一次而递归 */
int safe_rd(const void* p, void* out, unsigned n) {
  MEMORY_BASIC_INFORMATION mbi;
  if (!p) return 0;
  if (VirtualQuery(p, &mbi, sizeof mbi) != sizeof mbi) return 0;
  if (mbi.State != MEM_COMMIT) return 0;
  if (mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) return 0;
  if ((const unsigned char*)p + n > (const unsigned char*)mbi.BaseAddress + mbi.RegionSize) return 0;
  memcpy(out, p, n);
  return 1;
}

/* ---- 崩溃现场：把「正在被走查的那个对象/数组」也打出来 --------------------
 * 2026-11-17 的五次闪退（10:22 / 10:23 / 10:35 / 11:32 / 11:33）全部停在
 * GameAssembly+0x1290b1 / 0x1290c1，调用链固定为
 *   il2cpp_unity_liveness_calculation_from_statics/root -> 0x144217 -> 0x14458a
 *   -> 0x1441dc -> 0x1290a0
 * 这不是 GC 写屏障（真正的写屏障在 GameAssembly+0x14cd80），而是 Unity 在
 * Resources.UnloadUnusedAssets() 里做的「托管对象存活判定」：它把对象/数组
 * 里的每个槽位当引用逐层走查，走查前先读 obj->klass（+0x1290b1 就是那条
 * mov (%ebx),%eax）。所以 ebx 是「被当成对象」的那个值，edi-0x10 是它所在的
 * 数组/容器。把数组的类名、长度、前 8 个槽位和槽位的类名写进日志，就能直接
 * 看出是谁往引用数组里写了非对象数据。
 * ---------------------------------------------------------------------- */
/* Il2CppClass{image@0, gc_desc@4, name@8, namespaze@0xc, ...} -> 取类名 */
/* il2cpp 的 Il2CppClass 是**运行时分配**的（不在 GameAssembly.dll 里），
 * 所以不能用「指针落在模块内」来判断。改成看结构：
 *   +0x08 name(可读的 ASCII 串)  +0x16 byval_arg.type(1..0x1e)
 * 这两条同时成立才当成类对象。 */
int looks_like_class(P k) {
  P nm = 0;
  unsigned char ty = 0;
  char c = 0;
  int i, ok = 0;
  if (!k) return 0;
  if (!safe_rd((const void*)((char*)k + 8), &nm, 4) || !nm) return 0;
  if (!safe_rd((const void*)((char*)k + 0x16), &ty, 1)) return 0;
  if (ty < 1 || ty > 0x1E) return 0;
  for (i = 0; i < 32; i++) {
    if (!safe_rd((const char*)nm + i, &c, 1)) return 0;
    if (!c) { ok = (i > 0); break; }
    if ((unsigned char)c < 0x20 || (unsigned char)c > 0x7e) return 0;
  }
  return ok;
}

static int safe_name(P k, char* out, int cap) {
  char* s = 0;
  int i;
  out[0] = 0;
  if (!looks_like_class(k)) return 0;
  if (!safe_rd((const void*)((char*)k + 8), &s, 4) || !s) return 0;
  /* 逐字节读：字符串正好压在页尾时，一次性读满 cap 会失败 */
  for (i = 0; i < cap - 1; i++) {
    char ch;
    if (!safe_rd((const char*)s + i, &ch, 1)) break;
    if (!ch) break;
    if ((unsigned char)ch < 0x20 || (unsigned char)ch > 0x7e) { out[0] = 0; return 0; }
    out[i] = ch;
  }
  out[i] = 0;
  return out[0] != 0;
}

static void probe_obj(const char* tag, P p) {
  P k = 0;
  char nm[64];
  if (!p) { elog("!!! %s %08x", tag, (unsigned)p); return; }
  if (!safe_rd((const void*)p, &k, 4)) { elog("!!! %s %08x (unmapped)", tag, (unsigned)p); return; }
  if (safe_name(k, nm, sizeof nm)) elog("!!! %s %08x klass=%08x '%s'", tag, (unsigned)p, (unsigned)k, nm);
  else elog("!!! %s %08x klass=%08x (?)", tag, (unsigned)p, (unsigned)k);
}

void probe_arr(const char* tag, P arr) {
  P k = 0, ek = 0;
  char nm[80], en[80];
  int n = 0, i;
  unsigned raw[16];
  if (!arr) return;
  if (!safe_rd(arr, &k, 4)) { elog("!!! %s %08x (unmapped)", tag, (unsigned)arr); return; }
  safe_rd((char*)arr + 0xC, &n, 4);
  if (!safe_name(k, nm, sizeof nm)) strcpy(nm, "?");
  en[0] = 0;
  if (k && safe_rd((char*)k + 0x20, &ek, 4) && safe_name(ek, en, sizeof en))
    elog("!!! %s %08x len=%d klass=%08x '%s' elem='%s'", tag, (unsigned)arr, n, (unsigned)k, nm, en);
  else
    elog("!!! %s %08x len=%d klass=%08x '%s'", tag, (unsigned)arr, n, (unsigned)k, nm);
  if (safe_rd((char*)arr + 0x10, raw, sizeof raw)) {
    elog("!!!   raw %08x %08x %08x %08x %08x %08x %08x %08x",
         raw[0], raw[1], raw[2], raw[3], raw[4], raw[5], raw[6], raw[7]);
  }
  for (i = 0; i < 8 && i < n; i++) {
    P v = 0;
    P ek = 0;
    char en[64];
    if (!safe_rd((char*)arr + 0x10 + i * 4, &v, 4)) { elog("!!!   [%d] unmapped", i); break; }
    if (!v) { elog("!!!   [%d] null", i); continue; }
    if (safe_rd((const void*)v, &ek, 4) && safe_name(ek, en, sizeof en))
      elog("!!!   [%d] %08x klass=%08x '%s'", i, (unsigned)v, (unsigned)ek, en);
    else
      elog("!!!   [%d] %08x (not an object)", i, (unsigned)v);
  }
}

static LONG CALLBACK ed_veh(EXCEPTION_POINTERS* ep) {
  CONTEXT* c = ep->ContextRecord;
  const void* ex = (const void*)ep->ExceptionRecord->ExceptionAddress;
  const char* nm = "?";
  unsigned off;
  unsigned code = (unsigned)ep->ExceptionRecord->ExceptionCode;
  int i;

  /* 这些不是崩溃，是正常控制流：
   *   0x406D1388 RaiseException+SetThreadName（il2cpp/Unity 起线程时必发），
   *   0xE06D7363 C++ throw，0x40080201 WinRT originate，
   *   0x4001xxxx 整段是调试器异常（0x40010006 = OutputDebugString / DBG_PRINTEXCEPTION_C，
   *   0x4001000A = 宽字符版）。Unity 打日志就会发，上一版没滤掉，一次进图刷了上万行。 */
  if (code == 0x406D1388 || code == 0xE06D7363 || code == 0x40080201 ||
      (code & 0xFFFF0000u) == 0x40010000u) return EXCEPTION_CONTINUE_SEARCH;

  off = mod_off(ex, &nm, 0);
  elog("!!! crash code=0x%08x at %p (%s+0x%x)", code, ex, nm ? nm : "?", off);
  if (code == EXCEPTION_ACCESS_VIOLATION && ep->ExceptionRecord->NumberParameters >= 2) {
    elog("!!! access %s at 0x%08x",
         ep->ExceptionRecord->ExceptionInformation[0] ? "write" : "read",
         (unsigned)ep->ExceptionRecord->ExceptionInformation[1]);
  }
  if (c) {
    unsigned sp = (unsigned)c->Esp, bp = (unsigned)c->Ebp;
    unsigned char buf[8];
    /* 寄存器：崩溃时那个坏指针通常还躺在 esi/edi/ebx 里，这是最值钱的一行 */
    elog("!!! reg eax=%08x ebx=%08x ecx=%08x edx=%08x esi=%08x edi=%08x ebp=%08x esp=%08x",
         (unsigned)c->Eax, (unsigned)c->Ebx, (unsigned)c->Ecx, (unsigned)c->Edx,
         (unsigned)c->Esi, (unsigned)c->Edi, bp, sp);
    /* 存活判定走查（0x1290a0）：ebx = 被当成对象解引用的值，edi-0x10 = 它所在的数组/容器。
     * 这是判断「谁往引用数组里写了非对象数据」最直接的证据。 */
    if (code == EXCEPTION_ACCESS_VIOLATION && nm && !strcmp(nm, "GameAssembly.dll") &&
        off >= 0x129090 && off <= 0x1290d0) {
      probe_obj("walk-obj(ebx)", (P)c->Ebx);
      probe_arr("walk-array(edi-0x10)", (P)((char*)c->Edi - 0x10));
      if (bp) {
        unsigned owner = 0;
        if (safe_rd((const void*)(bp + 0xc), &owner, 4)) probe_obj("walk-owner(ebp+0xc)", (P)owner);
      }
    }
    /* 栈扫描从 128 格放宽到 512 格（2 KB）：我们的帧是 -O2 不带 EBP 的，
     * 只靠 EBP 链根本看不到；上次日志只扫到 +0x1ec 就断了。 */
    for (i = 0; i < 512 && sp; i++) {
      unsigned v;
      if (!safe_rd((const void*)(sp + i * 4), &v, 4)) break;
      {
        const char* mn;
        unsigned mo = mod_off((void*)v, &mn, 1);
        if (mn) elog("!!! stack+0x%03x %08x %s+0x%x", i * 4, v, mn, mo);
      }
    }
    if (bp) {
      for (i = 0; i < 24; i++) {
        unsigned prev, ret;
        if (!safe_rd((const void*)bp, buf, 8)) break;
        memcpy(&prev, buf, 4);
        memcpy(&ret, buf + 4, 4);
        if (!ret) break;
        {
          const char* mn;
          unsigned mo = mod_off((void*)ret, &mn, 1);
          if (mn) elog("!!! ebp+%02d %08x %s+0x%x", i, ret, mn, mo);
          /* 走查的这几帧里 [ebp+8..+0x10] 是对象/类型/状态指针，直接点一下 */
          if (mn && !strcmp(mn, "GameAssembly.dll") && i < 6) {
            unsigned a0 = 0, a1 = 0, a2 = 0;
            safe_rd((const void*)(bp + 8), &a0, 4);
            safe_rd((const void*)(bp + 0xc), &a1, 4);
            safe_rd((const void*)(bp + 0x10), &a2, 4);
            if (a0) probe_obj("  arg0", (P)a0);
            if (a1) probe_obj("  arg1", (P)a1);
            if (a2 > 0x10000) probe_obj("  arg2", (P)a2);
          }
        }
        if (prev <= bp) break;
        bp = prev;
      }
    }
  }
  for (i = 1; i <= 16 && i <= g_ringN; i++) {
    int k = (g_ringN - i) % LOG_RING;
    elog("!!! ring[-%d] %s", i, g_ring[k < 0 ? k + LOG_RING : k]);
  }
  return EXCEPTION_CONTINUE_SEARCH;
}
void veh_install(void) {
  if (g_vehOn) return;
  if (AddVectoredExceptionHandler(1, ed_veh)) {
    g_vehOn = 1;
    elog("veh: crash logger installed");
  }
}

/* 换场景时调用：上一张图的对象已经被 Unity 销毁了，句柄要还回去，
 * 否则句柄表会一直涨，旧对象也永远回收不掉。 */
void roots_clear(void) {
  int i;
  if (!g_rootsN) return;
  for (i = 0; i < g_rootsN; i++) {
    if (g_rootH[i] && x_gchandle_free) x_gchandle_free(g_rootH[i]);
    g_rootH[i] = 0;
    g_rootObj[i] = 0;
  }
  elog("roots: cleared %d handle(s)", g_rootsN);
  g_rootsN = 0;
}

void root_put(P o) {
  int i;
  if (!o || !x_gchandle_new) return;
  for (i = 0; i < g_rootsN; i++) if (g_rootObj[i] == o) return;   /* 同一个对象只钉一次 */
  if (g_rootsN >= ROOTS_MAX) {
    if (!g_rootsFull) { g_rootsFull = 1; elog("roots: full (%d) - new objects are NOT pinned", ROOTS_MAX); }
    return;
  }
  g_rootH[g_rootsN] = (P)x_gchandle_new(o, 0);
  g_rootObj[g_rootsN] = o;
  g_rootsN++;
  if (g_rootsN == 1) elog("roots: first handle ok (%p)", g_rootH[0]);
}
/* 撤掉一个对象的根（对象销毁时用）：句柄表是固定 512 格，重建很勤的东西
 * （比如方向层每次换目标点都重建网格）不还句柄的话，几轮就把表占满 ——
 * 满了以后新对象都不再被钉住，GC 一来就可能收掉还在用的网格。
 * 2026-11-27 加。 */
void root_drop(P o) {
  int i;
  if (!o || !g_rootsN) return;
  for (i = 0; i < g_rootsN; i++) {
    if (g_rootObj[i] != o) continue;
    if (g_rootH[i] && x_gchandle_free) x_gchandle_free(g_rootH[i]);
    g_rootsN--;
    g_rootObj[i] = g_rootObj[g_rootsN];
    g_rootH[i] = g_rootH[g_rootsN];
    g_rootObj[g_rootsN] = 0;
    g_rootH[g_rootsN] = 0;
    if (g_rootsN < ROOTS_MAX) g_rootsFull = 0;
    return;
  }
}

/* 采样率自检：实测明显低于档位就大声喊一句。
 * 2026-11-24 的教训是「档位 60 Hz、实际 4 Hz」只在控制台状态条上显示，日志里
 * 一点痕迹都没有，三方（用户 / 控制台 / AI）谁都没看出是采样没跑满。 */
void hz_warn(const char* who, unsigned n, double dur, int hz, long ticks) {
  double got;
  if (dur <= 2.0) return;                        /* 太短不算数 */
  got = (double)n / dur;
  if (got + 0.5 >= (double)hz * 0.75) return;
  elog("%s: !!! 采样没跑满：档位 %d Hz，实测 %.1f Hz（定时器派发 %ld 次 = %.1f/s）"
       " —— 多半是 ①游戏帧率不足 ②WM_TIMER 被主循环卡住 ③跑的还不是新 DLL",
       who, hz, got, ticks, dur > 0.2 ? (double)ticks / dur : 0.0);
}
void miss(const char* what) {
  if (strstr(g_miss, what)) return;
  if (strlen(g_miss) + strlen(what) + 2 < sizeof(g_miss)) {
    strcat(g_miss, what);
    strcat(g_miss, " ");
  }
}
