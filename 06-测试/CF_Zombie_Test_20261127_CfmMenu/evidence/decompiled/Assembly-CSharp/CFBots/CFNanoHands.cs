using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1400)]
public class CFNanoHands : MonoBehaviour
{
	private string previewLabel;

	private Vector3 basePosition;

	private float previousFov;

	private float previousNear;

	private bool ownsView;

	public CFNanoActor actor;

	private GameObject root;

	private CFNativeWeaponPlayer native;

	private Camera view;

	private float end;

	private float restoreAt;

	private float lastFire;

	private readonly Queue<string> sequence = new Queue<string>();

	public bool SkipNextDraw;

	private int combo;

	private string idle;

	private CFNanoRole shown = (CFNanoRole)(-1);

	private bool saviorFiring;

	private bool saviorHasShot;

	private float saviorWindup;

	private float saviorLastRequest;

	public string ViewLabel
	{
		get
		{
			if (!TunerPreview)
			{
				if (!actor.Zombie)
				{
					return CFNanoHeroSelection.DisplayLabel(actor.HeroProfile) + " · Form " + ((!actor.HeroRuntime) ? 1 : (actor.HeroRuntime.FormIndex + 1));
				}
				if (actor.Role != CFNanoRole.NanoGhost)
				{
					if (actor.Role != CFNanoRole.MasterTerminator)
					{
						return "Kẻ Hủy Diệt";
					}
					return "Đại Kẻ Hủy Diệt";
				}
				return (actor.ZombieStage?.label ?? (new string[3] { "Nano đỏ", "Hulk", "Nurse" })[Mathf.Clamp(actor.Species, 0, 2)]) + " · Cấp " + actor.Level;
			}
			return actor.HeroProfile.label + " · " + previewLabel;
		}
	}

	public GameObject EquippedSource { get; private set; }

	public bool TunerPreview { get; private set; }

	public string LegacyViewKey
	{
		get
		{
			if (!EquippedSource)
			{
				return null;
			}
			return (actor.Zombie ? "Zombie/" : "Hero/") + EquippedSource.name;
		}
	}

	public Camera ViewCamera => view;

	public string ViewKey { get; private set; }

	public float ViewFOV { get; private set; } = 45f;

	public Vector3 ViewOrigin { get; private set; }

	public bool ExternalPoseLocked { get; set; }

	public bool TransientBusy => restoreAt > Time.time;

	public CFNativeWeaponPlayer Native => native;

	public bool Drawing
	{
		get
		{
			if ((bool)native && Time.time < end)
			{
				return native.currentAnimation.IndexOf("select", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return false;
		}
	}

	public string ViewKeyFor(GameObject source, string slot = "")
	{
		if (actor.HeroProfile == null)
		{
			return (actor.Zombie ? "Zombie/" : "Hero/") + source.name;
		}
		return "Hero/" + actor.HeroProfile.kind.ToString() + "/" + source.name + ((slot == "launcher") ? "/Launcher" : "");
	}

	public void SetView(float fov, Vector3 origin)
	{
		ViewFOV = Mathf.Clamp(fov, 20f, 100f);
		ViewOrigin = origin;
		if ((bool)root)
		{
			root.transform.localPosition = basePosition + origin;
		}
	}

	private void LateUpdate()
	{
		if ((bool)root && (bool)view)
		{
			root.transform.localPosition = basePosition + ViewOrigin;
			view.fieldOfView = ViewFOV;
		}
	}

	public void SetRole(GameObject forced = null)
	{
		Hide();
		shown = actor.Role;
		if (!actor.WeaponsLocked || !actor.Alive)
		{
			return;
		}
		CFNanoAssets assets = actor.Mode.assets;
		GameObject gameObject = forced ?? actor.HeroRuntime?.ActiveHands ?? actor.HeroProfile?.hands ?? actor.ZombieStage?.hands ?? assets.Hands(actor.Role, actor.Level, actor.Species);
		if (!gameObject)
		{
			return;
		}
		WeaponController c = GetComponent<WeaponController>();
		view = UnityEngine.Object.FindObjectsByType<Camera>().FirstOrDefault((Camera cam) => cam != c.MainCamera && (cam.cullingMask & 0x40) != 0 && cam.GetUniversalAdditionalCameraData().renderType == CameraRenderType.Overlay);
		if (!view)
		{
			view = c.MainCamera;
		}
		root = UnityEngine.Object.Instantiate(gameObject, view.transform);
		EquippedSource = gameObject;
		CFNanoHeroRuntime heroRuntime = actor.HeroRuntime;
		ViewKey = ViewKeyFor(gameObject, ((object)heroRuntime != null && heroRuntime.SaviorLauncher) ? "launcher" : "");
		ViewFOV = 45f;
		ViewOrigin = Vector3.zero;
		previousFov = view.fieldOfView;
		previousNear = view.nearClipPlane;
		ownsView = true;
		if (view != c.MainCamera)
		{
			view.nearClipPlane = Mathf.Min(view.nearClipPlane, 0.01f);
		}
		root.name = (actor.Zombie ? "Nano native first-person claws" : "Hero native weapon");
		root.transform.localPosition = new Vector3(0.014f, -0.018f, 0.035f);
		root.transform.localRotation = (actor.Zombie ? Quaternion.identity : Quaternion.Euler(-4f, -4f, 0f));
		if (actor.Zombie)
		{
			root.transform.localPosition = Vector3.zero;
		}
		root.transform.localScale = Vector3.one;
		Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>();
		for (int num = 0; num < componentsInChildren.Length; num++)
		{
			componentsInChildren[num].gameObject.layer = 6;
		}
		CFAllWeaponPlayer[] componentsInChildren2 = root.GetComponentsInChildren<CFAllWeaponPlayer>();
		for (int num = 0; num < componentsInChildren2.Length; num++)
		{
			componentsInChildren2[num].enabled = false;
		}
		CFAllWeaponPlacement[] componentsInChildren3 = root.GetComponentsInChildren<CFAllWeaponPlacement>();
		for (int num = 0; num < componentsInChildren3.Length; num++)
		{
			componentsInChildren3[num].enabled = false;
		}
		CFNativeViewmodelFov[] componentsInChildren4 = root.GetComponentsInChildren<CFNativeViewmodelFov>();
		for (int num = 0; num < componentsInChildren4.Length; num++)
		{
			componentsInChildren4[num].enabled = false;
		}
		native = root.GetComponent<CFNativeWeaponPlayer>();
		CFNanoUnityTransparency cFNanoUnityTransparency = root.AddComponent<CFNanoUnityTransparency>();
		cFNanoUnityTransparency.actor = actor;
		cFNanoUnityTransparency.firstPerson = true;
		root.AddComponent<CFNanoUnityRigEffects>().Initialize(actor);
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MechanicHero && native.motion.sourceResource.IndexOf("Arcane", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			root.AddComponent<CFArcaneCastViewFit>();
		}
		if (!actor.Zombie)
		{
			AddHeroArms();
		}
		idle = Find("idle_0", "idle", "stand") ?? native.motion.animations.FirstOrDefault()?.name;
		combo = 0;
		end = 0f;
		if (actor.HeroProfile != null)
		{
			native.Play(idle, repeat: true);
			native.Sample(0f);
			FitHero();
		}
		string select = (SkipNextDraw ? null : Find("select"));
		SkipNextDraw = false;
		if (select != null)
		{
			native.Play(select);
			end = Time.time + (float)native.motion.animations.First((CFSourceAnimation a) => a.name == select).times.Last() * 0.001f;
		}
		else if (idle != null)
		{
			native.Play(idle, repeat: true);
		}
		basePosition = root.transform.localPosition;
		view.fieldOfView = ViewFOV;
	}

	public void BeginTunerPreview(GameObject source, string label, string slot = "")
	{
		SkipNextDraw = true;
		SetRole(source);
		TunerPreview = true;
		previewLabel = label;
		ViewKey = ViewKeyFor(source, slot);
		if (slot == "launcher")
		{
			idle = Find("idle_0_A", "idle_0");
		}
		native.Play(idle, repeat: true);
		end = 0f;
	}

	public void EndTunerPreview()
	{
		if (TunerPreview)
		{
			TunerPreview = false;
			if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero)
			{
				SkipNextDraw = true;
				SetRole();
			}
		}
	}

	public bool TunerAction()
	{
		if (!native)
		{
			return false;
		}
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SubtletyHero)
		{
			if (!(EquippedSource == actor.HeroProfile.skillHands))
			{
				return PlayRated("prefire", (EquippedSource == actor.HeroProfile.hands) ? CFSubtletyHeroData.Load().normalAnimRate : 1f);
			}
			return Sequence("skill_1", "skill_2", "skill_3");
		}
		CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
		if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.MechanicHero && EquippedSource == actor.HeroProfile.skillHands)
		{
			return PlayNamed("changemode");
		}
		if (TunerPreview && ViewKey.EndsWith("/Launcher"))
		{
			return PlayNamed("fire_A");
		}
		if (Find("fire") != null)
		{
			return Fire();
		}
		return PlayNamed("combo_1", "bigshot", "skill");
	}

	private void FitHero()
	{
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SunWuKong)
		{
			root.transform.localPosition = Vector3.zero;
			root.transform.localRotation = Quaternion.Euler(3.5f, 0f, 0f);
			root.transform.localScale = Vector3.one;
			ViewFOV = 56f;
			if ((bool)view)
			{
				view.nearClipPlane = 0.14f;
			}
			return;
		}
		CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
		if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.SubtletyHero)
		{
			CFSubtletyHeroData cFSubtletyHeroData = CFSubtletyHeroData.Load();
			if ((bool)cFSubtletyHeroData)
			{
				root.transform.localScale = Vector3.one;
				root.transform.localPosition = cFSubtletyHeroData.viewOffset;
				root.transform.localRotation = Quaternion.Euler(cFSubtletyHeroData.viewEuler);
				ViewFOV = cFSubtletyHeroData.viewFov;
				return;
			}
		}
		CFNanoHeroKind kind = actor.HeroProfile.kind;
		if ((bool)root.GetComponent<CFHeroWeaponMount>() || (kind >= CFNanoHeroKind.MasterHunterDragon && kind < CFNanoHeroKind.HumanHeroTerminator))
		{
			root.transform.localScale = Vector3.one;
			root.transform.localPosition = ((!root.GetComponent<CFHeroWeaponMount>() && (kind == CFNanoHeroKind.MasterHunterDragon || kind == CFNanoHeroKind.HeroVeteran)) ? new Vector3(0f, 0.015f, -0.025f) : new Vector3(0.014f, -0.018f, 0.035f));
			if (!root.GetComponent<CFHeroWeaponMount>() && (kind == CFNanoHeroKind.MasterHunterDragon || kind == CFNanoHeroKind.HeroVeteran))
			{
				root.transform.localRotation = Quaternion.identity;
			}
			if (kind == CFNanoHeroKind.TopMasterHero && native.motion.sourceResource.IndexOf("Dual", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				root.transform.localPosition = new Vector3(0.014f, -0.005f, 0.08f);
			}
			return;
		}
		Bounds bounds = default(Bounds);
		bool flag = true;
		foreach (SkinnedMeshRenderer item in from r in root.GetComponentsInChildren<SkinnedMeshRenderer>()
			where r.enabled && Use(r)
			select r)
		{
			Mesh sharedMesh = item.sharedMesh;
			Vector3[] vertices = sharedMesh.vertices;
			BoneWeight[] boneWeights = sharedMesh.boneWeights;
			Matrix4x4[] bind = sharedMesh.bindposes;
			Matrix4x4[] array = item.bones.Select((Transform bone, int i) => root.transform.worldToLocalMatrix * bone.localToWorldMatrix * bind[i]).ToArray();
			for (int num = 0; num < vertices.Length; num++)
			{
				BoneWeight boneWeight = boneWeights[num];
				Vector3 point = vertices[num];
				Vector3 vector = array[boneWeight.boneIndex0].MultiplyPoint3x4(point) * boneWeight.weight0 + array[boneWeight.boneIndex1].MultiplyPoint3x4(point) * boneWeight.weight1 + array[boneWeight.boneIndex2].MultiplyPoint3x4(point) * boneWeight.weight2 + array[boneWeight.boneIndex3].MultiplyPoint3x4(point) * boneWeight.weight3;
				vector = root.transform.localRotation * vector;
				if (flag)
				{
					bounds = new Bounds(vector, Vector3.zero);
					flag = false;
				}
				else
				{
					bounds.Encapsulate(vector);
				}
			}
		}
		if (!flag)
		{
			float num2 = Mathf.Clamp(((actor.HeroIndex == 1) ? 0.7f : 0.6f) / Mathf.Max(0.1f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z))), 0.5f, 4f);
			root.transform.localScale = Vector3.one * num2;
			root.transform.localPosition = new Vector3((actor.HeroIndex == 1) ? 0.15f : 0.06f, -0.14f, 0.65f) - bounds.center * num2;
			float num3 = bounds.min.z * num2 + root.transform.localPosition.z;
			if (num3 < 0.08f)
			{
				root.transform.localPosition += Vector3.forward * (0.08f - num3);
			}
			if (actor.HeroIndex == 9 && native.motion.sourceResource.IndexOf("Arcane", StringComparison.OrdinalIgnoreCase) < 0)
			{
				root.transform.localPosition += new Vector3(0f, -0.1f, -0.35f);
			}
		}
		bool Use(SkinnedMeshRenderer r)
		{
			int valueOrDefault = (r.GetComponent<CFAllMeshSource>()?.textureSlots?.FirstOrDefault()).GetValueOrDefault();
			switch (actor.HeroIndex)
			{
			case 0:
			case 3:
			case 5:
				return valueOrDefault > 0;
			case 1:
			case 2:
			case 4:
			case 6:
			case 8:
				return valueOrDefault > 1;
			default:
				return true;
			}
		}
	}

	private void AddHeroArms()
	{
		if (actor.HeroProfile != null)
		{
			return;
		}
		CFCharacterRoster.Side side = CFCharacterRoster.Selected(actor.AppearanceTeam)?.For(actor.AppearanceTeam);
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		CFArmModelSkin cFArmModelSkin = heroProfile?.arms ?? side?.arms;
		if (cFArmModelSkin == null || !native)
		{
			return;
		}
		CFArmModelSkin.Part[] parts = cFArmModelSkin.parts;
		foreach (CFArmModelSkin.Part part in parts)
		{
			Transform[] array = part.boneNames.Select((string n) => native.bones.FirstOrDefault((Transform b) => (bool)b && b.name == n)).ToArray();
			if (array.Any((Transform b) => !b))
			{
				Debug.LogWarning("[Nano4] Hero arm rig missing source bones");
				continue;
			}
			GameObject obj = new GameObject(part.hand ? "Hero Fview hand" : "Hero Fview arm");
			obj.layer = 6;
			obj.transform.SetParent(root.transform, worldPositionStays: false);
			SkinnedMeshRenderer skinnedMeshRenderer = obj.AddComponent<SkinnedMeshRenderer>();
			skinnedMeshRenderer.sharedMesh = part.mesh;
			skinnedMeshRenderer.bones = array;
			skinnedMeshRenderer.rootBone = array[0];
			skinnedMeshRenderer.sharedMaterial = ((!part.hand) ? (heroProfile?.armMaterial ?? side.armMaterial) : (heroProfile?.handMaterial ?? side.handMaterial));
			skinnedMeshRenderer.updateWhenOffscreen = true;
			skinnedMeshRenderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 10f);
		}
	}

	private string Find(params string[] names)
	{
		if (!native)
		{
			return null;
		}
		return names.Select((string n) => native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name.Equals(n, StringComparison.OrdinalIgnoreCase))?.name).FirstOrDefault((string n) => n != null);
	}

	public void PlayAttack(bool heavy, int attackIndex = 0, float rate = 1f)
	{
		if (!native)
		{
			return;
		}
		if ((bool)actor.HeroRuntime && actor.HeroRuntime.BattleForm)
		{
			if (heavy)
			{
				Sequence("btlbigshot_0", "btlbigshot_1", "btlbigshot_2");
			}
			else
			{
				PlayNamed("combo_1_A", "combo_1");
			}
			return;
		}
		string clip = (heavy ? Find("bigshot", "fire_2", "fire2", "fire") : Find((((attackIndex > 0) ? attackIndex : (++combo)) % 2 == 1) ? "combo_1" : "combo_2", "combo_1", "combo1", "fire", "fire_1", "attack"));
		if (clip == null)
		{
			clip = native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name.IndexOf("shot", StringComparison.OrdinalIgnoreCase) >= 0)?.name;
		}
		if (clip != null)
		{
			native.speed = rate;
			native.Play(clip);
			end = Time.time + (float)native.motion.animations.First((CFSourceAnimation a) => a.name == clip).times.Last() * 0.001f / Mathf.Max(0.01f, rate);
		}
	}

	public bool PlayRated(string clip, float rate)
	{
		if (!PlayNamed(clip))
		{
			return false;
		}
		native.speed = rate;
		end = Time.time + Duration(clip) / Mathf.Max(0.01f, rate);
		return true;
	}

	public bool PlayNamed(params string[] names)
	{
		sequence.Clear();
		string clip = Find(names);
		if (clip == null)
		{
			return false;
		}
		native.speed = 1f;
		native.Play(clip);
		end = Time.time + (float)native.motion.animations.First((CFSourceAnimation a) => a.name == clip).times.Last() * 0.001f;
		return true;
	}

	private float Duration(string clip)
	{
		return (float)native.motion.animations.First((CFSourceAnimation a) => a.name == clip).times.Last() * 0.001f;
	}

	private void Next()
	{
		if (sequence.Count != 0)
		{
			string clip = sequence.Dequeue();
			native.speed = 1f;
			native.Play(clip);
			end = Time.time + Duration(clip);
		}
	}

	public bool Sequence(params string[] names)
	{
		if (!native)
		{
			return false;
		}
		sequence.Clear();
		foreach (string text in names)
		{
			string text2 = Find(text);
			if (text2 != null)
			{
				sequence.Enqueue(text2);
			}
		}
		if (sequence.Count == 0)
		{
			return false;
		}
		Next();
		return true;
	}

	public void StopSaviorFire()
	{
		saviorFiring = false;
		saviorHasShot = false;
		saviorWindup = 0f;
	}

	public void SetSaviorMode(bool launcher)
	{
		if ((bool)EquippedSource)
		{
			ViewKey = ViewKeyFor(EquippedSource, launcher ? "launcher" : "");
		}
		saviorFiring = false;
		saviorWindup = 0f;
		idle = Find(launcher ? "idle_0_A" : "idle_0");
		PlayNamed(launcher ? "change_01" : "change_02");
	}

	public bool PrepareSaviorFire(bool launcher)
	{
		if (!native)
		{
			return !actor.IsPlayer;
		}
		saviorLastRequest = Time.time;
		if (!saviorFiring)
		{
			saviorFiring = true;
			saviorHasShot = false;
		}
		return true;
	}

	public void FireSaviorLauncher()
	{
		saviorHasShot = true;
		PlayNamed("fire_A");
		root.GetComponent<CFSaviorWeaponFx>()?.LauncherShot();
	}

	public bool Fire(bool alternate = false)
	{
		if (!native)
		{
			return false;
		}
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.TopMasterHero)
		{
			lastFire = Time.time;
			bool flag = actor.HeroRuntime.FormIndex > 0 && (alternate || ++combo % 2 == 0);
			root.GetComponent<CFHeroWeaponEffects>()?.Shot(flag);
			return PlayNamed(flag ? "fire_L" : "fire");
		}
		CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
		if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.Savior)
		{
			saviorHasShot = true;
			root.GetComponent<CFSaviorWeaponFx>()?.PrimaryShot();
			return PlayNamed("fire");
		}
		lastFire = Time.time;
		CFHeroWeaponEffects component = root.GetComponent<CFHeroWeaponEffects>();
		int num;
		if (alternate)
		{
			CFNanoHeroProfile heroProfile3 = actor.HeroProfile;
			num = ((heroProfile3 != null && heroProfile3.kind == CFNanoHeroKind.Savior) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		bool flag2 = (byte)num != 0;
		if (!flag2 && (!component || !component.Shot()))
		{
			CFMuzzleFlash[] componentsInChildren = root.GetComponentsInChildren<CFMuzzleFlash>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].EmitHeroShot();
			}
		}
		string text = (alternate ? "_A" : "");
		string text2 = (((bool)actor.Player && actor.Player.GetComponent<PlayerMovement>().IsCrouching) ? "C_" : "");
		string text3 = Find(text2 + "fire" + text, "fire" + text, "fire", "prefire");
		if (text3 == null)
		{
			return false;
		}
		if (!flag2 && Time.time < end && (native.currentAnimation == text3 || native.currentAnimation.IndexOf("prefire", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		string text4 = Find(text2 + "prefire" + text, "prefire" + text);
		string text5 = Find(text2 + "postfire" + text, "postfire" + text);
		return Sequence(((!alternate || actor.HeroIndex != 1) ? new string[3] { text4, text3, text5 } : new string[5]
		{
			Find("change_01"),
			text4,
			text3,
			text5,
			Find("change_02")
		}).Where((string x) => x != null).ToArray());
	}

	public void Transient(GameObject source, float duration, params string[] clips)
	{
		if ((bool)source)
		{
			SetRole(source);
			PlayNamed(clips);
			restoreAt = Time.time + Mathf.Max(duration, end - Time.time + 0.05f);
		}
	}

	public float TransientFire(GameObject source, bool includeSelect = true)
	{
		if (!source)
		{
			return 0f;
		}
		SetRole(source);
		string[] array = (from n in (!includeSelect) ? new string[3] { "prefire", "fire", "postfire" } : new string[4] { "select", "prefire", "fire", "postfire" }
			select Find(n) into n
			where n != null
			select n).Distinct().ToArray();
		float num = 0f;
		float num2 = -1f;
		string[] array2 = array;
		foreach (string clip in array2)
		{
			CFSourceAnimation cFSourceAnimation = native.motion.animations.First((CFSourceAnimation x) => x.name == clip);
			for (int num4 = 0; num4 < cFSourceAnimation.events.Length; num4++)
			{
				if ((cFSourceAnimation.events[num4].IndexOf("ReleaseBullet", StringComparison.OrdinalIgnoreCase) >= 0 || cFSourceAnimation.events[num4].IndexOf("Throw", StringComparison.OrdinalIgnoreCase) >= 0) && num2 < 0f)
				{
					num2 = num + (float)cFSourceAnimation.times[num4] * 0.001f;
				}
			}
			num += Duration(clip);
		}
		if (num2 < 0f)
		{
			num2 = 0f;
			array2 = array;
			foreach (string text in array2)
			{
				if (text == "fire")
				{
					break;
				}
				num2 += Duration(text);
			}
		}
		Sequence(array);
		restoreAt = Time.time + num + 0.05f;
		return num2;
	}

	public void Scope(bool show)
	{
		if ((bool)root)
		{
			root.SetActive(!show);
		}
	}

	private void Update()
	{
		if (saviorFiring && saviorHasShot && (bool)native)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.Savior && Time.time >= saviorWindup && Time.time - saviorLastRequest > 0.16f && Time.time >= end)
			{
				saviorFiring = false;
				string text = Find(actor.HeroRuntime.SaviorLauncher ? "idle_0_A" : "idle_0");
				if (text != null)
				{
					native.CrossFade(text, 0.08f, repeat: true);
					end = 0f;
				}
			}
		}
		if (restoreAt > 0f && Time.time >= restoreAt)
		{
			restoreAt = 0f;
			SetRole();
		}
		if (!actor)
		{
			return;
		}
		if (!actor.Alive)
		{
			Hide();
		}
		else if (TunerPreview)
		{
			if ((bool)native && Time.time >= end && idle != null)
			{
				if (sequence.Count > 0)
				{
					Next();
				}
				else if (native.currentAnimation != idle || !native.loop)
				{
					native.Play(idle, repeat: true);
				}
			}
		}
		else
		{
			if (!native || ExternalPoseLocked || !(Time.time >= end) || idle == null)
			{
				return;
			}
			if (sequence.Count > 0)
			{
				Next();
				return;
			}
			CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
			if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.HumanHeroTerminator)
			{
				if (actor.Shielded)
				{
					PlayNamed("Skill1_2");
					native.loop = true;
					return;
				}
				if (native.currentAnimation == "Skill1_2")
				{
					PlayNamed("Skill1_3");
					return;
				}
			}
			Rigidbody component = actor.GetComponent<Rigidbody>();
			bool flag = (bool)component && Vector3.ProjectOnPlane(component.linearVelocity, Vector3.up).sqrMagnitude > 0.2f;
			Vector3 vector = (component ? actor.transform.InverseTransformDirection(component.linearVelocity) : Vector3.zero);
			string text2 = ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? ((vector.z < 0f) ? "run_Back" : "run") : ((vector.x < 0f) ? "run_Left" : "run_Right"));
			PlayerMovement playerMovement = (actor.Player ? actor.Player.GetComponent<PlayerMovement>() : null);
			string text3 = (((bool)playerMovement && playerMovement.IsCrouching) ? "C_" : "");
			string text4 = ((!actor.HeroRuntime || !actor.HeroRuntime.SaviorLauncher) ? (((bool)actor.HeroRuntime && actor.HeroRuntime.BattleForm) ? (flag ? Find("run_A", "run") : Find("idle_0_A", "idle_0")) : (flag ? (Find(text3 + text2, text2, text3 + "run", "run", "walk") ?? idle) : (Find(text3 + "idle", text3 + "idle_0") ?? idle))) : (flag ? Find("run_A") : Find("idle_0_A")));
			if ((bool)playerMovement && !playerMovement.Grounded && component.linearVelocity.y > 0.5f)
			{
				text4 = Find("jump") ?? text4;
			}
			if (native.currentAnimation != text4 || !native.loop)
			{
				native.speed = 1f;
				native.Play(text4, repeat: true);
			}
		}
	}

	public void Hide()
	{
		TunerPreview = false;
		EquippedSource = null;
		saviorFiring = false;
		saviorWindup = 0f;
		ExternalPoseLocked = false;
		if (ownsView && (bool)view)
		{
			view.fieldOfView = previousFov;
			view.nearClipPlane = previousNear;
		}
		ownsView = false;
		ViewKey = null;
		sequence.Clear();
		restoreAt = 0f;
		if ((bool)root)
		{
			root.SetActive(value: false);
			UnityEngine.Object.Destroy(root);
		}
		root = null;
		native = null;
	}

	private void OnDestroy()
	{
		Hide();
	}
}
