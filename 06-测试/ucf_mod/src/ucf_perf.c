/* ucf_perf.c - opt-in main-thread timing log for diagnosing freezes.
 *
 * Only a throwaway diagnostic DLL built with -DUCF_PERF_ALWAYS=1 can enable it.
 * Production builds compile the switch to permanent off: no environment flag, no
 * directory, no file writes.  The diagnostic DLL is independent of UCF_NO_LOG=1.
 * Every writer opens, writes and closes the file, so the last completed stage
 * is already on disk even if the game is killed while the main thread blocks.
 */
#include "ucf.h"

static char g_perfPath[MAX_PATH];
static int g_perfOn;
static unsigned long long g_perfFreq;
static unsigned long long g_perfStart;

int ucf_perf_enabled(void) { return g_perfOn; }

unsigned long long ucf_perf_us(void) {
  LARGE_INTEGER c;
  if (!g_perfFreq) {
    LARGE_INTEGER f;
    if (!QueryPerformanceFrequency(&f) || f.QuadPart <= 0) return GetTickCount64() * 1000ULL;
    g_perfFreq = (unsigned long long)f.QuadPart;
  }
  QueryPerformanceCounter(&c);
  {
    unsigned long long t = (unsigned long long)c.QuadPart;
    /* Split seconds/remainder so uptime * 1e6 cannot overflow a 64-bit integer. */
    return (t / g_perfFreq) * 1000000ULL + (t % g_perfFreq) * 1000000ULL / g_perfFreq;
  }
}

void ucf_perf_init(const char* modDir) {
  char dir[MAX_PATH];
  char v[16];
  DWORD n;
  g_perfOn = 0;
  g_perfPath[0] = 0;
  g_perfFreq = 0;
  g_perfStart = 0;
#ifdef UCF_PERF_ALWAYS
  /* 仅内部诊断构建（build.ps1 -PerfDiag）才编进写盘分支。 */
  g_perfOn = 1;
  n = GetEnvironmentVariableA("UCF_PERF_LOG", v, (DWORD)sizeof v);
  if (n > 0 && n < sizeof v && v[0] == '0' && v[1] == 0) g_perfOn = 0;
#else
  /* 正式构建：编译期永久关闭，不读环境变量、不建目录、不写任何性能日志。 */
  (void)v;
  (void)n;
  g_perfOn = 0;
#endif
  (void)modDir;
  if (!g_perfOn) return;
  dir[0] = 0;
  n = GetEnvironmentVariableA("UCF_PERF_DIR", dir, (DWORD)sizeof dir);
  if (n == 0 || n >= sizeof dir || !dir[0]) {
    n = GetEnvironmentVariableA("UCF_LOG_DIR", dir, (DWORD)sizeof dir);
    if (n == 0 || n >= sizeof dir) dir[0] = 0;
  }
  if (!dir[0]) {
    char base[MAX_PATH];
    n = GetEnvironmentVariableA("LOCALAPPDATA", base, (DWORD)sizeof base);
    if (n > 0 && n < sizeof base)
      snprintf(dir, sizeof dir, "%s\\UCFMod\\log", base);
    else {
      n = GetEnvironmentVariableA("TEMP", base, (DWORD)sizeof base);
      if (n > 0 && n < sizeof base) snprintf(dir, sizeof dir, "%s\\ucf_mod", base);
      else snprintf(dir, sizeof dir, "C:\\UCFMod_log");
    }
  }
  ucf_mkdir_p(dir);
  snprintf(g_perfPath, sizeof g_perfPath, "%s\\ucf_perf.log", dir);
  {
    WIN32_FILE_ATTRIBUTE_DATA fa;
    if (GetFileAttributesExA(g_perfPath, GetFileExInfoStandard, &fa) &&
        ((unsigned long long)fa.nFileSizeHigh << 32 | fa.nFileSizeLow) > 8ULL * 1024 * 1024) {
      char prev[MAX_PATH + 16];
      snprintf(prev, sizeof prev, "%s.prev", g_perfPath);
      MoveFileExA(g_perfPath, prev, MOVEFILE_REPLACE_EXISTING);
    }
  }
  g_perfStart = ucf_perf_us();
}

void ucf_perf_session(const char* tag) {
  if (!g_perfOn) return;
  ucf_perf_log("session tag=%s pid=%lu role=%s tick_ms=4 mode=%s log=%s", tag ? tag : "",
               (unsigned long)GetCurrentProcessId(), ucf_user_mode() ? "user" : "dev",
#ifdef UCF_PERF_ALWAYS
               "always",
#else
               "env",
#endif
               g_perfPath);
}

void ucf_perf_log(const char* fmt, ...) {
  FILE* f;
  SYSTEMTIME st;
  va_list ap;
  if (!g_perfOn || !g_perfPath[0]) return;
  f = fopen(g_perfPath, "a");
  if (!f) return;
  GetLocalTime(&st);
  fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d.%03d [perf] ",
          st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond, st.wMilliseconds);
  va_start(ap, fmt);
  vfprintf(f, fmt, ap);
  va_end(ap);
  fputc('\n', f);
  fclose(f);
}

