using System;
using System.Collections.Generic;
using System.Linq;
using CFZombiePort;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1060)]
public class CFNanoVisual : MonoBehaviour
{
	private sealed class MeshSkinData
	{
		public Vector3[] vertices;

		public BoneWeight[] weights;

		public Matrix4x4[] bind;

		public readonly Dictionary<string, int[]> soles = new Dictionary<string, int[]>();
	}

	private sealed class SoleSkin
	{
		public Transform[] bones;

		public Matrix4x4[] bind;

		public Matrix4x4[] world;

		public Vector3[] vertices;

		public BoneWeight[] weights;

		public int[] indices;

		public int[] boneIndices;
	}

	internal CFBakedWorldSkin BakedSkin;

	private static readonly Dictionary<Mesh, MeshSkinData> meshData = new Dictionary<Mesh, MeshSkinData>();

	private static readonly Dictionary<(GameObject, string), Vector2> measuredHeights = new Dictionary<(GameObject, string), Vector2>();

	private CFCharacterPlayer hitTrack;

	private bool[] hitMask;

	private Vector3[] hitReferenceP;

	private Vector3[] hitP;

	private Quaternion[] hitReferenceQ;

	private Quaternion[] hitQ;

	private float hitAt = -100f;

	private float hitLength;

	private static readonly ProfilerMarker profileInitialize = new ProfilerMarker("CF.Zombie.CFNanoVisual.Initialize");

	private readonly List<SoleSkin> soles = new List<SoleSkin>();

	private CFNanoActor actor;

	private CFCharacterPlayer player;

	private string current;

	private float actionUntil;

	private int combo;

	private int skillStage;

	private GameObject hitRoot;

	private Renderer[] renderers;

	private CFLuBuRigPlayback sourceRig;

	private readonly Dictionary<string, Vector2Int> clips = new Dictionary<string, Vector2Int>(StringComparer.OrdinalIgnoreCase);

	private string[] locomotionNames;

	private string lastPrefix;

	private string lastSide;

	private string lastSuffix;

	public bool HitReactionActive
	{
		get
		{
			if ((bool)actor && actor.Alive)
			{
				return Time.time - hitAt < hitLength;
			}
			return false;
		}
	}

	public string CurrentClip => current;

	public float ActionDuration
	{
		get
		{
			if (!player)
			{
				return 0f;
			}
			return player.Duration;
		}
	}

	public Transform Head { get; private set; }

	public Transform Chest { get; private set; }

	public bool ActionBusy => Time.time < actionUntil;

	internal void RestoreFullGpuFallbackPose()
	{
		if ((bool)player && player.CpuBoneMask != null)
		{
			player.CpuBoneMask = null;
			player.Sample(player.TimeSeconds);
			ApplyHitReaction();
		}
	}

	public bool[] RequiredGameplayBones()
	{
		bool[] mask = new bool[player.bones.Length];
		Keep(Head);
		Keep(Chest);
		CFNanoHitbox[] componentsInChildren = actor.GetComponentsInChildren<CFNanoHitbox>();
		foreach (CFNanoHitbox cFNanoHitbox in componentsInChildren)
		{
			Keep(cFNanoHitbox.start);
			Keep(cFNanoHitbox.end);
		}
		foreach (SoleSkin sole in soles)
		{
			int[] boneIndices = sole.boneIndices;
			foreach (int num in boneIndices)
			{
				Keep(sole.bones[num]);
			}
		}
		Transform[] componentsInChildren2 = GetComponentsInChildren<Transform>();
		foreach (Transform transform in componentsInChildren2)
		{
			if (transform.name.IndexOf("socket", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				Keep(transform);
			}
		}
		componentsInChildren2 = player.bones;
		foreach (Transform transform2 in componentsInChildren2)
		{
			if (transform2.name.IndexOf("finger", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				Keep(transform2);
			}
		}
		return mask;
		void Keep(Transform t)
		{
			while ((bool)t && t != base.transform)
			{
				int num2 = Array.IndexOf(player.bones, t);
				if (num2 >= 0)
				{
					mask[num2] = true;
				}
				t = t.parent;
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ClearGeometryCaches()
	{
		meshData.Clear();
		measuredHeights.Clear();
	}

	private static MeshSkinData SkinData(SkinnedMeshRenderer skin)
	{
		Mesh sharedMesh = skin.sharedMesh;
		if (!meshData.TryGetValue(sharedMesh, out var value))
		{
			value = new MeshSkinData
			{
				vertices = sharedMesh.vertices,
				weights = sharedMesh.boneWeights,
				bind = sharedMesh.bindposes
			};
			meshData[sharedMesh] = value;
		}
		return value;
	}

	private Bounds CachedPoseBounds(GameObject template)
	{
		if (!template)
		{
			return PoseBounds();
		}
		(GameObject, string) key = (template, player.CurrentClip ?? "");
		float num = Mathf.Max(0.0001f, Mathf.Abs(base.transform.lossyScale.y));
		if (measuredHeights.TryGetValue(key, out var value))
		{
			return new Bounds(base.transform.position + Vector3.up * ((value.x + value.y * 0.5f) * num), new Vector3(1f, value.y * num, 1f));
		}
		Bounds result = PoseBounds();
		measuredHeights[key] = new Vector2((result.min.y - base.transform.position.y) / num, result.size.y / num);
		return result;
	}

	private void BeginHitReaction()
	{
		if (!actor || !actor.Alive || !player || Time.time - hitAt < 0.085f)
		{
			return;
		}
		Vector2Int value = default(Vector2Int);
		bool flag = false;
		string[] array = new string[3] { "M-hit01", "M-hit02", "Hit" };
		foreach (string key in array)
		{
			if (clips.TryGetValue(key, out value))
			{
				flag = true;
				break;
			}
		}
		if (!flag)
		{
			return;
		}
		if (!hitTrack)
		{
			hitTrack = base.gameObject.AddComponent<CFCharacterPlayer>();
			hitTrack.enabled = false;
			hitTrack.playAutomatically = false;
			hitTrack.bones = player.bones;
			hitTrack.flags = player.flags;
			hitTrack.bindPositions = player.bindPositions;
			hitTrack.bindRotations = player.bindRotations;
			hitTrack.libraries = player.libraries;
			int num = player.bones.Length;
			hitMask = new bool[num];
			hitReferenceP = new Vector3[num];
			hitP = new Vector3[num];
			hitReferenceQ = new Quaternion[num];
			hitQ = new Quaternion[num];
			for (int j = 0; j < num; j++)
			{
				string text = player.bones[j].name.ToLowerInvariant();
				hitMask[j] = text.Contains("spine") || text.Contains("neck") || text.Contains("head") || text.Contains("clavicle") || text.Contains("arm") || text.Contains("hand") || text.Contains("finger");
			}
		}
		hitTrack.Load(value.x, value.y);
		hitTrack.SampleLocalPose(0f, hitReferenceP, hitReferenceQ);
		hitAt = Time.time;
		hitLength = Mathf.Min(0.35f, hitTrack.Duration);
	}

	private void ApplyHitReaction()
	{
		if (!HitReactionActive || !hitTrack || Time.time < actor.FrozenUntil)
		{
			return;
		}
		float num = Time.time - hitAt;
		hitTrack.SampleLocalPose(num / Mathf.Max(0.01f, hitLength) * hitTrack.Duration, hitP, hitQ);
		float num2 = 0.8f * Mathf.Clamp01((hitLength - num) / 0.12f);
		for (int i = 0; i < hitMask.Length; i++)
		{
			if (hitMask[i] && (bool)player.bones[i])
			{
				Transform obj = player.bones[i];
				obj.localPosition += (hitP[i] - hitReferenceP[i]) * num2;
				obj.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(hitReferenceQ[i]) * hitQ[i], num2);
			}
		}
	}

	private bool PrimaryGeometry(Renderer r)
	{
		if ((bool)sourceRig)
		{
			return sourceRig.IsPrimarySurface(r);
		}
		return true;
	}

	public void Initialize(CFNanoActor a, GameObject template = null)
	{
		using (profileInitialize.Auto())
		{
			actor = a;
			sourceRig = GetComponent<CFLuBuRigPlayback>();
			player = GetComponent<CFCharacterPlayer>();
			if (!player)
			{
				base.enabled = false;
				return;
			}
			for (int i = 0; i < player.libraries.Length; i++)
			{
				for (int j = 0; j < player.libraries[i].clipNames.Length; j++)
				{
					clips.TryAdd(player.libraries[i].clipNames[j], new Vector2Int(i, j));
				}
			}
			player.playAutomatically = true;
			Head = player.bones.FirstOrDefault((Transform b) => b.name.EndsWith("Head"));
			Chest = player.bones.FirstOrDefault((Transform b) => b.name.EndsWith("Spine1"));
			Play((a.HeroProfile != null) ? ("M-idle-" + (a.HeroRuntime?.ActivePose ?? a.HeroProfile.pose)) : ((a.Role == CFNanoRole.NanoGhost && a.Species == 0) ? "M-idle-Bossknife" : "M-idle-nano"), "M-idle");
			player.Sample(0f);
			renderers = GetComponentsInChildren<Renderer>();
			Bounds bounds = CachedPoseBounds(template);
			float num = ((a.Role == CFNanoRole.MasterTerminator) ? 3.2f : ((a.Role == CFNanoRole.Terminator) ? 3f : (a.Bot ? a.Bot.standingHeight : 2.75f))) / Mathf.Max(0.1f, bounds.size.y);
			Vector3 position = base.transform.position;
			base.transform.localScale *= num;
			bounds = new Bounds(position + (bounds.center - position) * num, bounds.size * num);
			CapsuleCollider capsuleCollider = (actor.IsPlayer ? actor.GetComponent<CapsuleCollider>() : null);
			float num2 = (capsuleCollider ? capsuleCollider.bounds.min.y : actor.transform.position.y);
			if ((bool)a.Bot && Floor(out var height))
			{
				num2 = height;
			}
			base.transform.position += Vector3.up * (num2 - bounds.min.y);
			CacheSoles();
			if ((bool)a.Bot)
			{
				CFNanoWorldSkinBudget.Configure(renderers);
			}
			if ((bool)a.HeroRuntime?.ActiveHeld)
			{
				Transform transform = player.bones.FirstOrDefault((Transform t) => t.name == "M-bone R Hand");
				if ((bool)transform)
				{
					GameObject obj = UnityEngine.Object.Instantiate(a.HeroRuntime.ActiveHeld, transform);
					obj.transform.localPosition = Vector3.zero;
					obj.transform.localRotation = Quaternion.identity;
					CFNanoHeldAnchor[] componentsInChildren = obj.GetComponentsInChildren<CFNanoHeldAnchor>();
					foreach (CFNanoHeldAnchor part in componentsInChildren)
					{
						Transform transform2 = player.bones.FirstOrDefault((Transform t) => t.name == part.bone);
						if ((bool)transform2)
						{
							part.transform.SetParent(transform2, worldPositionStays: false);
						}
					}
				}
			}
			if (a.Zombie && a.ZombieStage?.held != null)
			{
				GameObject[] held = a.ZombieStage.held;
				foreach (GameObject gameObject in held)
				{
					if ((bool)gameObject)
					{
						CFNanoHeldAnchor anchor = gameObject.GetComponent<CFNanoHeldAnchor>();
						Transform transform3 = player.bones.FirstOrDefault((Transform t) => t.name == (anchor ? anchor.bone : "M-bone R Hand"));
						if ((bool)transform3)
						{
							UnityEngine.Object.Instantiate(gameObject, transform3, worldPositionStays: false);
						}
					}
				}
			}
			renderers = GetComponentsInChildren<Renderer>();
			hitRoot = new GameObject("Nano animated hitzones " + actor.name);
			hitRoot.transform.SetParent(actor.IsPlayer ? actor.Mode.transform : actor.transform, worldPositionStays: false);
			Add("Head", "Head", CFHitZone.Head, 0.2f);
			Add("Spine", "Neck", CFHitZone.Chest, 0.3f);
			Add("Pelvis", "Spine", CFHitZone.Abdomen, 0.28f);
			string[] array = new string[2] { "L", "R" };
			foreach (string text in array)
			{
				Add(text + " UpperArm", text + " Forearm", CFHitZone.Arm, 0.12f);
				Add(text + " Forearm", text + " Hand", CFHitZone.Arm, 0.11f);
				Add(text + " Hand", text + " Finger0", CFHitZone.Hand, 0.1f);
				Add(text + " Thigh", text + " Calf", CFHitZone.Leg, 0.16f);
				Add(text + " Calf", text + " Foot", CFHitZone.Leg, 0.12f);
				Add(text + " Foot", text + " Toe0", CFHitZone.Foot, 0.11f);
			}
		}
		void Add(string from, string to, CFHitZone zone, float radius)
		{
			Transform transform4 = player.bones.FirstOrDefault((Transform x) => x.name.Equals("M-bone " + from, StringComparison.OrdinalIgnoreCase));
			if ((bool)transform4)
			{
				Transform end = player.bones.FirstOrDefault((Transform x) => x.name.Equals("M-bone " + to, StringComparison.OrdinalIgnoreCase));
				GameObject obj2 = new GameObject("Nano " + zone);
				obj2.transform.SetParent(hitRoot.transform, worldPositionStays: false);
				obj2.layer = LayerMask.NameToLayer(actor.IsPlayer ? "Player" : "Enemy");
				CapsuleCollider capsuleCollider2 = obj2.AddComponent<CapsuleCollider>();
				capsuleCollider2.radius = radius;
				capsuleCollider2.excludeLayers = -1;
				CFNanoHitbox cFNanoHitbox = obj2.AddComponent<CFNanoHitbox>();
				cFNanoHitbox.actor = actor;
				cFNanoHitbox.zone = zone;
				cFNanoHitbox.start = transform4;
				cFNanoHitbox.end = end;
				cFNanoHitbox.shape = capsuleCollider2;
			}
		}
	}

	private static Vector3 SkinPoint(Vector3 vertex, BoneWeight weight, Matrix4x4[] matrices)
	{
		Vector3 point = Vector3.zero;
		Add(weight.boneIndex0, weight.weight0);
		Add(weight.boneIndex1, weight.weight1);
		Add(weight.boneIndex2, weight.weight2);
		Add(weight.boneIndex3, weight.weight3);
		return point;
		void Add(int bone, float amount)
		{
			if (amount > 0f && bone >= 0 && bone < matrices.Length)
			{
				point += matrices[bone].MultiplyPoint3x4(vertex) * amount;
			}
		}
	}

	private Bounds PoseBounds()
	{
		bool first = true;
		Bounds result = new Bounds(base.transform.position, Vector3.zero);
		Renderer[] array = renderers;
		foreach (Renderer renderer in array)
		{
			if (!PrimaryGeometry(renderer))
			{
				continue;
			}
			if (renderer is SkinnedMeshRenderer skinnedMeshRenderer && (bool)skinnedMeshRenderer.sharedMesh && skinnedMeshRenderer.sharedMesh.vertexCount > 0)
			{
				_ = skinnedMeshRenderer.sharedMesh;
				MeshSkinData meshSkinData = SkinData(skinnedMeshRenderer);
				Vector3[] vertices = meshSkinData.vertices;
				BoneWeight[] weights = meshSkinData.weights;
				Matrix4x4[] bind = meshSkinData.bind;
				if (weights.Length == vertices.Length && skinnedMeshRenderer.bones.Length == bind.Length)
				{
					Matrix4x4[] matrices = skinnedMeshRenderer.bones.Select((Transform bone, int num2) => bone.localToWorldMatrix * bind[num2]).ToArray();
					for (int num = 0; num < vertices.Length; num++)
					{
						Include(SkinPoint(vertices[num], weights[num], matrices));
					}
					continue;
				}
			}
			Include(renderer.bounds.min);
			Include(renderer.bounds.max);
		}
		return result;
		void Include(Vector3 point)
		{
			if (first)
			{
				result = new Bounds(point, Vector3.zero);
				first = false;
			}
			else
			{
				result.Encapsulate(point);
			}
		}
	}

	private bool Floor(out float height)
	{
		height = actor.transform.position.y;
		if (Physics.Raycast(actor.transform.position + Vector3.up * 0.8f, Vector3.down, out var hitInfo, 2f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.normal.y > 0.5f)
		{
			height = hitInfo.point.y;
			return true;
		}
		return false;
	}

	private void CacheSoles()
	{
		soles.Clear();
		foreach (SkinnedMeshRenderer item in renderers.OfType<SkinnedMeshRenderer>())
		{
			if (!PrimaryGeometry(item))
			{
				continue;
			}
			Mesh sharedMesh = item.sharedMesh;
			if (!sharedMesh || sharedMesh.vertexCount == 0)
			{
				continue;
			}
			MeshSkinData meshSkinData = SkinData(item);
			BoneWeight[] weights = meshSkinData.weights;
			Transform[] bones = item.bones;
			Matrix4x4[] bind = meshSkinData.bind;
			if (weights.Length != sharedMesh.vertexCount || bones.Length != bind.Length)
			{
				continue;
			}
			Vector3[] vertices = meshSkinData.vertices;
			string key = player.CurrentClip ?? "";
			if (!meshSkinData.soles.TryGetValue(key, out var value))
			{
				Matrix4x4[] matrices = bones.Select((Transform bone, int i) => bone.localToWorldMatrix * bind[i]).ToArray();
				value = (from i in Enumerable.Range(0, vertices.Length)
					orderby SkinPoint(vertices[i], weights[i], matrices).y
					select i).Take(Mathf.Min(256, vertices.Length)).ToArray();
				meshSkinData.soles[key] = value;
			}
			HashSet<int> hashSet = new HashSet<int>();
			int[] array = value;
			foreach (int num2 in array)
			{
				BoneWeight boneWeight = weights[num2];
				if (boneWeight.weight0 > 0f)
				{
					hashSet.Add(boneWeight.boneIndex0);
				}
				if (boneWeight.weight1 > 0f)
				{
					hashSet.Add(boneWeight.boneIndex1);
				}
				if (boneWeight.weight2 > 0f)
				{
					hashSet.Add(boneWeight.boneIndex2);
				}
				if (boneWeight.weight3 > 0f)
				{
					hashSet.Add(boneWeight.boneIndex3);
				}
			}
			soles.Add(new SoleSkin
			{
				bones = bones,
				bind = bind,
				world = new Matrix4x4[bones.Length],
				vertices = vertices,
				weights = weights,
				indices = value,
				boneIndices = hashSet.ToArray()
			});
		}
	}

	private float VisibleSoleY()
	{
		float num = float.PositiveInfinity;
		foreach (SoleSkin sole in soles)
		{
			SoleSkin skin = sole;
			int[] boneIndices = skin.boneIndices;
			foreach (int num2 in boneIndices)
			{
				skin.world[num2] = (skin.bones[num2] ? (skin.bones[num2].localToWorldMatrix * skin.bind[num2]) : Matrix4x4.identity);
			}
			boneIndices = skin.indices;
			foreach (int num3 in boneIndices)
			{
				BoneWeight boneWeight = skin.weights[num3];
				Vector3 v = skin.vertices[num3];
				float y = 0f;
				Add(boneWeight.boneIndex0, boneWeight.weight0);
				Add(boneWeight.boneIndex1, boneWeight.weight1);
				Add(boneWeight.boneIndex2, boneWeight.weight2);
				Add(boneWeight.boneIndex3, boneWeight.weight3);
				num = Mathf.Min(num, y);
				void Add(int bone, float weight)
				{
					if (weight > 0f && bone >= 0 && bone < skin.world.Length)
					{
						y += skin.world[bone].MultiplyPoint3x4(v).y * weight;
					}
				}
			}
		}
		return num;
	}

	private void LateUpdate()
	{
		ApplyHitReaction();
		if ((bool)actor && (bool)actor.Bot && actor.Alive && (bool)player && soles.Count != 0 && !CFNanoBotControls.IsPreviewing(actor) && !(Time.time < actionUntil) && (!actor.Agent || !actor.Agent.isOnOffMeshLink) && !string.IsNullOrEmpty(current) && (current.StartsWith("M-idle", StringComparison.OrdinalIgnoreCase) || current.StartsWith("M-walk", StringComparison.OrdinalIgnoreCase) || current.StartsWith("M-run", StringComparison.OrdinalIgnoreCase) || current.StartsWith("M-c-", StringComparison.OrdinalIgnoreCase)) && Floor(out var height))
		{
			float num = height - VisibleSoleY();
			if (float.IsFinite(num) && Mathf.Abs(num) < 2f)
			{
				base.transform.position += Vector3.up * num;
			}
		}
	}

	private bool Play(params string[] names)
	{
		foreach (string text in names)
		{
			if (clips.TryGetValue(text, out var value))
			{
				if (current != text)
				{
					player.Play(value.x, value.y);
					current = text;
				}
				return true;
			}
		}
		return false;
	}

	public void PlayAction(string action, int attackIndex = 0, float rate = 1f)
	{
		if (action == "hit")
		{
			BeginHitReaction();
		}
		else
		{
			if (Time.time < actor.FrozenUntil && action != "death")
			{
				return;
			}
			CFHeroWeaponEffects.World(actor, action, (((attackIndex > 0) ? attackIndex : (combo + 1)) % 2 == 1) ? 1 : 2);
			current = null;
			player.loop = false;
			player.speed = rate;
			bool flag = false;
			if (actor.HeroProfile != null && action != "death" && action != "hit")
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				int num = ((((attackIndex > 0) ? attackIndex : (++combo)) % 2 == 1) ? 1 : 2);
				int num2;
				if (!actor.HeroRuntime || !actor.HeroRuntime.BattleForm || (!(action == "attack") && !(action == "heavy")))
				{
					switch (action)
					{
					default:
						if (!actor.HeroRuntime || !actor.HeroRuntime.UsesGun)
						{
							num2 = ((heroProfile.magic ? Play("M-shoot-" + heroProfile.attackSuffix + "-upper", "M-shoot-grenade-upper", "M-Throw-Grenade-Upper", "M-bigshot_Knife", "M-bigshot_nano") : ((action == "heavy") ? Play("M-bigshot_" + heroProfile.attackSuffix, "M-combo1_" + heroProfile.attackSuffix) : Play("M-combo" + num + "_" + heroProfile.attackSuffix, "M-combo1_" + heroProfile.attackSuffix))) ? 1 : 0);
							break;
						}
						goto case "fire";
					case "fire":
						num2 = (Play("M-Shoot-" + (actor.HeroRuntime?.ActivePose ?? heroProfile.pose) + "-Upper", "M-Shoot-" + (actor.HeroRuntime?.ActivePose ?? heroProfile.pose), "M-Shoot-FALCustom_FloorType-Upper") ? 1 : 0);
						break;
					case "skill":
						num2 = (Play(heroProfile.skillClip, "M-Skill1_1") ? 1 : 0);
						break;
					case "reload":
						num2 = (Play("M-reload-" + (actor.HeroRuntime?.ActivePose ?? heroProfile.pose)) ? 1 : 0);
						break;
					}
				}
				else
				{
					num2 = (Play("M-Btlcombo_1_nano", "M-combo1_nano") ? 1 : 0);
				}
				flag = (byte)num2 != 0;
			}
			else
			{
				switch (action)
				{
				case "attack":
				{
					string text = actor.ZombieStage?.pose ?? ((actor.Role == CFNanoRole.NanoGhost && actor.Species == 0) ? "Bossknife" : "nano");
					flag = Play("M-combo" + ((((attackIndex > 0) ? attackIndex : (++combo)) % 2 == 1) ? 1 : 2) + "_" + text, "M-combo1_nano", "M-bigshot_nano");
					break;
				}
				case "heavy":
					flag = Play((actor.Role == CFNanoRole.NanoGhost && actor.Species == 0) ? "M-bigshot_Bossknife" : "M-bigshot_nano", "M-bigshot_nano", "M-combo2_nano");
					break;
				case "death":
					skillStage = 0;
					flag = Play("M-Bdown", "M-Fdown");
					break;
				case "skill":
					if (actor.Role == CFNanoRole.Hero)
					{
						skillStage = 1;
						flag = Play("M-Skill1_1");
						break;
					}
					goto default;
				default:
					if (action == "hit")
					{
						flag = Play("M-hit01", "M-hit02", "Hit");
					}
					break;
				}
			}
			if (action == "skill" && flag && current == "M-Skill1_1")
			{
				skillStage = 1;
			}
			if (flag)
			{
				actionUntil = Time.time + ((action == "hit") ? Mathf.Min(0.35f, player.Duration) : Mathf.Max(0.05f, player.Duration / Mathf.Max(0.01f, rate)));
			}
		}
	}

	public bool PlayZombieClip(string phase, bool loop = false)
	{
		if (!player)
		{
			return false;
		}
		string[] array = new string[3]
		{
			"M-" + phase,
			"M_" + phase,
			phase
		};
		foreach (string key in array)
		{
			if (clips.ContainsKey(key))
			{
				return PlayHeroClip(key, loop);
			}
		}
		return false;
	}

	public void ResumeZombieLocomotion()
	{
		if ((bool)player)
		{
			actionUntil = 0f;
			current = null;
			player.loop = true;
		}
	}

	public bool PlayHeroClip(string name, bool loop = false)
	{
		if (!player)
		{
			return false;
		}
		current = null;
		player.speed = 1f;
		player.loop = loop;
		bool num = Play(name);
		if (num)
		{
			actionUntil = (loop ? float.PositiveInfinity : (Time.time + player.Duration));
		}
		return num;
	}

	public void ReleaseHeroClip()
	{
		actionUntil = 0f;
		skillStage = 0;
		current = null;
	}

	public void PlayDeath(Vector3 origin, bool head)
	{
		if ((bool)player && (bool)actor)
		{
			skillStage = 0;
			player.speed = 1f;
			player.loop = false;
			current = null;
			Vector3 vector = actor.transform.InverseTransformDirection(origin - actor.transform.position);
			string text = ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? ((vector.z >= 0f) ? "B" : "F") : ((vector.x > 0f) ? "L" : "R"));
			Play("M-" + (head ? "H" : "") + text + "down", "M-" + text + "down", "M-Bdown", "M-Fdown");
			actionUntil = float.PositiveInfinity;
		}
	}

	public void PlayLocomotion(Vector3 velocity, bool crouched, bool airborne)
	{
		if (!actor || !player)
		{
			return;
		}
		if (airborne)
		{
			player.loop = false;
			player.speed = 1f;
			Play("M-jump");
			return;
		}
		Vector3 vector = actor.transform.InverseTransformDirection(Vector3.ProjectOnPlane(velocity, Vector3.up));
		float magnitude = vector.magnitude;
		bool flag = magnitude > 0.15f;
		string text = ((!flag) ? "" : ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? ((vector.z < 0f) ? "-Bside" : "") : ((vector.x > 0f) ? "-Rside" : "-Lside")));
		string text2 = (flag ? (crouched ? "M-c-walk" : ((magnitude < 3.6f) ? "M-walk" : "M-run")) : (crouched ? "M-c-idle" : "M-idle"));
		player.loop = true;
		player.speed = (actor.Zombie ? 1f : (flag ? Mathf.Clamp(magnitude / (crouched ? 1.8f : ((magnitude < 3.6f) ? 3.2f : 5f)), 0.8f, 1.6f) : 1f));
		if ((!flag || crouched || !(Time.time < actor.SpeedUntil) || !(text == "") || !Play("M-speed_up-nano")) && (!actor.HeroRuntime || !actor.HeroRuntime.BattleForm || !Play(flag ? ("M-Btlwalk" + text + "-nano") : "M-Btlidle-nano", "M-Btlidle-nano")))
		{
			string text3 = actor.HeroRuntime?.ActivePose ?? actor.HeroProfile?.pose ?? actor.ZombieStage?.pose ?? ((actor.Role == CFNanoRole.NanoGhost && actor.Species == 0) ? "Bossknife" : "nano");
			if (locomotionNames == null || lastPrefix != text2 || lastSide != text || lastSuffix != text3)
			{
				lastPrefix = text2;
				lastSide = text;
				lastSuffix = text3;
				locomotionNames = new string[5]
				{
					text2 + text + "-" + text3,
					text2 + "-" + text3,
					text2 + text,
					text2,
					"M-idle-nano"
				};
			}
			Play(locomotionNames);
		}
	}

	private void Update()
	{
		if (!actor || !player)
		{
			return;
		}
		Renderer[] array = renderers;
		foreach (Renderer renderer in array)
		{
			if ((bool)renderer && renderer.enabled == CFNanoUnityRules.ViewAlpha(actor, firstPerson: false) <= 0f && (!BakedSkin || !BakedSkin.Controls(renderer)))
			{
				renderer.enabled = CFNanoUnityRules.ViewAlpha(actor, firstPerson: false) > 0f;
			}
		}
		if (Time.time < actor.FrozenUntil || CFNanoBotControls.IsPreviewing(actor) || !actor.Alive || Time.time < actionUntil)
		{
			return;
		}
		if (skillStage > 0 && actor.Role == CFNanoRole.Hero)
		{
			if (actor.Shielded)
			{
				skillStage = 2;
				player.loop = true;
				player.speed = 1f;
				if (Play("M-Skill1_2"))
				{
					return;
				}
			}
			else if (skillStage < 3)
			{
				skillStage = 3;
				current = null;
				player.loop = false;
				if (Play("M-Skill1_3"))
				{
					actionUntil = Time.time + player.Duration;
					return;
				}
			}
			else
			{
				skillStage = 0;
			}
		}
		Rigidbody rigidbody = (actor.Player ? actor.GetComponent<Rigidbody>() : null);
		PlayerMovement playerMovement = (actor.Player ? actor.GetComponent<PlayerMovement>() : null);
		PlayLocomotion(actor.Agent ? actor.Agent.velocity : (rigidbody ? rigidbody.linearVelocity : Vector3.zero), ((bool)playerMovement && playerMovement.IsCrouching) || ((bool)actor.Bot && (actor.Bot.GetComponent<CFBotLinkTraversal>()?.RequiresCrouch ?? false)), (bool)playerMovement && !playerMovement.Grounded && (bool)rigidbody && Mathf.Abs(rigidbody.linearVelocity.y) > 0.1f);
	}

	public void NavigationWalk(float seconds)
	{
		current = null;
		skillStage = 0;
		actionUntil = Time.time + seconds + 0.03f;
	}

	public void NavigationJump(float seconds, bool crouched = false)
	{
		if ((bool)player && (bool)actor)
		{
			current = null;
			skillStage = 0;
			if (crouched)
			{
				player.loop = false;
				player.speed = 1f;
				Play("M-c-SuperJump", "M-jump");
			}
			else
			{
				PlayLocomotion(Vector3.zero, crouched: false, airborne: true);
			}
			actionUntil = Time.time + seconds + 0.03f;
		}
	}

	public void ResumeTrainingAnimation()
	{
		current = null;
		actionUntil = 0f;
		skillStage = 0;
		if ((bool)player)
		{
			player.playAutomatically = true;
			player.loop = true;
			player.speed = 1f;
		}
		PlayLocomotion(Vector3.zero, crouched: false, airborne: false);
	}

	private void OnDisable()
	{
		if ((bool)hitRoot)
		{
			hitRoot.SetActive(value: false);
		}
	}

	private void OnDestroy()
	{
		if ((bool)hitRoot)
		{
			UnityEngine.Object.Destroy(hitRoot);
		}
	}

	public void SetTestThirdPerson(bool visible)
	{
		if (!actor || !actor.IsPlayer || renderers == null)
		{
			return;
		}
		Renderer[] array = renderers;
		foreach (Renderer renderer in array)
		{
			if ((bool)renderer)
			{
				renderer.shadowCastingMode = (visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly);
			}
		}
	}
}
