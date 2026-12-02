/* ucf_api.h - il2cpp 导出表（四份旧绑定合并成这一张）
 *
 * 2026-12-02：原来是四套各自解析的指针 —— plugin.c 的 p_*、navfix.c 的 i_*、
 * autotest.c 的 a_*、编辑器这边的 x_*，同一个 il2cpp 函数最多被 GetProcAddress 解 4 次，
 * 改一次签名要改四处。现在统一成一张表，ucf_il2cpp_load() 一次解析完。
 *
 * 各文件继续用自己原来的前缀名：下面的宏把 p_/i_/a_/x_ 接到 g_il2cpp 的成员上，
 * 调用点一行没改。新代码直接用 g_il2cpp.<名字>，不要再加宏。
 *
 * 单独成一个头（而不是塞进 ucf.h）的原因：plugin.c / navfix.c 有自己的静态 g_ga、g_log，
 * 包含 ucf.h 会和里面的 extern 撞名；这个头只放类型和这张表，谁都能包含。
 */
#pragma once

#include <windows.h>

/* 和编辑器那边是同一套基础类型。navfix.c / plugin.c / autotest.c 里原来的同名 typedef
 * 已经删掉，统一从这里取，避免"同一个 V3 两个定义"。 */
typedef void* P;
typedef struct { float x, y, z; } V3;
typedef struct { float x, y; } V2;
typedef struct { float r, g, b, a; } COL;

/* ======================= il2cpp 导出表（四份旧绑定合并） =======================
 * 2026-12-02：原来是四套各自解析的指针（plugin 的 p_*、navfix 的 i_*、autotest 的 a_*、
 * editor 的 x_*），同一个 il2cpp 函数被 GetProcAddress 解了最多 4 次，改一次签名要改四处。
 * 现在统一成一张表：ucf_il2cpp_load() 一次解析完，各文件通过下面的宏继续用老名字，
 * 调用点一行没改。
 */
typedef struct {
  int (*array_get_byte_length)(P);
  P (*array_new)(P,unsigned int);
  P (*assembly_get_image)(P);
  P (*class_from_il2cpp_type)(P);
  P (*class_from_name)(P, const char*, const char*);
  P (*class_get_element_class)(P);
  P (*class_get_field_from_name)(P,const char*);
  P (*class_get_method_from_name)(P, const char*, int);
  P (*class_get_methods)(P, void**);
  const char* (*class_get_name)(P);
  P (*class_get_parent)(P);
  P (*class_get_type)(P);
  int (*class_instance_size)(P);
  P (*domain_assembly_open)(P, const char*);
  P (*domain_get)(void);
  P (*domain_get_assemblies)(P, int*);
  P (*field_get_type)(P);
  void (*field_static_get_value)(P, void*);
  void (*field_static_set_value)(P,void*);
  void (*gc_collect)(void);
  void (*gc_wbarrier_set_field)(P,P,P);
  void (*gchandle_free)(P);
  unsigned (*gchandle_new)(P,unsigned char);
  const char* (*image_get_name)(P);
  const char* (*method_get_name)(P);
  P (*method_get_param)(P, int);
  int (*method_get_param_count)(P);
  P (*object_new)(P);
  void (*runtime_class_init)(P);
  P (*runtime_invoke)(P, P, void**, P*);
  P (*string_new)(const char*);
  P (*thread_attach)(P);
  P (*type_get_object)(P);
  char* (*type_get_name)(P);
  void (*free)(void*);
} UCF_IL2CPP;

extern UCF_IL2CPP g_il2cpp;

/* 幂等：已经解析过的直接返回 0，重复调用不会重复 GetProcAddress 的开销也无所谓。
 * 返回实际解析到的个数；缺的会写日志（只写一次）。 */
int ucf_il2cpp_load(HMODULE ga);

/* 旧前缀 -> 统一表。四个旧绑定表各用一套前缀，这里全部接上，调用点一行没改。
 * 新代码直接用 g_il2cpp.<名字>，不要再加新宏。 */
#define x_array_get_byte_length      g_il2cpp.array_get_byte_length
#define x_array_new                  g_il2cpp.array_new
#define x_assembly_get_image         g_il2cpp.assembly_get_image
#define x_class_from_il2cpp_type     g_il2cpp.class_from_il2cpp_type
#define x_class_from_name            g_il2cpp.class_from_name
#define x_class_get_element_class    g_il2cpp.class_get_element_class
#define x_class_get_field_from_name  g_il2cpp.class_get_field_from_name
#define x_class_get_method_from_name g_il2cpp.class_get_method_from_name
#define x_class_get_methods          g_il2cpp.class_get_methods
#define x_class_get_name             g_il2cpp.class_get_name
#define x_class_get_parent           g_il2cpp.class_get_parent
#define x_class_get_type             g_il2cpp.class_get_type
#define x_class_instance_size        g_il2cpp.class_instance_size
#define x_domain_assembly_open       g_il2cpp.domain_assembly_open
#define x_domain_get                 g_il2cpp.domain_get
#define x_domain_get_assemblies      g_il2cpp.domain_get_assemblies
#define x_field_get_type             g_il2cpp.field_get_type
#define x_field_static_get_value     g_il2cpp.field_static_get_value
#define x_field_static_set_value     g_il2cpp.field_static_set_value
#define x_gc_collect                 g_il2cpp.gc_collect
#define x_gc_wbarrier_set_field      g_il2cpp.gc_wbarrier_set_field
#define x_gchandle_free              g_il2cpp.gchandle_free
#define x_gchandle_new               g_il2cpp.gchandle_new
#define x_image_get_name             g_il2cpp.image_get_name
#define x_method_get_name            g_il2cpp.method_get_name
#define x_method_get_param           g_il2cpp.method_get_param
#define x_method_get_param_count     g_il2cpp.method_get_param_count
#define x_object_new                 g_il2cpp.object_new
#define x_runtime_class_init         g_il2cpp.runtime_class_init
#define x_runtime_invoke             g_il2cpp.runtime_invoke
#define x_string_new                 g_il2cpp.string_new
#define x_thread_attach              g_il2cpp.thread_attach
#define x_type_get_object            g_il2cpp.type_get_object
#define x_type_get_name              g_il2cpp.type_get_name
#define x_free                       g_il2cpp.free
#define p_array_get_byte_length      g_il2cpp.array_get_byte_length
#define p_array_new                  g_il2cpp.array_new
#define p_assembly_get_image         g_il2cpp.assembly_get_image
#define p_class_from_il2cpp_type     g_il2cpp.class_from_il2cpp_type
#define p_class_from_name            g_il2cpp.class_from_name
#define p_class_get_element_class    g_il2cpp.class_get_element_class
#define p_class_get_field_from_name  g_il2cpp.class_get_field_from_name
#define p_class_get_method_from_name g_il2cpp.class_get_method_from_name
#define p_class_get_methods          g_il2cpp.class_get_methods
#define p_class_get_name             g_il2cpp.class_get_name
#define p_class_get_parent           g_il2cpp.class_get_parent
#define p_class_get_type             g_il2cpp.class_get_type
#define p_class_instance_size        g_il2cpp.class_instance_size
#define p_domain_assembly_open       g_il2cpp.domain_assembly_open
#define p_domain_get                 g_il2cpp.domain_get
#define p_domain_get_assemblies      g_il2cpp.domain_get_assemblies
#define p_field_get_type             g_il2cpp.field_get_type
#define p_field_static_get_value     g_il2cpp.field_static_get_value
#define p_field_static_set_value     g_il2cpp.field_static_set_value
#define p_gc_collect                 g_il2cpp.gc_collect
#define p_gc_wbarrier_set_field      g_il2cpp.gc_wbarrier_set_field
#define p_gchandle_free              g_il2cpp.gchandle_free
#define p_gchandle_new               g_il2cpp.gchandle_new
#define p_image_get_name             g_il2cpp.image_get_name
#define p_method_get_name            g_il2cpp.method_get_name
#define p_method_get_param           g_il2cpp.method_get_param
#define p_method_get_param_count     g_il2cpp.method_get_param_count
#define p_object_new                 g_il2cpp.object_new
#define p_runtime_class_init         g_il2cpp.runtime_class_init
#define p_runtime_invoke             g_il2cpp.runtime_invoke
#define p_string_new                 g_il2cpp.string_new
#define p_thread_attach              g_il2cpp.thread_attach
#define p_type_get_object            g_il2cpp.type_get_object
#define p_type_get_name              g_il2cpp.type_get_name
#define p_free                       g_il2cpp.free
#define i_array_get_byte_length      g_il2cpp.array_get_byte_length
#define i_array_new                  g_il2cpp.array_new
#define i_assembly_get_image         g_il2cpp.assembly_get_image
#define i_class_from_il2cpp_type     g_il2cpp.class_from_il2cpp_type
#define i_class_from_name            g_il2cpp.class_from_name
#define i_class_get_element_class    g_il2cpp.class_get_element_class
#define i_class_get_field_from_name  g_il2cpp.class_get_field_from_name
#define i_class_get_method_from_name g_il2cpp.class_get_method_from_name
#define i_class_get_methods          g_il2cpp.class_get_methods
#define i_class_get_name             g_il2cpp.class_get_name
#define i_class_get_parent           g_il2cpp.class_get_parent
#define i_class_get_type             g_il2cpp.class_get_type
#define i_class_instance_size        g_il2cpp.class_instance_size
#define i_domain_assembly_open       g_il2cpp.domain_assembly_open
#define i_domain_get                 g_il2cpp.domain_get
#define i_domain_get_assemblies      g_il2cpp.domain_get_assemblies
#define i_field_get_type             g_il2cpp.field_get_type
#define i_field_static_get_value     g_il2cpp.field_static_get_value
#define i_field_static_set_value     g_il2cpp.field_static_set_value
#define i_gc_collect                 g_il2cpp.gc_collect
#define i_gc_wbarrier_set_field      g_il2cpp.gc_wbarrier_set_field
#define i_gchandle_free              g_il2cpp.gchandle_free
#define i_gchandle_new               g_il2cpp.gchandle_new
#define i_image_get_name             g_il2cpp.image_get_name
#define i_method_get_name            g_il2cpp.method_get_name
#define i_method_get_param           g_il2cpp.method_get_param
#define i_method_get_param_count     g_il2cpp.method_get_param_count
#define i_object_new                 g_il2cpp.object_new
#define i_runtime_class_init         g_il2cpp.runtime_class_init
#define i_runtime_invoke             g_il2cpp.runtime_invoke
#define i_string_new                 g_il2cpp.string_new
#define i_thread_attach              g_il2cpp.thread_attach
#define i_type_get_object            g_il2cpp.type_get_object
#define i_type_get_name              g_il2cpp.type_get_name
#define i_free                       g_il2cpp.free
#define a_array_get_byte_length      g_il2cpp.array_get_byte_length
#define a_array_new                  g_il2cpp.array_new
#define a_assembly_get_image         g_il2cpp.assembly_get_image
#define a_class_from_il2cpp_type     g_il2cpp.class_from_il2cpp_type
#define a_class_from_name            g_il2cpp.class_from_name
#define a_class_get_element_class    g_il2cpp.class_get_element_class
#define a_class_get_field_from_name  g_il2cpp.class_get_field_from_name
#define a_class_get_method_from_name g_il2cpp.class_get_method_from_name
#define a_class_get_methods          g_il2cpp.class_get_methods
#define a_class_get_name             g_il2cpp.class_get_name
#define a_class_get_parent           g_il2cpp.class_get_parent
#define a_class_get_type             g_il2cpp.class_get_type
#define a_class_instance_size        g_il2cpp.class_instance_size
#define a_domain_assembly_open       g_il2cpp.domain_assembly_open
#define a_domain_get                 g_il2cpp.domain_get
#define a_domain_get_assemblies      g_il2cpp.domain_get_assemblies
#define a_field_get_type             g_il2cpp.field_get_type
#define a_field_static_get_value     g_il2cpp.field_static_get_value
#define a_field_static_set_value     g_il2cpp.field_static_set_value
#define a_gc_collect                 g_il2cpp.gc_collect
#define a_gc_wbarrier_set_field      g_il2cpp.gc_wbarrier_set_field
#define a_gchandle_free              g_il2cpp.gchandle_free
#define a_gchandle_new               g_il2cpp.gchandle_new
#define a_image_get_name             g_il2cpp.image_get_name
#define a_method_get_name            g_il2cpp.method_get_name
#define a_method_get_param           g_il2cpp.method_get_param
#define a_method_get_param_count     g_il2cpp.method_get_param_count
#define a_object_new                 g_il2cpp.object_new
#define a_runtime_class_init         g_il2cpp.runtime_class_init
#define a_runtime_invoke             g_il2cpp.runtime_invoke
#define a_string_new                 g_il2cpp.string_new
#define a_thread_attach              g_il2cpp.thread_attach
#define a_type_get_object            g_il2cpp.type_get_object
#define a_type_get_name              g_il2cpp.type_get_name
#define a_free                       g_il2cpp.free
#define p_wbarrier                  g_il2cpp.gc_wbarrier_set_field
#define i_wbarrier                  g_il2cpp.gc_wbarrier_set_field
