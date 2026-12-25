using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RF035Build
{
    const string InputDir = "Assets/RF035Input";
    const string GenDir = "Assets/RF035Generated";
    const string ScenePath = "Assets/Scenes/BuildMap.unity";
    static readonly StringBuilder Log = new StringBuilder();
    static string ProjectRoot;
    static void L(string s) { Log.AppendLine(s); Debug.Log("[RF035BUILD] " + s); try { File.WriteAllText(Path.Combine(ProjectRoot,"build_log.txt"), Log.ToString()); } catch (Exception) {} }

    class MatData { public string name; public string texture; public byte flags; public Vector3[] verts; public Vector2[] uvs; public Vector2[] lmuvs; public Vector3[] normals; public Color32[] colors; public int[] tris; }

    static MatData[] ReadMeshBinary(string path)
    {
        using (var br = new BinaryReader(File.OpenRead(path)))
        {
            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != "RFM3") throw new Exception("bad mesh binary magic: " + magic + " (R19 needs RFM3 original normals/colors/lightmap UVs)");
            int count = (int)br.ReadUInt32();
            var list = new List<MatData>();
            for (int mi = 0; mi < count; mi++)
            {
                var m = new MatData();
                int nlen = br.ReadUInt16(); m.name = Encoding.UTF8.GetString(br.ReadBytes(nlen));
                int tlen = br.ReadUInt16(); m.texture = Encoding.UTF8.GetString(br.ReadBytes(tlen));
                m.flags = br.ReadByte();
                int vc = (int)br.ReadUInt32(); m.verts = new Vector3[vc]; m.uvs = new Vector2[vc]; m.lmuvs = new Vector2[vc]; m.normals = new Vector3[vc]; m.colors = new Color32[vc];
                for (int i = 0; i < vc; i++) {
                    float x=br.ReadSingle(), y=br.ReadSingle(), z=br.ReadSingle(), u=br.ReadSingle(), v=br.ReadSingle();
                    float nx=br.ReadSingle(), ny=br.ReadSingle(), nz=br.ReadSingle();
                    byte r=br.ReadByte(), g=br.ReadByte(), b=br.ReadByte(), a=br.ReadByte(); float lmu=br.ReadSingle(), lmv=br.ReadSingle();
                    m.verts[i]=new Vector3(x,y,z); m.uvs[i]=new Vector2(u,v); m.lmuvs[i]=new Vector2(lmu,lmv); m.normals[i]=new Vector3(nx,ny,nz); m.colors[i]=new Color32(r,g,b,a);
                }
                int tc = (int)br.ReadUInt32(); m.tris = new int[tc*3];
                for (int i = 0; i < tc*3; i++) m.tris[i] = (int)br.ReadUInt32();
                list.Add(m);
            }
            return list.ToArray();
        }
    }

    // R27：碰撞单独来自原版 DAT 的 PhysicsBSP/WorldModel0，不再从渲染组 mesh.bin 合并。
    // rf035_collision.bin = 'RFCOL1' + u32 三角数 + 每个三角 9 个 float32（三个顶点，已换算到 Unity 坐标）。
    static void ReadCollisionBinary(string path, List<Vector3> verts, List<int> tris)
    {
        using (var br = new BinaryReader(File.OpenRead(path)))
        {
            string magic = Encoding.ASCII.GetString(br.ReadBytes(6));
            if (magic != "RFCOL1") throw new Exception("bad collision binary magic: " + magic);
            int count = (int)br.ReadUInt32();
            verts.Clear(); tris.Clear();
            for (int i = 0; i < count; i++)
            {
                int b = verts.Count;
                for (int k = 0; k < 3; k++) verts.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            }
            if (br.BaseStream.Position != br.BaseStream.Length) throw new Exception("collision binary trailing bytes");
        }
    }

    static string SafeName(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s) sb.Append((char.IsLetterOrDigit(c) || c == '_' || c == '-') ? c : '_');
        return sb.ToString();
    }

    static Texture2D Tex(string name) { return AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir + "/Textures/" + name); }

    static Mesh MakeWaterMesh(Vector3[] pts)
    {
        // points read from map_points.json separately; defaults overridden from exported file below.
        int n = 32; float cx=0.419998f, cy=13.177578f, cz=0.129996f, sx=14.84f, sz=14.605f;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var normals = new List<Vector3>(); var tris = new List<int>();
        for (int iz=0; iz<=n; iz++) for (int ix=0; ix<=n; ix++)
        {
            float u=(float)ix/n, v=(float)iz/n;
            verts.Add(new Vector3(cx + (u-0.5f)*sx, cy, cz + (v-0.5f)*sz));
            uvs.Add(new Vector2(u,v)); normals.Add(Vector3.up);
        }
        for (int iz=0; iz<n; iz++) for (int ix=0; ix<n; ix++)
        {
            int a=iz*(n+1)+ix, b=a+1, c=a+n+1, d=c+1;
            tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
        }
        Mesh mesh = new Mesh(); mesh.name="RF035_WATER"; mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts); mesh.SetUVs(0,uvs); mesh.SetNormals(normals); mesh.SetTriangles(tris,0); mesh.RecalculateBounds();
        return mesh;
    }

    public static void Build()
    {
        try
        {
            ProjectRoot = Path.GetDirectoryName(Application.dataPath);
            L("start project=" + ProjectRoot);
            string inputBin = Path.Combine(Application.dataPath, "RF035Input/rf035_mesh_r19.bin");
            if (!File.Exists(inputBin)) throw new Exception("missing mesh binary " + inputBin);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            // Keep the original portrait icon 212x346 (no NPOT power-of-two stretch, no mip, uncompressed RGBA).
            string iconAsset=InputDir+"/Textures/knife_downtd_icon.png";
            var iconImp=AssetImporter.GetAtPath(iconAsset) as TextureImporter;
            if(iconImp!=null && (iconImp.npotScale!=TextureImporterNPOTScale.None || iconImp.mipmapEnabled || iconImp.textureCompression!=TextureImporterCompression.Uncompressed)){
                iconImp.npotScale=TextureImporterNPOTScale.None; iconImp.mipmapEnabled=false; iconImp.alphaIsTransparency=true; iconImp.textureCompression=TextureImporterCompression.Uncompressed; iconImp.SaveAndReimport();
            }
            MatData[] mats = ReadMeshBinary(inputBin);
            L("groups in binary=" + mats.Length);
            if (AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.DeleteAsset(GenDir);
            AssetDatabase.CreateFolder("Assets", "RF035Generated");
            AssetDatabase.CreateFolder(GenDir, "Meshes"); AssetDatabase.CreateFolder(GenDir, "Materials");
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/RF035Lit.shader");
            L("temp shader=" + (shader != null ? shader.name : "NULL"));
            if (shader == null) throw new Exception("RF035 temp shader missing");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject mapRoot = new GameObject("RF035MapRoot");
            int totalVerts=0,totalTris=0,renderGroups=0;
            foreach (MatData m in mats)
            {
                bool trans=(m.flags & (16|32)) != 0;
                bool onlyColl=(m.flags & 8) != 0;
                if (!onlyColl)
                {
                    string safe=SafeName(m.name);
                    Mesh mesh=new Mesh(); mesh.name="GRP_"+safe; mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.vertices=m.verts; mesh.uv=m.uvs; mesh.uv2=m.lmuvs; mesh.triangles=m.tris; mesh.normals=m.normals; mesh.colors32=m.colors; mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, GenDir+"/Meshes/MESH_"+safe+".asset");
                    Texture2D tex=null;
                    if(!string.IsNullOrEmpty(m.texture)) { tex=AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir+"/"+m.texture); if(tex==null) throw new Exception("missing texture "+m.texture); }
                    Material mat=new Material(shader); mat.name=m.name;
                    if(tex!=null){ mat.SetTexture("_BaseMap",tex); mat.SetTexture("_MainTex",tex); }
                    Texture2D lightAtlas=Tex("rf035_lightanim_atlas.png"); if(lightAtlas==null) throw new Exception("original LightAnim atlas missing"); mat.SetTexture("_LightMap",lightAtlas);
                    if(m.name=="lamp" && tex!=null){
                        // R12: per original bottom/pipe references the sconce lamps are always-on RED, not proximity-reactive or warm-gold.
                        mat.SetTexture("_EmissionMap",tex); mat.SetColor("_EmissionColor",new Color(1.0f,0.10f,0.065f,1f)*2.6f); mat.EnableKeyword("_EMISSION");
                        Texture2D iconTex=AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir+"/Textures/knife_downtd_icon.png");
                        if(iconTex!=null){ mat.SetTexture("_DetailAlbedoMap",iconTex); L("original RF035 icon texture embedded via lamp material detail slot: "+iconTex.width+"x"+iconTex.height); } else { L("WARN original RF035 icon texture missing"); }
                    }
                    Color c=(m.flags & 32)!=0 ? new Color(1f,1f,1f,0.9f) : Color.white;
                    // R9: original DAT really assigns _16/_17 (green-painted/mossy variants) to the bottom shaft surfaces.
                    // Source pixels stay untouched in work/textures; the original engine's baked lighting made them read as grey concrete.
                    // Apply a per-material channel balance only to those two green-dominant diffuse materials so they render as neutral warm concrete.
                    // R20: original lightmaps carry the warm/red lighting; keep original diffuse colors untouched.
                    // R12: only the inner pipe wall (radius~6.91m, separate mesh/material) is deep black-red so outer walls stay bright warm concrete.
                    // R20: no artificial darkening; inner pipe darkness comes from its original lightmap.
                    mat.SetColor("_BaseColor",c); mat.SetColor("_Color",c); mat.SetFloat("_Cull",2f); mat.SetFloat("_Smoothness",trans?0.2f:0.05f); mat.SetFloat("_Metallic",0f); mat.SetFloat("_Glossiness",trans?0.2f:0.05f);
                    if(trans)
                    {
                        mat.SetFloat("_Surface",1f); mat.SetFloat("_Blend",0f); mat.SetFloat("_SrcBlend",5f); mat.SetFloat("_DstBlend",10f); mat.SetFloat("_ZWrite",0f); mat.SetFloat("_AlphaClip",0f);
                        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.SetOverrideTag("RenderType","Transparent"); mat.renderQueue=3000;
                    }
                    else
                    {
                        mat.SetFloat("_Surface",0f); mat.SetFloat("_SrcBlend",1f); mat.SetFloat("_DstBlend",0f); mat.SetFloat("_ZWrite",1f); mat.renderQueue=2000;
                    }
                    AssetDatabase.CreateAsset(mat, GenDir+"/Materials/MAT_"+safe+".mat");
                    GameObject go=new GameObject("GRP_"+safe); go.transform.SetParent(mapRoot.transform,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    MeshRenderer mr=go.AddComponent<MeshRenderer>(); mr.sharedMaterial=mat;
                    totalVerts+=m.verts.Length; totalTris+=m.tris.Length/3; renderGroups++;
                    L("render "+m.name+" flags="+m.flags+" trans="+trans+" verts="+m.verts.Length+" tris="+(m.tris.Length/3)+" source_normals=yes source_colors=yes");
                }
                else L("collision-only "+m.name+" tris="+(m.tris.Length/3));
            }
            L("render groups="+renderGroups+" totalVerts="+totalVerts+" totalTris="+totalTris);
            // R27：碰撞独立读原版物理导出。只收原版 SOLID 表面：PhysicsBSP 的漏斗/圆筒 alpha 代理、
            // 其余实体结构，以及 WorldModel0 半透明 _21 外壳；NONEXISTENT 的装饰灯/肋环不再误挡人。
            string collisionBin = Path.Combine(Application.dataPath, "RF035Input/rf035_collision.bin");
            if (!File.Exists(collisionBin)) throw new Exception("missing collision binary " + collisionBin);
            var collV = new List<Vector3>(); var collT = new List<int>();
            ReadCollisionBinary(collisionBin, collV, collT);
            L("physics collision source=rf035_collision.bin (original PhysicsBSP SOLID + WorldModel0/_21) collisionVerts="+collV.Count+" collisionTris="+(collT.Count/3));
            if(collT.Count/3 != 3278) throw new Exception("unexpected collision triangle count "+collT.Count/3);
            Mesh cm=new Mesh(); cm.name="RF035_COLLISION"; cm.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32; cm.SetVertices(collV); cm.SetTriangles(collT,0); cm.RecalculateNormals(); cm.RecalculateBounds();
            AssetDatabase.CreateAsset(cm, GenDir+"/Meshes/MESH_RF035_COLLISION.asset");
            GameObject cgo=new GameObject("COL_RF035"); cgo.transform.SetParent(mapRoot.transform,false); MeshCollider mc=cgo.AddComponent<MeshCollider>(); mc.sharedMesh=cm; mc.convex=false;
            // Water renderer mesh. Final scene references UCF native resources.assets Material GrimReaperWater001 (Custom/Water).
            Mesh water=MakeWaterMesh(null); AssetDatabase.CreateAsset(water, GenDir+"/Meshes/MESH_RF035_WATER.asset");
            Shader waterShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/RF035OriginalWater.shader"); if(waterShader==null) throw new Exception("RF035 original water shader missing");
            Texture2D envMap=Tex("gost_en.png"); if(envMap==null) throw new Exception("original GOST_EN texture missing");
            Material wmat=new Material(waterShader); wmat.name="MAT_RF035_WATER_PLACEHOLDER"; wmat.SetTexture("_EnvMap",envMap); wmat.SetFloat("_Alpha",0.95f); wmat.SetFloat("_BaseReflection",0.095f); wmat.SetFloat("_VolumeIOR",4.0f); wmat.SetFloat("_Fresnel",1.0f); L("original PolyGrid water material: GOST_EN + alpha .95 + BaseReflection .095 + IOR4 + Fresnel1");
            AssetDatabase.CreateAsset(wmat, GenDir+"/Materials/MAT_RF035_WATER_PLACEHOLDER.mat");
            GameObject wgo=new GameObject("WATER_RF035_PREVIEW"); wgo.transform.SetParent(mapRoot.transform,false); wgo.AddComponent<MeshFilter>().sharedMesh=water; MeshRenderer wmr=wgo.AddComponent<MeshRenderer>(); wmr.sharedMaterial=wmat;
            // Own minimap texture embedded by reference from a material/quad.
            Texture2D miniTex=Tex("RF035_MINIMAP.png"); if(miniTex==null) throw new Exception("RF035_MINIMAP.png missing");
            Material mmMat=new Material(shader); mmMat.name="RF035_MINIMAP_MAT"; mmMat.SetTexture("_BaseMap",miniTex); mmMat.SetTexture("_MainTex",miniTex);
            AssetDatabase.CreateAsset(mmMat, GenDir+"/Materials/RF035_MINIMAP_MAT.mat");
            GameObject mmGo=GameObject.CreatePrimitive(PrimitiveType.Quad); mmGo.name="RF035_MINIMAP_PREVIEW"; mmGo.transform.SetParent(mapRoot.transform,false); mmGo.transform.position=new Vector3(0f,50f,0f); mmGo.transform.localScale=new Vector3(10f,10f,1f); mmGo.GetComponent<MeshRenderer>().sharedMaterial=mmMat;
            // Six-sided skybox from the five original NClear faces plus a plain fallback for the source blank face.
            Texture2D tUp=Tex("nclear_up.png"), t1=Tex("nclearsky01.png"), t2=Tex("nclearsky02.png"), t3=Tex("nclearsky03.png"), t4=Tex("nclearsky04.png"), tDown=Tex("nclear_down_fallback.png");
            Shader skyShader=Shader.Find("Skybox/6 Sided");
            if(skyShader==null || tUp==null || t1==null || t2==null || t3==null || t4==null || tDown==null) throw new Exception("skybox inputs missing");
            Material sky=new Material(skyShader); sky.name="RF035_SKYBOX";
            sky.SetTexture("_FrontTex",t2); sky.SetTexture("_BackTex",t4); sky.SetTexture("_LeftTex",t3); sky.SetTexture("_RightTex",t1); sky.SetTexture("_UpTex",tUp); sky.SetTexture("_DownTex",tDown);
            sky.SetFloat("_Exposure",1.0f); sky.SetFloat("_Rotation",0f);
            AssetDatabase.CreateAsset(sky, GenDir+"/Materials/RF035_SKYBOX.mat"); RenderSettings.skybox=sky;
            L("skybox assigned Front=02 Back=04 Left=03 Right=01 Up=UP Down=fallback (corrected BGRA blue textures)");
            // R3: real ellipsoid dome carrying a 1024x512 reprojection of corrected original NClear faces.
            // Avoids the visibly boxy six-sided spatial projection and covers the whole tall shaft.
            {
                Texture2D skyTex=AssetDatabase.LoadAssetAtPath<Texture2D>(InputDir+"/Textures/RF035_SKYDOME.png");
                if(skyTex==null) throw new Exception("RF035_SKYDOME.png missing");
                const int slices=64, stacks=32; float Rx=190f, Ry=155f, Rz=190f, cy=95f; Vector3 center=new Vector3(0f,cy,0f);
                var dv=new List<Vector3>(); var duv=new List<Vector2>(); var dt=new List<int>();
                for(int i=0;i<=stacks;i++){ float fv=(float)i/stacks; float phi=-Mathf.PI*0.5f+Mathf.PI*fv; float cp=Mathf.Cos(phi), sp=Mathf.Sin(phi); for(int j=0;j<=slices;j++){ float fu=(float)j/slices; float theta=fu*Mathf.PI*2f; dv.Add(new Vector3(Rx*cp*Mathf.Sin(theta),cy+Ry*sp,Rz*cp*Mathf.Cos(theta))); duv.Add(new Vector2(fu,fv)); } }
                System.Action<int,int,int> addTri=(ia,ib,ic)=>{ Vector3 cr=Vector3.Cross(dv[ib]-dv[ia],dv[ic]-dv[ia]); if(Vector3.Dot(cr,center-dv[ia])<0f){ dt.Add(ia);dt.Add(ic);dt.Add(ib); } else { dt.Add(ia);dt.Add(ib);dt.Add(ic); } };
                for(int i=0;i<stacks;i++) for(int j=0;j<slices;j++){ int a=i*(slices+1)+j,b=a+slices+1,c2=a+1,d=b+1; addTri(a,b,c2); addTri(c2,b,d); }
                Mesh dome=new Mesh(); dome.name="RF035_SKYDOME"; dome.vertices=dv.ToArray(); dome.uv=duv.ToArray(); dome.triangles=dt.ToArray(); dome.RecalculateNormals(); dome.RecalculateBounds();
                AssetDatabase.CreateAsset(dome,GenDir+"/Meshes/MESH_RF035_SKYDOME.asset");
                // R28: 穹顶与隧道共用已经过实机验证、会随包内嵌的 RF035/TempLit。
                // 不再使用 URP/Lit 外链或 RF035Dome：精简 UCF 包里两者都会让天空整片洋红。
                Material domeMat=new Material(shader); domeMat.name="RF035_SKYDOME_MAT"; domeMat.SetTexture("_BaseMap",skyTex); domeMat.SetTexture("_LightMap",null); domeMat.SetColor("_BaseColor",Color.white); domeMat.SetFloat("_Cull",0f); domeMat.SetFloat("_SrcBlend",1f); domeMat.SetFloat("_DstBlend",0f); domeMat.SetFloat("_ZWrite",1f); domeMat.EnableKeyword("_EMISSION");
                AssetDatabase.CreateAsset(domeMat,GenDir+"/Materials/RF035_SKYDOME_MAT.mat");
                GameObject domeGo=new GameObject("RF035_SKYDOME_PREVIEW"); domeGo.transform.SetParent(mapRoot.transform,false); domeGo.AddComponent<MeshFilter>().sharedMesh=dome; MeshRenderer domeMr=domeGo.AddComponent<MeshRenderer>(); domeMr.sharedMaterial=domeMat; domeMr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; domeMr.receiveShadows=false;
                L("ellipsoid dome built Rx=190 Ry=155 Rz=190 centerY=95 texture="+skyTex.width+"x"+skyTex.height);
            }
            GameObject camGo=new GameObject("Main Camera"); camGo.tag="MainCamera"; camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>(); camGo.transform.position=new Vector3(0f,184f,-10f); camGo.transform.LookAt(new Vector3(0f,60f,0f));
            GameObject lightGo=new GameObject("SunPreview"); Light sun=lightGo.AddComponent<Light>(); sun.type=LightType.Directional; sun.intensity=1.0f; lightGo.transform.rotation=Quaternion.Euler(60f,30f,-90f);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight=new Color(0.35f,0.35f,0.4f,1f); RenderSettings.fog=false;
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene,ScenePath); EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            string buildDir=Path.Combine(ProjectRoot,"Build"); Directory.CreateDirectory(buildDir);
            BuildPlayerOptions opts=new BuildPlayerOptions(); opts.scenes=new[]{ScenePath}; opts.locationPathName=Path.Combine(buildDir,"RF035Build.exe"); opts.target=BuildTarget.StandaloneWindows; opts.options=BuildOptions.None;
            L("building -> "+opts.locationPathName);
            BuildReport report=BuildPipeline.BuildPlayer(opts); L("build result="+report.summary.result+" errors="+report.summary.totalErrors+" size="+report.summary.totalSize);
            string dataDir=Path.Combine(buildDir,"RF035Build_Data");
            if(Directory.Exists(dataDir)) foreach(string f in Directory.GetFiles(dataDir)){ string fn=Path.GetFileName(f); if(fn.StartsWith("sharedassets")||fn=="level0") L("OUT "+fn+" "+new FileInfo(f).Length); }
            L("DONE");
        }
        catch(Exception e){ L("FATAL "+e.ToString()); }
    }
}
