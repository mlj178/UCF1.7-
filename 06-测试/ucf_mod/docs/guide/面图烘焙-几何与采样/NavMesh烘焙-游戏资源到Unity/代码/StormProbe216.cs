using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// 2026-12-04：定位 nano30_quake_216，输出世界坐标、包围盒、Collider、NavMesh 采样结果。
[InitializeOnLoad]
public static class StormProbe216
{
    static StormProbe216()
    {
        EditorApplication.delayCall += Probe;
    }

    [MenuItem("Storm/Probe 216")]
    public static void Probe()
    {
        if (!Application.dataPath.Replace('\\', '/').EndsWith("/ExportedProject/Assets")) return;
        var go = GameObject.Find("nano30_quake_216");
        if (!go)
        {
            Debug.Log("[StormProbe216] not found");
            return;
        }
        var tr = go.transform;
        var r = go.GetComponent<Renderer>();
        var mc = go.GetComponent<MeshCollider>();
        var mf = go.GetComponent<MeshFilter>();
        Debug.Log("[StormProbe216] pos=" + tr.position + " lossyScale=" + tr.lossyScale +
                  " active=" + go.activeInHierarchy);
        if (r) Debug.Log("[StormProbe216] renderer bounds center=" + r.bounds.center + " size=" + r.bounds.size);
        if (mc) Debug.Log("[StormProbe216] MeshCollider enabled=" + mc.enabled +
                          " mesh=" + (mc.sharedMesh ? mc.sharedMesh.name : "null"));
        if (mf) Debug.Log("[StormProbe216] MeshFilter mesh=" + (mf.sharedMesh ? mf.sharedMesh.name : "null") +
                          " vcount=" + (mf.sharedMesh ? mf.sharedMesh.vertexCount : 0));
        Debug.Log("[StormProbe216] staticFlags=" + GameObjectUtility.GetStaticEditorFlags(go));

        Vector3 c = r ? r.bounds.center : tr.position;
        Sample(c, "center");
        Sample(new Vector3(c.x, c.y - 0.5f, c.z), "center-0.5");
        if (r)
        {
            var b = r.bounds;
            Sample(new Vector3(b.min.x, b.max.y, b.min.z), "corner-minmin");
            Sample(new Vector3(b.max.x, b.max.y, b.max.z), "corner-maxmax");
            Sample(new Vector3(b.center.x, b.center.y, b.min.z), "edge-zmin");
            Sample(new Vector3(b.center.x, b.center.y, b.max.z), "edge-zmax");
        }
        Debug.Log("[StormProbe216] done");
    }

    static void Sample(Vector3 p, string tag)
    {
        NavMeshHit hit;
        bool ok = NavMesh.SamplePosition(p, out hit, 30f, NavMesh.AllAreas);
        Debug.Log("[StormProbe216] sample " + tag + " at " + p + " -> " +
                  (ok ? (hit.position + " d=" + hit.distance) : "NO NAVMESH within 30m"));
    }
}
