/* ucf_il2cpp.c - il2cpp 导出表绑定、类查找、ed_init、GC 探针、托管字符串读写
 *
 * 由 editor.c（13791 行）拆分而来，2026-12-02。逻辑一行未改，只搬了位置。
 * 共享类型 / 宏 / 跨文件原型 / 共享状态声明都在 ucf.h。
 */
#include "ucf.h"

/* ---- 本文件独占的状态（ucf_il2cpp.c）----
 * 拆分后这些变量只被本文件引用，所以从 ed_state.c 挪回来并恢复 static。
 * 被两个以上文件引用的仍然放在 ed_state.c。 */









static int g_clsProbe;


/* UCF 调试用：ucf_mod.json 里 "gc_probe": true → 每张图进图时强制一次 GC。
 * 用来区分「我们的写操作写坏了列表」和「一次 GC 就把游戏自己的对象收走了」。 */
static int g_gcProbe = -1;


/* ---- 本文件内部用的前置声明 ---- */
static void list_layout_probe(void);                  /* 定义在后面 */
P find_cls(const char* ns, const char* name) {
  int n = 0;
  P arr;
  int i;
  if (!x_domain_get) return 0;
  arr = x_domain_get_assemblies(x_domain_get(), &n);
  if (g_clsProbe) elog("cls probe ns='%s' name='%s' n=%d arr=%p", ns, name, n, arr);
  if (!arr) return 0;
  for (i = 0; i < n; i++) {
    P asm_ = *(P*)((char*)arr + 0x10 + i * 4);
    P img;
    P c;
    if (!asm_) break;   /* tail of the assembly array is uninitialised */
    img = x_assembly_get_image(asm_);
    if (!img) continue;
    if (g_clsProbe) elog("cls probe i=%d img=%p", i, img);
    c = x_class_from_name(img, ns, name);
    if (g_clsProbe) elog("cls probe i=%d -> %p", i, c);
    if (c) return c;
  }
  return 0;
}

UCF_IL2CPP g_il2cpp;

int ucf_il2cpp_load(HMODULE ga) {
  static int loaded;
  if (!ga) return 0;
  if (loaded) return loaded;
  *(void**)&g_il2cpp.array_get_byte_length = GetProcAddress(ga, "il2cpp_array_get_byte_length");
  *(void**)&g_il2cpp.array_new = GetProcAddress(ga, "il2cpp_array_new");
  *(void**)&g_il2cpp.assembly_get_image = GetProcAddress(ga, "il2cpp_assembly_get_image");
  *(void**)&g_il2cpp.class_from_il2cpp_type = GetProcAddress(ga, "il2cpp_class_from_il2cpp_type");
  *(void**)&g_il2cpp.class_from_name = GetProcAddress(ga, "il2cpp_class_from_name");
  *(void**)&g_il2cpp.class_get_element_class = GetProcAddress(ga, "il2cpp_class_get_element_class");
  *(void**)&g_il2cpp.class_get_field_from_name = GetProcAddress(ga, "il2cpp_class_get_field_from_name");
  *(void**)&g_il2cpp.class_get_method_from_name = GetProcAddress(ga, "il2cpp_class_get_method_from_name");
  *(void**)&g_il2cpp.class_get_methods = GetProcAddress(ga, "il2cpp_class_get_methods");
  *(void**)&g_il2cpp.class_get_name = GetProcAddress(ga, "il2cpp_class_get_name");
  *(void**)&g_il2cpp.class_get_parent = GetProcAddress(ga, "il2cpp_class_get_parent");
  *(void**)&g_il2cpp.class_get_type = GetProcAddress(ga, "il2cpp_class_get_type");
  *(void**)&g_il2cpp.class_instance_size = GetProcAddress(ga, "il2cpp_class_instance_size");
  *(void**)&g_il2cpp.domain_assembly_open = GetProcAddress(ga, "il2cpp_domain_assembly_open");
  *(void**)&g_il2cpp.domain_get = GetProcAddress(ga, "il2cpp_domain_get");
  *(void**)&g_il2cpp.domain_get_assemblies = GetProcAddress(ga, "il2cpp_domain_get_assemblies");
  *(void**)&g_il2cpp.field_get_type = GetProcAddress(ga, "il2cpp_field_get_type");
  *(void**)&g_il2cpp.field_static_get_value = GetProcAddress(ga, "il2cpp_field_static_get_value");
  *(void**)&g_il2cpp.field_static_set_value = GetProcAddress(ga, "il2cpp_field_static_set_value");
  *(void**)&g_il2cpp.gc_collect = GetProcAddress(ga, "il2cpp_gc_collect");
  *(void**)&g_il2cpp.gc_wbarrier_set_field = GetProcAddress(ga, "il2cpp_gc_wbarrier_set_field");
  *(void**)&g_il2cpp.gchandle_free = GetProcAddress(ga, "il2cpp_gchandle_free");
  *(void**)&g_il2cpp.gchandle_new = GetProcAddress(ga, "il2cpp_gchandle_new");
  *(void**)&g_il2cpp.image_get_name = GetProcAddress(ga, "il2cpp_image_get_name");
  *(void**)&g_il2cpp.method_get_name = GetProcAddress(ga, "il2cpp_method_get_name");
  *(void**)&g_il2cpp.method_get_param = GetProcAddress(ga, "il2cpp_method_get_param");
  *(void**)&g_il2cpp.method_get_param_count = GetProcAddress(ga, "il2cpp_method_get_param_count");
  *(void**)&g_il2cpp.object_new = GetProcAddress(ga, "il2cpp_object_new");
  *(void**)&g_il2cpp.runtime_class_init = GetProcAddress(ga, "il2cpp_runtime_class_init");
  *(void**)&g_il2cpp.runtime_invoke = GetProcAddress(ga, "il2cpp_runtime_invoke");
  *(void**)&g_il2cpp.string_new = GetProcAddress(ga, "il2cpp_string_new");
  *(void**)&g_il2cpp.thread_attach = GetProcAddress(ga, "il2cpp_thread_attach");
  *(void**)&g_il2cpp.type_get_object = GetProcAddress(ga, "il2cpp_type_get_object");
  *(void**)&g_il2cpp.type_get_name = GetProcAddress(ga, "il2cpp_type_get_name");
  *(void**)&g_il2cpp.free = GetProcAddress(ga, "il2cpp_free");
  {
    int n = 0, i;
    const char* miss[8];
    int nmiss = 0;
    for (i = 0; i < (int)(sizeof(g_il2cpp) / sizeof(void*)); i++)
      if (((void**)&g_il2cpp)[i]) n++;
    /* 缺哪个点名一次，别让调用方去猜 */
    if (!g_il2cpp.domain_get) miss[nmiss++] = "domain_get";
    if (!g_il2cpp.class_from_name) miss[nmiss++] = "class_from_name";
    if (!g_il2cpp.object_new) miss[nmiss++] = "object_new";
    if (!g_il2cpp.string_new) miss[nmiss++] = "string_new";
    if (!g_il2cpp.thread_attach) miss[nmiss++] = "thread_attach";
    if (!g_il2cpp.class_get_type) miss[nmiss++] = "class_get_type";
    for (i = 0; i < nmiss; i++) elog("il2cpp: missing %s", miss[i]);
    loaded = 1;
    return n;
  }
}

int ed_init(void) {
  if (g_inited) return 1;
  elog("init: start");
  if (!g_ga) g_ga = GetModuleHandleA("GameAssembly.dll");
  if (!g_ga) return 0;
  if (g_initFail) return 0;

  ucf_il2cpp_load(g_ga);
  if (!x_domain_get || !x_object_new || !x_string_new || !x_class_from_name || !x_class_get_type) {
    g_initFail = 1;
    elog("il2cpp exports missing");
    return 0;
  }
  elog("init: exports ok (array_new=%p parent=%p)", (void*)x_array_new, (void*)x_class_get_parent);
  if (!x_domain_get()) return 0;
  elog("init: domain=%p", x_domain_get());
  if (x_thread_attach) x_thread_attach(x_domain_get());
  elog("init: thread attached");

  g_goCls = find_cls("UnityEngine", "GameObject");
  g_camCls = find_cls("UnityEngine", "Camera");
  g_colCls = find_cls("UnityEngine", "Collider");
  g_boxCls = find_cls("UnityEngine", "BoxCollider");
  g_crouchCls = find_cls("", "Bot_CrouchPos");
  g_areaCls = find_cls("", "Bot_NanoGuardArea");
  g_posCls = find_cls("", "Bot_NanoGuardPos");
  g_rendCls = find_cls("UnityEngine", "Renderer");
  g_matCls = find_cls("UnityEngine", "Material");
  g_textCls = find_cls("UnityEngine.UI", "Text");
  g_canvasCls = find_cls("UnityEngine", "Canvas");
  g_fontCls = find_cls("UnityEngine", "Font");
  g_meshCls = find_cls("UnityEngine", "Mesh");
  g_mfCls = find_cls("UnityEngine", "MeshFilter");
  g_mrCls = find_cls("UnityEngine", "MeshRenderer");
  g_vec3Cls = find_cls("UnityEngine", "Vector3");
  elog("init: render classes ok");
  /* System.Int32 lives in the core library, which sits past the uninitialised
   * tail of the assemblies array - open that assembly by name instead. */
  g_i32Cls = 0;
  if (x_domain_assembly_open) {
    static const char* core[] = { "mscorlib.dll", "mscorlib", "System.Private.CoreLib.dll", "System.Private.CoreLib" };
    int ci;
    for (ci = 0; ci < 4 && !g_i32Cls; ci++) {
      P asm_ = x_domain_assembly_open(x_domain_get(), core[ci]);
      P img = asm_ ? x_assembly_get_image(asm_) : 0;
      elog("init: core '%s' asm=%p img=%p", core[ci], asm_, img);
      if (img) g_i32Cls = x_class_from_name(img, "System", "Int32");
    }
  }
  elog("init: i32=%p", g_i32Cls);
  g_pnodeCls = find_cls("Pathfinding", "PointNode");
  g_connCls = find_cls("Pathfinding", "Connection");
  elog("init: pointnode=%p connection=%p", g_pnodeCls, g_connCls);
  g_jumpCls = find_cls("", "Bot_JumpLink");
  g_tagCls = find_cls("", "PointNodeTagModifier");
  /* Bot_JumpLink.Link 是嵌套结构；从 links 字段的类型里拿到 Link[] 再取元素类。 */
  if (g_jumpCls && x_class_get_field_from_name && x_field_get_type &&
      x_class_from_il2cpp_type && x_class_get_element_class) {
    P f = x_class_get_field_from_name(g_jumpCls, "links");
    P ft = f ? x_field_get_type(f) : 0;
    P ac = ft ? x_class_from_il2cpp_type(ft) : 0;
    g_jumpLinkCls = ac ? x_class_get_element_class(ac) : 0;
  }
  elog("init: jumpLinkCls=%p", g_jumpLinkCls);
  elog("init: core classes ok");
  g_mmCls = find_cls("", "MapManager");
  if (g_mmCls && x_class_get_parent) {
    P base = x_class_get_parent(g_mmCls);
    if (base) g_mmInstField = x_class_get_field_from_name(base, "<instance>k__BackingField");
  }
  /* 出生点编辑：SpawnPoint 值类型 + SPID_BL/GR 静态计数器。
   * SpawnPoint 是全局命名空间的 struct，find_cls 找不到时再从 SP_BL 字段类型反推
   * （和上面 Bot_JumpLink.Link 同一套办法）。 */
  g_spawnCls = 0;
  if (g_mmCls && x_class_get_field_from_name && x_field_get_type &&
      x_class_from_il2cpp_type && x_class_get_element_class) {
    /* 优先从 SP_BL 字段类型反推：拿到的就是 SpawnPoint[] 的元素类，
     * 不会撞上别的程序集里同名的 SpawnPoint。 */
    P f = x_class_get_field_from_name(g_mmCls, "SP_BL");
    P ft = f ? x_field_get_type(f) : 0;
    P ac = ft ? x_class_from_il2cpp_type(ft) : 0;
    if (ac) g_spawnCls = x_class_get_element_class(ac);
  }
  if (!g_spawnCls) g_spawnCls = find_cls("", "SpawnPoint");
  elog("init: spawnCls=%p instance_size=%d value_size_api=%d",
       (void*)g_spawnCls,
       (g_spawnCls && x_class_instance_size) ? x_class_instance_size(g_spawnCls) : -1,
       x_array_get_byte_length ? 1 : 0);
  if (g_mmCls && x_class_get_field_from_name) {
    g_spidFld[0] = x_class_get_field_from_name(g_mmCls, "SPID_BL");
    g_spidFld[1] = x_class_get_field_from_name(g_mmCls, "SPID_GR");
    g_spidFld[2] = x_class_get_field_from_name(g_mmCls, "SPID_Netural");
  }
  /* 红蓝箱索引池的 List<int> 类：从字段类型反推，box_apply 在池为 null 时现造一个 */
  if (g_mmCls && x_class_get_field_from_name && x_field_get_type && x_class_from_il2cpp_type) {
    const char* ln[2] = { "IDList_RedBox", "IDList_BlueBox" };
    int bi;
    for (bi = 0; bi < 2; bi++) {
      P bf = x_class_get_field_from_name(g_mmCls, ln[bi]);
      P bft = bf ? x_field_get_type(bf) : 0;
      g_boxListCls[bi] = bft ? x_class_from_il2cpp_type(bft) : 0;
    }
    elog("init: boxListCls=%p/%p", (void*)g_boxListCls[0], (void*)g_boxListCls[1]);
  }
  elog("init: spawnCls=%p spid=%p/%p/%p", (void*)g_spawnCls,
       (void*)g_spidFld[0], (void*)g_spidFld[1], (void*)g_spidFld[2]);
  /* 出生点取点钩子：RVA 是相对 GameAssembly 的，必须等 g_ga 拿到 —— editor_start
   * 那会儿还没 ed_init，装不了（这就是 2026-11-27 10:54 那次"没装上"的原因）。
   * ed_init 在主线程第一拍跑，这时还没进任何地图，装上去最安全。 */
  if (cfg_bool("spawn_hook", 1)) spawn_hook_install();

  if (g_colCls) g_colType = x_type_get_object(x_class_get_type(g_colCls));
  if (g_boxCls) g_boxType = x_type_get_object(x_class_get_type(g_boxCls));
  if (g_crouchCls) g_crouchType = x_type_get_object(x_class_get_type(g_crouchCls));
  if (g_areaCls) g_areaType = x_type_get_object(x_class_get_type(g_areaCls));
  if (g_posCls) g_posType = x_type_get_object(x_class_get_type(g_posCls));
  if (g_rendCls) g_rendType = x_type_get_object(x_class_get_type(g_rendCls));
  if (g_textCls) g_textType = x_type_get_object(x_class_get_type(g_textCls));
  if (g_canvasCls) g_canvasType = x_type_get_object(x_class_get_type(g_canvasCls));
  if (g_fontCls) g_fontType = x_type_get_object(x_class_get_type(g_fontCls));
  if (g_mfCls) g_mfType = x_type_get_object(x_class_get_type(g_mfCls));
  if (g_mrCls) g_mrType = x_type_get_object(x_class_get_type(g_mrCls));
  if (g_jumpCls) g_jumpType = x_type_get_object(x_class_get_type(g_jumpCls));
  if (g_tagCls) g_tagType = x_type_get_object(x_class_get_type(g_tagCls));

  /* 守卫区 / 守卫点的两个 List<T>.Add 方法：
   *   area.posList      = List<Bot_NanoGuardPos>      （挂新点位）
   *   SpareAreaList     = List<Bot_NanoGuardArea>     （点位被删空后补登记）
   * 泛型实例没法按名字 class_from_name 拿，只能从字段类型反查（同 navfix.c）。 */
  if (g_areaCls && x_class_get_field_from_name && x_field_get_type &&
      x_class_from_il2cpp_type && x_class_get_method_from_name) {
    P f = x_class_get_field_from_name(g_areaCls, "posList");
    P t = f ? x_field_get_type(f) : 0;
    g_nposListCls = t ? x_class_from_il2cpp_type(t) : 0;
    if (g_nposListCls) g_nposListAdd = x_class_get_method_from_name(g_nposListCls, "Add", 1);
    f = x_class_get_field_from_name(g_areaCls, "SpareAreaList");
    t = f ? x_field_get_type(f) : 0;
    {
      P c = t ? x_class_from_il2cpp_type(t) : 0;
      if (c) g_nareaListAdd = x_class_get_method_from_name(c, "Add", 1);
    }
    elog("init: posList=%p posList.Add=%p SpareAreaList.Add=%p",
         g_nposListCls, g_nposListAdd, g_nareaListAdd);
  }
  /* Bot_JumpLink.linkDic 的 Remove：删跳链时反登记用（异常走 exc，不闪退）。 */
  if (g_jumpCls && x_class_get_field_from_name && x_field_get_type &&
      x_class_from_il2cpp_type && x_class_get_method_from_name) {
    P f = x_class_get_field_from_name(g_jumpCls, "linkDic");
    P t = f ? x_field_get_type(f) : 0;
    g_linkDicCls = t ? x_class_from_il2cpp_type(t) : 0;
    if (g_linkDicCls) g_linkDicRemove = x_class_get_method_from_name(g_linkDicCls, "Remove", 1);
    elog("init: linkDic=%p linkDic.Remove=%p", g_linkDicCls, g_linkDicRemove);
  }

  g_inited = 1;
  list_layout_probe();     /* 核对我们猜的 List<T> 字段偏移 */
  elog("init: GameObject=%p Camera=%p Collider=%p Box=%p crouch=%p area=%p pos=%p renderer=%p text=%p canvas=%p font=%p",
       g_goCls, g_camCls, g_colCls, g_boxCls, g_crouchCls, g_areaCls, g_posCls, g_rendCls, g_textCls, g_canvasCls, g_fontCls);
  if (!g_goCls || !g_camCls || !g_crouchType || !g_areaType || !g_posType) {
    elog("init: REQUIRED class missing - editor disabled");
    g_initFail = 1;
    return 0;
  }
  return 1;
}


void str_ascii(P s, char* out, int cap) {
  int i, n;
  if (!s || cap <= 0) { if (cap > 0) out[0] = 0; return; }
  n = *(int*)((char*)s + 0x08);
  if (n < 0) n = 0;
  if (n > cap - 1) n = cap - 1;
  for (i = 0; i < n; i++) {
    unsigned short ch = *(unsigned short*)((char*)s + 0x0C + i * 2);
    out[i] = (ch > 0 && ch < 128) ? (char)ch : '?';
  }
  out[n] = 0;
}

void editor_gc_probe(void) {
  if (g_gcProbe < 0) g_gcProbe = cfg_bool("gc_probe", 0) ? 1 : 0;
  if (!g_gcProbe) return;
  if (!x_gc_collect && g_ga) *(void**)&x_gc_collect = GetProcAddress(g_ga, "il2cpp_gc_collect");
  if (x_gc_collect) { x_gc_collect(); elog("gc: forced collect (probe)"); }
}

static void list_layout_probe(void) {
  P lc = field_type_class(g_areaCls, "SpareAreaList");
  if (!lc) { elog("list layout: cannot resolve List<Bot_NanoGuardArea>"); return; }
  elog("list layout: _items=+0x%x _size=+0x%x _version=+0x%x inst=%d",
       field_off(lc, "_items"), field_off(lc, "_size"), field_off(lc, "_version"),
       x_class_instance_size ? x_class_instance_size(lc) : -1);
}
