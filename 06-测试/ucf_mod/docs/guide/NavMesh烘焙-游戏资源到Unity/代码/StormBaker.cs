using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// 2026-12-04：用 AssetRipper 导出的 level9 场景烘焙 NavMesh，导出成插件能吃的 UCFN v2。
// 只做三件事：所有 MeshCollider 打 Navigation Static -> 烘面 -> NavMesh.CalculateTriangulation 写文件。
public static class StormBaker
{
    private const string ScenePath = "Assets/Scenes/level9.unity";
    private const string OutDir =
        "D:/trae_project/ucf1.7-modifier/06-测试/ucf_mod/data/maps/10_Nano30_Storm飓风危城/edit/bake";
    private const string OutPath = OutDir + "/unity_level9.navmesh";

    private static void SetProp(SerializedObject so, string name, float value)
    {
        var p = so.FindProperty(name);
        if (p != null) { p.floatValue = value; Debug.Log("[StormBaker] set " + name + " = " + value); }
        else Debug.LogWarning("[StormBaker] property not found: " + name);
    }

    private static float GetProp(SerializedObject so, string name)
    {
        var p = so.FindProperty(name);
        return p != null ? p.floatValue : -1f;
    }

    public static void Bake()
    {
        // 1. 打开 level9 场景
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Debug.Log("[StormBaker] scene opened: " + ScenePath);

        // 2. 所有 MeshCollider 物体打 Navigation Static（AssetRipper 导出的场景默认没有标记）
        var colliders = UnityEngine.Object.FindObjectsOfType<MeshCollider>();
        int marked = 0;
        foreach (var mc in colliders)
        {
            if (!mc) continue;
            var go = mc.gameObject;
            var flags = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.NavigationStatic);
            marked++;
        }
        Debug.Log("[StormBaker] MeshCollider marked NavigationStatic: " + marked);

        // 3. Agent 参数：全局生效，作用于整张图
        // 窄桥需要小半径；桥梁/断桥台阶需要更大坡度与台阶高度。
        // navMeshSettingsObject 的静态类型是 UnityEngine.Object，实际是 NavMeshSettings，用 SerializedObject 写序列化字段。
        var settings = UnityEditor.AI.NavMeshBuilder.navMeshSettingsObject;
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            {
                var it = so.GetIterator();
                while (it.NextVisible(true))
                    Debug.Log("[StormBaker] prop " + it.propertyPath + " type=" + it.propertyType);
            }
            SetProp(so, "m_BuildSettings.agentRadius", 0.3f);
            SetProp(so, "m_BuildSettings.agentHeight", 1.8f);
            SetProp(so, "m_BuildSettings.agentSlope", 55f);
            SetProp(so, "m_BuildSettings.agentClimb", 0.5f);
            so.ApplyModifiedProperties();
            Debug.Log("[StormBaker] agent r=" + GetProp(so, "m_BuildSettings.agentRadius") +
                      " h=" + GetProp(so, "m_BuildSettings.agentHeight") +
                      " slope=" + GetProp(so, "m_BuildSettings.agentSlope") +
                      " climb=" + GetProp(so, "m_BuildSettings.agentClimb"));
        }
        else
        {
            Debug.LogWarning("[StormBaker] navMeshSettingsObject is null, use scene/default settings");
        }

        // 4. 烘焙
        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();

        // 5. 三角化取顶点和索引
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        Debug.Log("[StormBaker] triangulation verts=" + tri.vertices.Length +
                  " indices=" + tri.indices.Length + " tris=" + (tri.indices.Length / 3));
        if (tri.indices.Length == 0)
        {
            Debug.LogError("[StormBaker] empty navmesh, abort");
            return;
        }

        // 6. 按 1mm 精度合并顶点：A* 的 NavMeshGraph 靠共享边建邻接，顶点必须共用
        var map = new Dictionary<long, int>();
        var verts = new List<Vector3>();
        var idx = new List<int>();
        for (int i = 0; i < tri.indices.Length; i++)
        {
            Vector3 v = tri.vertices[tri.indices[i]];
            long key = ((long)Math.Round(v.x * 1000.0) << 42) ^
                       (((long)Math.Round(v.y * 1000.0) & 0x1FFFFF) << 21) ^
                       ((long)Math.Round(v.z * 1000.0) & 0x1FFFFF);
            int ni;
            if (!map.TryGetValue(key, out ni))
            {
                ni = verts.Count;
                map[key] = ni;
                verts.Add(v);
            }
            idx.Add(ni);
        }
        Debug.Log("[StormBaker] merged verts=" + verts.Count + " tris=" + (idx.Count / 3));

        // 7. 写 UCFN v2：magic + ver + jsonLen + nv + nt + json + verts(f32*3) + tris(u32*3)
        Directory.CreateDirectory(OutDir);
        string json = "{\"map\":\"nano30_storm\",\"source\":\"unity-navmesh\"," +
                      "\"verts\":" + verts.Count + ",\"tris\":" + (idx.Count / 3) + "}";
        byte[] jb = Encoding.UTF8.GetBytes(json);
        using (var fs = new FileStream(OutPath, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write(Encoding.ASCII.GetBytes("UCFN"));
            bw.Write((uint)2);
            bw.Write((uint)jb.Length);
            bw.Write((uint)verts.Count);
            bw.Write((uint)(idx.Count / 3));
            bw.Write(jb);
            foreach (var v in verts)
            {
                bw.Write(v.x);
                bw.Write(v.y);
                bw.Write(v.z);
            }
            foreach (var i in idx) bw.Write((uint)i);
        }
        Debug.Log("[StormBaker] wrote " + OutPath);

        // 8. 顺便输出 bbox，便于和跟随采样对比
        Vector3 min = verts[0], max = verts[0];
        foreach (var v in verts)
        {
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        Debug.Log("[StormBaker] bbox min=" + min + " max=" + max);
    }

    // 2026-12-04：烘焙后把 NavMesh 写回场景，供编辑器查看。
    public static void BakeAndSave()
    {
        Bake();
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.IsValid()) EditorSceneManager.SaveScene(scene);
        Debug.Log("[StormBaker] scene saved: " + scene.path);
    }

    // 2026-12-04：用 Unity 默认 Agent 参数烘一版（第一版），只写场景，不覆盖 UCFN。
    public static void BakeDefaultAndSave()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var mc in UnityEngine.Object.FindObjectsOfType<MeshCollider>())
        {
            if (!mc) continue;
            var go = mc.gameObject;
            GameObjectUtility.SetStaticEditorFlags(
                go, GameObjectUtility.GetStaticEditorFlags(go) | StaticEditorFlags.NavigationStatic);
        }
        var settings = UnityEditor.AI.NavMeshBuilder.navMeshSettingsObject;
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            SetProp(so, "m_BuildSettings.agentRadius", 0.5f);
            SetProp(so, "m_BuildSettings.agentHeight", 2.0f);
            SetProp(so, "m_BuildSettings.agentSlope", 45f);
            SetProp(so, "m_BuildSettings.agentClimb", 0.4f);
            so.ApplyModifiedProperties();
        }
        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.IsValid()) EditorSceneManager.SaveScene(scene);
        var tri = NavMesh.CalculateTriangulation();
        Debug.Log("[StormBaker] default baked and saved: verts=" + tri.vertices.Length +
                  " tris=" + (tri.indices.Length / 3));
    }
}
