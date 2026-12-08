using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// 2026-12-04：打开工程后自动加载 level9、确保 NavMesh 已烘焙并保存、打开 Navigation 窗口、在 Scene 视图显示 NavMesh。
// 只在编辑器加载时跑一次（delayCall），不写任何构建逻辑。
[InitializeOnLoad]
public static class StormShow
{
    static StormShow()
    {
        EditorApplication.delayCall += Show;
    }

    static void Show()
    {
        // 只在这个工程里跑：工程名对不上直接退出
        if (!Application.dataPath.Replace('\\', '/').EndsWith("/ExportedProject/Assets")) return;

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.Replace('\\', '/').EndsWith("Scenes/level9.unity"))
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/level9.unity", OpenSceneMode.Single);
        }
        Debug.Log("[StormShow] active scene: " + scene.path);

        // 场景里没有烘焙数据就先烘一次，并保存到场景
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.indices.Length == 0)
        {
            int marked = 0;
            foreach (var mc in UnityEngine.Object.FindObjectsOfType<MeshCollider>())
            {
                if (!mc) continue;
                var go = mc.gameObject;
                GameObjectUtility.SetStaticEditorFlags(
                    go, GameObjectUtility.GetStaticEditorFlags(go) | StaticEditorFlags.NavigationStatic);
                marked++;
            }
            Debug.Log("[StormShow] marked " + marked + " MeshCollider NavigationStatic, baking...");
            UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
            tri = NavMesh.CalculateTriangulation();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[StormShow] baked and saved scene: verts=" + tri.vertices.Length +
                      " tris=" + (tri.indices.Length / 3));
        }
        else
        {
            Debug.Log("[StormShow] scene already has navmesh: verts=" + tri.vertices.Length +
                      " tris=" + (tri.indices.Length / 3));
        }

        // 打开 Navigation 窗口（2020 的类型名是 UnityEditor.NavigationWindow）
        var t = Type.GetType("UnityEditor.NavigationWindow, UnityEditor");
        if (t != null)
        {
            EditorWindow.GetWindow(t, false, "Navigation");
            Debug.Log("[StormShow] navigation window opened");
        }
        else
        {
            bool ok = EditorApplication.ExecuteMenuItem("Window/AI/Navigation");
            Debug.Log("[StormShow] menu Window/AI/Navigation -> " + ok);
        }

        // Scene 视图显示 NavMesh（用反射，避免不同小版本字段名差异导致编译失败）
        var sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            var p = sv.GetType().GetProperty("showNavMesh");
            if (p != null)
            {
                p.SetValue(sv, true, null);
                sv.Repaint();
                Debug.Log("[StormShow] scene view showNavMesh = true");
            }
        }
        Debug.Log("[StormShow] ready");
    }
}
