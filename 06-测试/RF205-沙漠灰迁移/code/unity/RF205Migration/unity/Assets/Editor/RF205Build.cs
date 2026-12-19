using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RF205Build
{
    const string InputDir = "Assets/RF205Input";
    const string GenDir = "Assets/RF205Generated";
    const string ScenePath = "Assets/Scenes/BuildMap.unity";
    static readonly StringBuilder Log = new StringBuilder();
    static string ProjectRoot;

    static void L(string s)
    {
        Log.AppendLine(s);
        Debug.Log("[RF205BUILD] " + s);
        try { File.WriteAllText(Path.Combine(ProjectRoot, "build_log.txt"), Log.ToString()); } catch (Exception) { }
    }

    class MatData
    {
        public string name;
        public string texture;
        public byte flags;
        public Vector3[] verts;
        public Vector2[] uvs;
        public int[] tris;
    }

    static MatData[] ReadMeshBinary(string path)
    {
        using (var br = new BinaryReader(File.OpenRead(path)))
        {
            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "RFM1") throw new Exception("bad mesh binary magic: " + magic);
            int count = (int)br.ReadUInt32();
            var list = new List<MatData>();
            for (int mi = 0; mi < count; mi++)
            {
                var m = new MatData();
                int nlen = br.ReadUInt16();
                m.name = Encoding.UTF8.GetString(br.ReadBytes(nlen));
                int tlen = br.ReadUInt16();
                m.texture = Encoding.UTF8.GetString(br.ReadBytes(tlen));
                m.flags = br.ReadByte();
                int vc = (int)br.ReadUInt32();
                m.verts = new Vector3[vc];
                m.uvs = new Vector2[vc];
                for (int i = 0; i < vc; i++)
                {
                    float x = br.ReadSingle(); float y = br.ReadSingle(); float z = br.ReadSingle();
                    float u = br.ReadSingle(); float v = br.ReadSingle();
                    m.verts[i] = new Vector3(x, y, z);
                    m.uvs[i] = new Vector2(u, v);
                }
                int tc = (int)br.ReadUInt32();
                m.tris = new int[tc * 3];
                for (int i = 0; i < tc * 3; i++) m.tris[i] = (int)br.ReadUInt32();
                list.Add(m);
            }
            return list.ToArray();
        }
    }

    static string SafeName(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s) sb.Append((char.IsLetterOrDigit(c) || c == '_' || c == '-') ? c : '_');
        return sb.ToString();
    }

    // 碰撞表面分类：控制台/场景会按 tag 区分弹孔（Stone=20002、Metal=20001、Wood=20003、Dirt=20000）。
    const int CAT_STONE = 0, CAT_METAL = 1, CAT_WOOD = 2, CAT_DIRT = 3;
    static readonly string[] CatNames = { "STONE", "METAL", "WOOD", "DIRT" };
    static readonly string[] MetalMats = { "sbox_01", "sbox_02", "dust05_whitestill" };
    static readonly string[] WoodMats = {
        "italy_obj_box_001-1", "tboxtop", "dust_bigdoor1", "dust_bigdoor2", "dust_kidoor2",
        "dust06_01", "dust06_02", "dust06_03", "dust06_04", "dust06_05",
        "dust10_01", "maxican-wdow02"
    };
    static int SurfaceCategory(MatData m)
    {
        if ((m.flags & 8) != 0) return CAT_DIRT;
        string n = (m.name ?? "").ToLowerInvariant();
        if (n == "alpha") return CAT_DIRT;
        if (Array.IndexOf(MetalMats, n) >= 0) return CAT_METAL;
        if (Array.IndexOf(WoodMats, n) >= 0) return CAT_WOOD;
        return CAT_STONE;
    }

    public static void Build()
    {
        try
        {
            ProjectRoot = Path.GetDirectoryName(Application.dataPath);
            L("start project=" + ProjectRoot);
            string inputBin = Path.Combine(Application.dataPath, "RF205Input/rf205_mesh.bin");
            L("input=" + inputBin + " exists=" + File.Exists(inputBin));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            MatData[] mats = ReadMeshBinary(inputBin);
            L("materials in binary=" + mats.Length);
            if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
            AssetDatabase.CreateFolder("Assets", "RF205Generated");
            AssetDatabase.CreateFolder(GenDir, "Meshes");
            AssetDatabase.CreateFolder(GenDir, "Materials");
            AssetDatabase.CreateFolder("Assets", "Scenes");
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/RF205Lit.shader");
            L("shader=" + (shader != null ? shader.name : "NULL"));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject mapRoot = new GameObject("RF205MapRoot");
            int totalVerts = 0, totalTris = 0;
            var collVerts = new List<Vector3>[4];
            var collTris = new List<int>[4];
            for (int c = 0; c < 4; c++) { collVerts[c] = new List<Vector3>(); collTris[c] = new List<int>(); }
            foreach (MatData m in mats)
            {
                if ((m.flags & 1) != 0) { L("skip sky mesh group " + m.name); continue; }
                int cat = SurfaceCategory(m);
                if ((m.flags & 8) != 0)
                {
                    int cb = collVerts[cat].Count;
                    collVerts[cat].AddRange(m.verts);
                    for (int i = 0; i < m.tris.Length; i++) collTris[cat].Add(cb + m.tris[i]);
                    L("collision-only group " + m.name + " -> " + CatNames[cat] + " verts=" + m.verts.Length + " tris=" + (m.tris.Length / 3));
                    continue;
                }
                string safe = SafeName(m.name);
                Mesh mesh = new Mesh();
                mesh.name = "GRP_" + safe;
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = m.verts;
                mesh.uv = m.uvs;
                mesh.triangles = m.tris;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, GenDir + "/Meshes/MESH_" + safe + ".asset");
                Texture2D tex = null;
                if (!string.IsNullOrEmpty(m.texture))
                {
                    string texPath = InputDir + "/" + m.texture;
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                    if (tex == null) L("WARN texture missing " + texPath);
                }
                Material mat = new Material(shader);
                mat.name = m.name;
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetTexture("_MainTex", tex);
                }
                mat.SetColor("_BaseColor", (m.flags & 2) != 0 ? new Color(0.55f, 0.55f, 0.58f, 1f) : Color.white);
                mat.SetColor("_Color", (m.flags & 2) != 0 ? new Color(0.55f, 0.55f, 0.58f, 1f) : Color.white);
                mat.SetFloat("_Cull", 2f);
                mat.SetFloat("_Smoothness", 0.05f);
                mat.SetFloat("_Metallic", 0f);
                AssetDatabase.CreateAsset(mat, GenDir + "/Materials/MAT_" + safe + ".mat");
                GameObject go = new GameObject("GRP_" + safe);
                go.transform.SetParent(mapRoot.transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                totalVerts += m.verts.Length;
                totalTris += m.tris.Length / 3;
                L("render group " + m.name + " -> collision " + CatNames[cat] + " tris=" + (m.tris.Length / 3));
                {
                    int baseIndex = collVerts[cat].Count;
                    collVerts[cat].AddRange(m.verts);
                    for (int i = 0; i < m.tris.Length; i++) collTris[cat].Add(baseIndex + m.tris[i]);
                }
            }
            // 天空盒：不用天空网格，改为 Unity 六面天空盒材质引用 6 张 EagleSky 贴图。
            {
                Texture2D tFR = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/EagleSky_FR.png");
                Texture2D tBK = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/EagleSky_BK.png");
                Texture2D tLF = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/EagleSky_LF.png");
                Texture2D tRT = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/EagleSky_RT.png");
                Texture2D tUP = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/EagleSky_UP.png");
                Texture2D tDN = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/EagleSky_bottom.png");
                Shader skyShader = Shader.Find("Skybox/6 Sided");
                L("skybox textures=" + (tFR!=null) + "," + (tBK!=null) + "," + (tLF!=null) + "," + (tRT!=null) + "," + (tUP!=null) + "," + (tDN!=null) + " shader=" + (skyShader != null ? skyShader.name : "NULL"));
                if (skyShader != null && tFR != null && tBK != null && tLF != null && tRT != null && tUP != null && tDN != null)
                {
                    Material sky = new Material(skyShader);
                    sky.name = "RF205_SKYBOX";
                    sky.SetTexture("_FrontTex", tFR);
                    sky.SetTexture("_BackTex", tBK);
                    sky.SetTexture("_LeftTex", tLF);
                    sky.SetTexture("_RightTex", tRT);
                    sky.SetTexture("_UpTex", tUP);
                    sky.SetTexture("_DownTex", tDN);
                    AssetDatabase.CreateAsset(sky, GenDir + "/Materials/RF205_SKYBOX.mat");
                    RenderSettings.skybox = sky;
                    L("skybox material created");
                }
            }
            // 小地图：独立 512x512 俯视图（蓝灰工程图风格），用材质引用让 Unity 把 Texture2D 打进资源
            {
                Texture2D miniTex = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/RF205_MINIMAP.png");
                L("minimap texture=" + (miniTex != null ? miniTex.name : "NULL"));
                if (miniTex == null) throw new Exception("RF205_MINIMAP.png missing");
                Material mmMat = new Material(shader);
                mmMat.name = "RF205_MINIMAP_MAT";
                mmMat.SetTexture("_BaseMap", miniTex);
                mmMat.SetTexture("_MainTex", miniTex);
                AssetDatabase.CreateAsset(mmMat, GenDir + "/Materials/RF205_MINIMAP_MAT.mat");
                GameObject mmGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mmGo.name = "RF205_MINIMAP_PREVIEW";
                mmGo.transform.SetParent(mapRoot.transform, false);
                mmGo.transform.position = new Vector3(0f, 50f, 0f);
                mmGo.transform.localScale = new Vector3(10f, 10f, 1f);
                mmGo.GetComponent<MeshRenderer>().sharedMaterial = mmMat;
                L("minimap material created");
            }
            // 椭圆体天空罩：原始 EagleSky 6 面重投影为等距柱状全景，贴到真正的椭球内表面网格。
            // 取代 Skybox/6 Sided（立方体面导致方形/折角）；使用普通 URP/Lit 网格材质承载，并关闭阴影。
            {
                Texture2D skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/RF205_SKYDOME.png");
                L("skydome texture=" + (skyTex != null ? skyTex.name + " " + skyTex.width + "x" + skyTex.height : "NULL"));
                if (skyTex == null) throw new Exception("RF205_SKYDOME.png missing");
                const int slices = 64, stacks = 32;
                float Rx = 440f, Ry = 260f, Rz = 380f, cy = 8f;
                Vector3 center = new Vector3(0f, cy, 0f);
                var dv = new List<Vector3>(); var duv = new List<Vector2>(); var dt = new List<int>();
                for (int i = 0; i <= stacks; i++)
                {
                    float fv = (float)i / stacks;
                    float phi = -Mathf.PI * 0.5f + Mathf.PI * fv;
                    float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                    for (int j = 0; j <= slices; j++)
                    {
                        float fu = (float)j / slices;
                        float theta = fu * Mathf.PI * 2f;
                        dv.Add(new Vector3(Rx * cp * Mathf.Sin(theta), cy + Ry * sp, Rz * cp * Mathf.Cos(theta)));
                        duv.Add(new Vector2(fu, fv));
                    }
                }
                System.Action<int,int,int> addTri = (ia, ib, ic) =>
                {
                    Vector3 cr = Vector3.Cross(dv[ib] - dv[ia], dv[ic] - dv[ia]);
                    if (Vector3.Dot(cr, center - dv[ia]) < 0f) { dt.Add(ia); dt.Add(ic); dt.Add(ib); }
                    else { dt.Add(ia); dt.Add(ib); dt.Add(ic); }
                };
                for (int i = 0; i < stacks; i++)
                    for (int j = 0; j < slices; j++)
                    {
                        int a = i * (slices + 1) + j, b = a + slices + 1, c2 = a + 1, d = b + 1;
                        addTri(a, b, c2); addTri(c2, b, d);
                    }
                Mesh dome = new Mesh(); dome.name = "RF205_SKYDOME";
                dome.vertices = dv.ToArray(); dome.uv = duv.ToArray(); dome.triangles = dt.ToArray();
                dome.RecalculateNormals(); dome.RecalculateBounds();
                AssetDatabase.CreateAsset(dome, GenDir + "/Meshes/MESH_RF205_SKYDOME.asset");
                Material domeMat = new Material(shader);
                domeMat.name = "RF205_SKYDOME_MAT";
                domeMat.SetTexture("_BaseMap", skyTex); domeMat.SetTexture("_MainTex", skyTex);
                domeMat.SetTexture("_EmissionMap", skyTex); domeMat.SetColor("_EmissionColor", new Color(1f, 1f, 1f, 1f)); domeMat.EnableKeyword("_EMISSION");
                domeMat.SetColor("_BaseColor", Color.white); domeMat.SetColor("_Color", Color.white); domeMat.SetFloat("_Cull", 0f); domeMat.SetFloat("_Smoothness", 0f); domeMat.SetFloat("_Metallic", 0f);
                AssetDatabase.CreateAsset(domeMat, GenDir + "/Materials/RF205_SKYDOME_MAT.mat");
                GameObject domeGo = new GameObject("RF205_SKYDOME_PREVIEW");
                domeGo.transform.SetParent(mapRoot.transform, false);
                domeGo.AddComponent<MeshFilter>().sharedMesh = dome;
                MeshRenderer domeMr = domeGo.AddComponent<MeshRenderer>(); domeMr.sharedMaterial = domeMat; domeMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; domeMr.receiveShadows = false;
                L("skydome ellipsoid mesh created: Rx=" + Rx + " Ry=" + Ry + " Rz=" + Rz + " centerY=" + cy);
            }
            for (int c = 0; c < 4; c++)
            {
                L("collision category " + CatNames[c] + " verts=" + collVerts[c].Count + " tris=" + (collTris[c].Count / 3));
                if (collVerts[c].Count == 0 || collTris[c].Count == 0) throw new Exception("empty collision category " + CatNames[c]);
                Mesh cm = new Mesh();
                cm.name = "RF205_COLLISION_" + CatNames[c];
                cm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                cm.vertices = collVerts[c].ToArray();
                cm.triangles = collTris[c].ToArray();
                cm.RecalculateNormals();
                cm.RecalculateBounds();
                AssetDatabase.CreateAsset(cm, GenDir + "/Meshes/MESH_RF205_COLLISION_" + CatNames[c] + ".asset");
                // 预览场景里挂一个 MeshCollider 引用，保证四个碰撞 Mesh 会打进播放器资源
                GameObject cc = new GameObject("COL_" + CatNames[c]);
                cc.transform.SetParent(mapRoot.transform, false);
                MeshCollider cmc = cc.AddComponent<MeshCollider>();
                cmc.sharedMesh = cm;
                cmc.convex = false;
            }
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 80f, -150f);
            camGo.transform.LookAt(new Vector3(0f, 10f, 0f));
            GameObject lightGo = new GameObject("Sun");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f, 1f);
            RenderSettings.fog = false;
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            int collV = 0, collT = 0;
            for (int c = 0; c < 4; c++) { collV += collVerts[c].Count; collT += collTris[c].Count / 3; }
            L("scene saved; totalVerts=" + totalVerts + " totalTris=" + totalTris + " collisionVerts=" + collV + " collisionTris=" + collT);
            string buildDir = Path.Combine(ProjectRoot, "Build");
            Directory.CreateDirectory(buildDir);
            BuildPlayerOptions opts = new BuildPlayerOptions();
            opts.scenes = new[] { ScenePath };
            opts.locationPathName = Path.Combine(buildDir, "RF205Build.exe");
            opts.target = BuildTarget.StandaloneWindows;
            opts.options = BuildOptions.None;
            L("building -> " + opts.locationPathName);
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            L("build result=" + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            string dataDir = Path.Combine(buildDir, "RF205Build_Data");
            if (Directory.Exists(dataDir))
                foreach (string f in Directory.GetFiles(dataDir))
                {
                    string fn = Path.GetFileName(f);
                    if (fn.StartsWith("sharedassets") || fn == "level0") L("OUT " + fn + " " + new FileInfo(f).Length);
                }
            L("DONE");
        }
        catch (Exception e)
        {
            L("FATAL " + e.ToString());
        }
    }
}
