using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public static class MonkeyKingRigFactory
{
	public struct BuiltRigRefs
	{
		public Transform Avatar1PRoot;

		public Transform Root1P;

		public Transform Weapon1PRoot;

		public Animator Animator1P;

		public Transform Staff1P_L;

		public Transform Staff1P_R;

		public Transform Staff1P_M;

		public Transform Avatar3PRoot;

		public Transform Root3P;

		public Transform SpineBase3P;

		public Transform Spine1_3P;

		public Transform Spine2_3P;

		public Transform Head3P;

		public Transform LeftWeapon3P;

		public Transform Weapon3PRoot;

		public Animator Animator3P;

		public Transform Staff3P_R;

		public Transform Staff3P_L;

		public Transform Staff3P_M;
	}

	private static Material _cachedParticleMat;

	public static BuiltRigRefs BuildOrBindRig(MonkeyKingHeroPawn pawn, MonkeyKingConfigSO config, Transform cameraPivot)
	{
		BuiltRigRefs refs = default(BuiltRigRefs);
		if (config != null && config.Avatar1PPrefab != null)
		{
			GameObject gameObject = Object.Instantiate(config.Avatar1PPrefab, cameraPivot, worldPositionStays: false);
			gameObject.name = "Bio_MonkeyKing_1P";
			gameObject.transform.localPosition = Vector3.zero;
			gameObject.transform.localRotation = Quaternion.identity;
			refs.Avatar1PRoot = gameObject.transform;
			refs.Animator1P = gameObject.GetComponentInChildren<Animator>();
			refs.Root1P = FindDeepChild(refs.Avatar1PRoot, "Root") ?? refs.Avatar1PRoot;
			if (config.Weapon1PPrefab != null)
			{
				GameObject gameObject2 = Object.Instantiate(config.Weapon1PPrefab, refs.Root1P, worldPositionStays: false);
				refs.Weapon1PRoot = gameObject2.transform;
			}
			else
			{
				refs.Weapon1PRoot = refs.Avatar1PRoot;
			}
			refs.Staff1P_L = FindDeepChild(refs.Avatar1PRoot, "EffectSocket_L") ?? CreateSocket(refs.Weapon1PRoot, "EffectSocket_L", new Vector3(0f, -0.55f, 0f));
			refs.Staff1P_R = FindDeepChild(refs.Avatar1PRoot, "EffectSocket_R") ?? CreateSocket(refs.Weapon1PRoot, "EffectSocket_R", new Vector3(0f, 0.55f, 0f));
			refs.Staff1P_M = FindDeepChild(refs.Avatar1PRoot, "EffectSocket_M") ?? CreateSocket(refs.Weapon1PRoot, "EffectSocket_M", Vector3.zero);
		}
		else
		{
			BuildProcedural1PRig(cameraPivot, ref refs);
		}
		if (config != null && config.Avatar3PPrefab != null)
		{
			GameObject gameObject3 = Object.Instantiate(config.Avatar3PPrefab, pawn.transform, worldPositionStays: false);
			gameObject3.name = "Bio_MonkeyKing_3P";
			refs.Avatar3PRoot = gameObject3.transform;
			refs.Animator3P = gameObject3.GetComponentInChildren<Animator>();
			refs.Root3P = FindDeepChild(refs.Avatar3PRoot, "b_Root") ?? refs.Avatar3PRoot;
			refs.SpineBase3P = FindDeepChild(refs.Avatar3PRoot, "b_Spine");
			refs.Spine1_3P = FindDeepChild(refs.Avatar3PRoot, "b_Spine1");
			refs.Spine2_3P = FindDeepChild(refs.Avatar3PRoot, "b_Spine2");
			refs.Head3P = FindDeepChild(refs.Avatar3PRoot, "b_Head");
			refs.LeftWeapon3P = FindDeepChild(refs.Avatar3PRoot, "b_LeftWeapon") ?? refs.Root3P;
			Transform transform = FindDeepChild(refs.Avatar3PRoot, "Weapon_Root");
			if (config.Weapon3PPrefab != null)
			{
				GameObject gameObject4 = Object.Instantiate(config.Weapon3PPrefab, refs.LeftWeapon3P, worldPositionStays: false);
				refs.Weapon3PRoot = gameObject4.transform;
			}
			else if (transform != null)
			{
				refs.Weapon3PRoot = transform;
			}
			else
			{
				refs.Weapon3PRoot = BuildProceduralJinGuBangStaff(refs.LeftWeapon3P, "CF_SunWuKong_W_3P_Go", 2.05f, 0.036f, out refs.Staff3P_L, out refs.Staff3P_M, out refs.Staff3P_R, is1P: false);
			}
			refs.Staff3P_R = FindDeepChild(refs.Weapon3PRoot, "R") ?? refs.Staff3P_R ?? CreateSocket(refs.Weapon3PRoot, "R", new Vector3(0f, 0.85f, 0f));
			refs.Staff3P_L = FindDeepChild(refs.Weapon3PRoot, "L") ?? refs.Staff3P_L ?? CreateSocket(refs.Weapon3PRoot, "L", new Vector3(0f, -0.85f, 0f));
			refs.Staff3P_M = FindDeepChild(refs.Weapon3PRoot, "Weapon_Root") ?? refs.Staff3P_M ?? CreateSocket(refs.Weapon3PRoot, "Weapon_Root", Vector3.zero);
		}
		else
		{
			BuildProcedural3PRig(pawn.transform, ref refs);
		}
		if (refs.Avatar3PRoot != null)
		{
			MonkeyKingAnimEventReceiver monkeyKingAnimEventReceiver = refs.Avatar3PRoot.GetComponent<MonkeyKingAnimEventReceiver>();
			if (monkeyKingAnimEventReceiver == null)
			{
				monkeyKingAnimEventReceiver = refs.Avatar3PRoot.gameObject.AddComponent<MonkeyKingAnimEventReceiver>();
			}
			monkeyKingAnimEventReceiver.Bind(pawn);
		}
		return refs;
	}

	private static void BuildProcedural1PRig(Transform cameraPivot, ref BuiltRigRefs refs)
	{
		GameObject gameObject = new GameObject("Bio_MonkeyKing_1P_Procedural");
		gameObject.transform.SetParent(cameraPivot, worldPositionStays: false);
		refs.Avatar1PRoot = gameObject.transform;
		refs.Root1P = CreateSocket(refs.Avatar1PRoot, "Root", Vector3.zero);
		Material mat = CreateCompatibleMaterial("Mat_MK_GoldArmor", new Color(0.95f, 0.75f, 0.2f), 0.75f, 0.72f);
		Material mat2 = CreateCompatibleMaterial("Mat_MK_Crimson", new Color(0.68f, 0.1f, 0.09f), 0.15f, 0.4f);
		GameObject gameObject2 = new GameObject("CF_SunWuKong_W_1P_Go");
		gameObject2.transform.SetParent(refs.Root1P, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0.34f, -0.26f, 0.62f);
		gameObject2.transform.localRotation = Quaternion.Euler(18f, -24f, 34f);
		refs.Weapon1PRoot = gameObject2.transform;
		CreatePrimitivePart(PrimitiveType.Capsule, "RightBracer_1P", gameObject2.transform, new Vector3(0.08f, -0.22f, -0.18f), new Vector3(65f, -15f, 0f), new Vector3(0.09f, 0.22f, 0.09f), mat);
		CreatePrimitivePart(PrimitiveType.Capsule, "LeftSleeve_1P", gameObject2.transform, new Vector3(-0.18f, -0.3f, -0.1f), new Vector3(58f, 25f, 0f), new Vector3(0.085f, 0.2f, 0.085f), mat2);
		BuildProceduralJinGuBangStaff(gameObject2.transform, "JinGuBang_Mesh_1P", 1.55f, 0.032f, out refs.Staff1P_L, out refs.Staff1P_M, out refs.Staff1P_R, is1P: true);
	}

	private static void BuildProcedural3PRig(Transform pawnRoot, ref BuiltRigRefs refs)
	{
		GameObject gameObject = new GameObject("Bio_MonkeyKing_3P_Procedural");
		gameObject.transform.SetParent(pawnRoot, worldPositionStays: false);
		refs.Avatar3PRoot = gameObject.transform;
		Material mat = CreateCompatibleMaterial("Mat_MK3P_Gold", new Color(0.96f, 0.76f, 0.22f), 0.78f, 0.75f);
		Material mat2 = CreateCompatibleMaterial("Mat_MK3P_Crimson", new Color(0.72f, 0.11f, 0.1f), 0.15f, 0.45f);
		Material mat3 = CreateCompatibleMaterial("Mat_MK3P_Iron", new Color(0.16f, 0.15f, 0.17f), 0.65f, 0.55f);
		Material mat4 = CreateCompatibleMaterial("Mat_MK3P_Fur", new Color(0.62f, 0.4f, 0.18f), 0.05f, 0.3f);
		Material mat5 = CreateCompatibleMaterial("Mat_MK3P_Plume", new Color(1f, 0.36f, 0.12f), 0.2f, 0.6f, new Color(0.45f, 0.12f, 0.02f));
		refs.Root3P = CreateSocket(refs.Avatar3PRoot, "b_Root", Vector3.zero);
		CreatePrimitivePart(PrimitiveType.Capsule, "LeftLeg", refs.Root3P, new Vector3(-0.16f, 0.45f, 0f), Vector3.zero, new Vector3(0.15f, 0.45f, 0.15f), mat3);
		CreatePrimitivePart(PrimitiveType.Capsule, "RightLeg", refs.Root3P, new Vector3(0.16f, 0.45f, 0f), Vector3.zero, new Vector3(0.15f, 0.45f, 0.15f), mat3);
		refs.SpineBase3P = CreateSocket(refs.Root3P, "b_Spine", new Vector3(0f, 0.92f, 0f));
		CreatePrimitivePart(PrimitiveType.Cylinder, "WaistSash", refs.SpineBase3P, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.36f, 0.1f, 0.26f), mat);
		refs.Spine1_3P = CreateSocket(refs.SpineBase3P, "b_Spine1", new Vector3(0f, 0.18f, 0f));
		CreatePrimitivePart(PrimitiveType.Cube, "LowerCuirass", refs.Spine1_3P, new Vector3(0f, 0.1f, 0f), Vector3.zero, new Vector3(0.38f, 0.22f, 0.24f), mat2);
		refs.Spine2_3P = CreateSocket(refs.Spine1_3P, "b_Spine2", new Vector3(0f, 0.2f, 0f));
		CreatePrimitivePart(PrimitiveType.Cube, "ChestArmor", refs.Spine2_3P, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.44f, 0.26f, 0.26f), mat);
		CreatePrimitivePart(PrimitiveType.Sphere, "ShoulderL", refs.Spine2_3P, new Vector3(-0.3f, 0.2f, 0f), Vector3.zero, new Vector3(0.2f, 0.16f, 0.2f), mat);
		CreatePrimitivePart(PrimitiveType.Sphere, "ShoulderR", refs.Spine2_3P, new Vector3(0.3f, 0.2f, 0f), Vector3.zero, new Vector3(0.2f, 0.16f, 0.2f), mat);
		CreatePrimitivePart(PrimitiveType.Cube, "BattleCape", refs.Spine2_3P, new Vector3(0f, -0.18f, -0.16f), new Vector3(10f, 0f, 0f), new Vector3(0.42f, 0.78f, 0.03f), mat2);
		Material mat6 = CreateCompatibleMaterial("Mat_MK3P_FieryEye", new Color(1f, 0.85f, 0.2f), 0.1f, 0.95f, new Color(1.6f, 0.75f, 0.1f));
		refs.Head3P = CreateSocket(refs.Spine2_3P, "b_Head", new Vector3(0f, 0.34f, 0f));
		CreatePrimitivePart(PrimitiveType.Sphere, "MonkeyHead", refs.Head3P, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.26f, 0.28f, 0.26f), mat4);
		CreatePrimitivePart(PrimitiveType.Sphere, "FieryEye_L", refs.Head3P, new Vector3(-0.055f, 0.135f, 0.115f), Vector3.zero, new Vector3(0.045f, 0.032f, 0.03f), mat6);
		CreatePrimitivePart(PrimitiveType.Sphere, "FieryEye_R", refs.Head3P, new Vector3(0.055f, 0.135f, 0.115f), Vector3.zero, new Vector3(0.045f, 0.032f, 0.03f), mat6);
		CreatePrimitivePart(PrimitiveType.Cylinder, "GoldenFillet_KimCo", refs.Head3P, new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.275f, 0.025f, 0.275f), mat);
		CreatePrimitivePart(PrimitiveType.Capsule, "PhoenixFeather_L", refs.Head3P, new Vector3(-0.08f, 0.42f, -0.28f), new Vector3(-52f, -12f, 0f), new Vector3(0.025f, 0.36f, 0.025f), mat5);
		CreatePrimitivePart(PrimitiveType.Capsule, "PhoenixFeather_R", refs.Head3P, new Vector3(0.08f, 0.42f, -0.28f), new Vector3(-52f, 12f, 0f), new Vector3(0.025f, 0.36f, 0.025f), mat5);
		CreatePrimitivePart(PrimitiveType.Capsule, "RightArm", refs.Spine2_3P, new Vector3(0.3f, -0.02f, 0.14f), new Vector3(55f, -20f, 0f), new Vector3(0.11f, 0.28f, 0.11f), mat2);
		CreatePrimitivePart(PrimitiveType.Capsule, "LeftArm", refs.Spine2_3P, new Vector3(-0.28f, -0.02f, 0.14f), new Vector3(55f, 20f, 0f), new Vector3(0.11f, 0.28f, 0.11f), mat2);
		refs.LeftWeapon3P = CreateSocket(refs.Spine2_3P, "b_LeftWeapon", new Vector3(0.18f, -0.06f, 0.34f));
		refs.Weapon3PRoot = BuildProceduralJinGuBangStaff(refs.LeftWeapon3P, "CF_SunWuKong_W_3P_Go", 2.1f, 0.036f, out refs.Staff3P_L, out refs.Staff3P_M, out refs.Staff3P_R, is1P: false);
		refs.Weapon3PRoot.localRotation = Quaternion.Euler(68f, -18f, 25f);
	}

	private static Transform BuildProceduralJinGuBangStaff(Transform parent, string name, float totalLength, float radius, out Transform socketL, out Transform socketM, out Transform socketR, bool is1P)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		Material mat = CreateCompatibleMaterial("Mat_JinGuBang_Rod", new Color(0.78f, 0.12f, 0.08f), 0.45f, 0.65f, new Color(0.25f, 0.03f, 0.01f));
		Material mat2 = CreateCompatibleMaterial("Mat_JinGuBang_GoldHoop", new Color(1f, 0.8f, 0.22f), 0.88f, 0.82f, new Color(0.42f, 0.25f, 0.03f));
		float num = totalLength * 0.5f;
		CreatePrimitivePart(PrimitiveType.Cylinder, "Shaft", gameObject.transform, Vector3.zero, Vector3.zero, new Vector3(radius * 2f, num * 0.74f, radius * 2f), mat);
		CreatePrimitivePart(PrimitiveType.Cylinder, "GoldEnd_R", gameObject.transform, new Vector3(0f, num * 0.84f, 0f), Vector3.zero, new Vector3(radius * 2.45f, num * 0.16f, radius * 2.45f), mat2);
		CreatePrimitivePart(PrimitiveType.Cylinder, "GoldEnd_L", gameObject.transform, new Vector3(0f, (0f - num) * 0.84f, 0f), Vector3.zero, new Vector3(radius * 2.45f, num * 0.16f, radius * 2.45f), mat2);
		CreatePrimitivePart(PrimitiveType.Cylinder, "CenterInscriptionRing", gameObject.transform, Vector3.zero, Vector3.zero, new Vector3(radius * 2.25f, 0.06f, radius * 2.25f), mat2);
		string socketName = (is1P ? "EffectSocket_L" : "L");
		string socketName2 = (is1P ? "EffectSocket_M" : "Weapon_Root");
		string socketName3 = (is1P ? "EffectSocket_R" : "R");
		socketL = CreateSocket(gameObject.transform, socketName, new Vector3(0f, (0f - num) * 0.88f, 0f));
		socketM = CreateSocket(gameObject.transform, socketName2, Vector3.zero);
		socketR = CreateSocket(gameObject.transform, socketName3, new Vector3(0f, num * 0.88f, 0f));
		return gameObject.transform;
	}

	private static Transform CreateSocket(Transform parent, string socketName, Vector3 localPos)
	{
		GameObject gameObject = new GameObject(socketName);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		return gameObject.transform;
	}

	private static GameObject CreatePrimitivePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
	{
		GameObject gameObject = GameObject.CreatePrimitive(type);
		gameObject.name = name;
		Collider component = gameObject.GetComponent<Collider>();
		if (component != null)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(component);
			}
			else
			{
				Object.DestroyImmediate(component);
			}
		}
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = Quaternion.Euler(localEuler);
		gameObject.transform.localScale = localScale;
		Renderer component2 = gameObject.GetComponent<Renderer>();
		if (component2 != null)
		{
			component2.sharedMaterial = mat;
		}
		return gameObject;
	}

	public static Transform FindDeepChild(Transform root, string exactName)
	{
		if (root == null)
		{
			return null;
		}
		if (root.name == exactName)
		{
			return root;
		}
		for (int i = 0; i < root.childCount; i++)
		{
			Transform transform = FindDeepChild(root.GetChild(i), exactName);
			if (transform != null)
			{
				return transform;
			}
		}
		return null;
	}

	public static Material CreateCompatibleMaterial(string name, Color baseColor, float metallic = 0.2f, float smoothness = 0.5f, Color emissionColor = default(Color))
	{
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		if (shader == null)
		{
			shader = Shader.Find("HDRP/Lit");
		}
		if (shader == null)
		{
			shader = Shader.Find("Standard");
		}
		if (shader == null)
		{
			shader = Shader.Find("Sprites/Default");
		}
		Material material = new Material(shader)
		{
			name = name
		};
		if (material.HasProperty("_BaseColor"))
		{
			material.SetColor("_BaseColor", baseColor);
		}
		if (material.HasProperty("_Color"))
		{
			material.color = baseColor;
		}
		if (material.HasProperty("_Metallic"))
		{
			material.SetFloat("_Metallic", metallic);
		}
		if (material.HasProperty("_Smoothness"))
		{
			material.SetFloat("_Smoothness", smoothness);
		}
		if (material.HasProperty("_Glossiness"))
		{
			material.SetFloat("_Glossiness", smoothness);
		}
		if (emissionColor.maxColorComponent > 0.001f)
		{
			material.EnableKeyword("_EMISSION");
			if (material.HasProperty("_EmissionColor"))
			{
				material.SetColor("_EmissionColor", emissionColor);
			}
		}
		return material;
	}

	public static Material GetParticleMaterial()
	{
		if (_cachedParticleMat != null)
		{
			return _cachedParticleMat;
		}
		Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
		if (shader == null)
		{
			shader = Shader.Find("Legacy Shaders/Particles/Additive");
		}
		if (shader == null)
		{
			shader = Shader.Find("Particles/Standard Unlit");
		}
		if (shader == null)
		{
			shader = Shader.Find("Sprites/Default");
		}
		Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Tex_MonkeyKing_SoftGlow",
			wrapMode = TextureWrapMode.Clamp
		};
		float num = 31.5f;
		Color[] array = new Color[4096];
		for (int i = 0; i < 64; i++)
		{
			for (int j = 0; j < 64; j++)
			{
				float num2 = ((float)j - num) / num;
				float num3 = ((float)i - num) / num;
				float num4 = Mathf.Clamp01(Mathf.Sqrt(num2 * num2 + num3 * num3));
				float a = Mathf.Pow(1f - num4, 2.4f);
				array[i * 64 + j] = new Color(1f, 1f, 1f, a);
			}
		}
		texture2D.SetPixels(array);
		texture2D.Apply(updateMipmaps: false);
		_cachedParticleMat = new Material(shader)
		{
			name = "Mat_MonkeyKing_ProcParticle",
			mainTexture = texture2D
		};
		if (_cachedParticleMat.HasProperty("_BaseMap"))
		{
			_cachedParticleMat.SetTexture("_BaseMap", texture2D);
		}
		if (_cachedParticleMat.HasProperty("_MainTex"))
		{
			_cachedParticleMat.SetTexture("_MainTex", texture2D);
		}
		if (_cachedParticleMat.HasProperty("_BaseColor"))
		{
			_cachedParticleMat.SetColor("_BaseColor", Color.white);
		}
		if (_cachedParticleMat.HasProperty("_Color"))
		{
			_cachedParticleMat.color = Color.white;
		}
		_cachedParticleMat.SetFloat("_Surface", 1f);
		_cachedParticleMat.SetFloat("_SrcBlend", 5f);
		_cachedParticleMat.SetFloat("_DstBlend", 1f);
		_cachedParticleMat.SetFloat("_ZWrite", 0f);
		_cachedParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		_cachedParticleMat.SetOverrideTag("RenderType", "Transparent");
		_cachedParticleMat.renderQueue = 3000;
		return _cachedParticleMat;
	}
}
