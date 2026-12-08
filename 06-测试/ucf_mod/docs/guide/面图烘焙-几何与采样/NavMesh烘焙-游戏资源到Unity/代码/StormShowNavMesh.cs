using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// 2026-12-04：脚本重编译后自动打开 Scene 视图 + Navigation 窗口，并打开 NavMesh 蓝色显示。
// 只在本工程生效（ExportedProject/Assets）。
[InitializeOnLoad]
public static class StormShowNavMesh
{
    static StormShowNavMesh()
    {
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Storm/Show NavMesh")]
    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').EndsWith("/ExportedProject/Assets")) return;

        // 1. 找 Scene 视图；没有就创建一个
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv == null)
        {
            var wins = Resources.FindObjectsOfTypeAll<SceneView>();
            if (wins != null && wins.Length > 0) sv = wins[0];
        }
        if (sv == null)
        {
            sv = EditorWindow.GetWindow<SceneView>();
        }
        if (sv != null)
        {
            // Unity 2020.3：显示开关在 SceneView.sceneViewState.showNavMesh
            var sp = typeof(SceneView).GetProperty("sceneViewState",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var state = sp != null ? sp.GetValue(sv, null) : null;
            if (state != null)
            {
                var st = state.GetType();
                var f = st.GetField("showNavMesh",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                var p2 = st.GetProperty("showNavMesh",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null) { f.SetValue(state, true); Debug.Log("[StormShowNavMesh] sceneViewState.showNavMesh(field) = true"); }
                else if (p2 != null) { p2.SetValue(state, true, null); Debug.Log("[StormShowNavMesh] sceneViewState.showNavMesh(prop) = true"); }
                else Debug.LogWarning("[StormShowNavMesh] sceneViewState.showNavMesh not found");
            }
            else
            {
                Debug.LogWarning("[StormShowNavMesh] sceneViewState not found");
            }
            sv.Focus();
            sv.Repaint();
        }

        // 2. 打开 Navigation 窗口
        var t = Type.GetType("UnityEditor.NavigationWindow, UnityEditor");
        if (t != null)
        {
            var w = EditorWindow.GetWindow(t, false, "Navigation");
            if (w != null) w.Show();
            Debug.Log("[StormShowNavMesh] navigation window opened");
        }
        else
        {
            Debug.Log("[StormShowNavMesh] menu -> " + EditorApplication.ExecuteMenuItem("Window/AI/Navigation"));
        }

        // 3. Navigation 窗口里的 Show NavMesh 开关（旧版是全局静态开关）
        foreach (var tn in new[] {
            "UnityEditor.AI.NavMeshVisualizationSettings, UnityEditor",
            "UnityEditor.NavMeshVisualizationSettings, UnityEditor" })
        {
            var vt = Type.GetType(tn);
            if (vt == null) continue;
            var vp = vt.GetProperty("showNavMesh",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (vp != null && vp.PropertyType == typeof(bool))
            {
                vp.SetValue(null, true, null);
                Debug.Log("[StormShowNavMesh] " + tn + ".showNavMesh = true");
            }
        }

        SceneView.RepaintAll();
        Debug.Log("[StormShowNavMesh] done");
    }
}
