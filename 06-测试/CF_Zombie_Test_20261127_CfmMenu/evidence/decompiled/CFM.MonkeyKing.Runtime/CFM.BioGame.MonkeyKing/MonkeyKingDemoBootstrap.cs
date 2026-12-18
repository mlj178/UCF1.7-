using System;
using System.Reflection;
using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public class MonkeyKingDemoBootstrap : MonoBehaviour
{
	private static class CompatInput
	{
		private static bool _legacyDisabled;

		private static bool _reflectionInitialized;

		private static PropertyInfo _kbCurrentProp;

		private static PropertyInfo _mouseCurrentProp;

		private static PropertyInfo _mousePosProp;

		private static PropertyInfo _mouseDeltaProp;

		private static PropertyInfo _mouseLeftProp;

		private static PropertyInfo _mouseRightProp;

		public static bool GetKey(string keyName)
		{
			return QueryKey(keyName, downOnly: false);
		}

		public static bool GetKeyDown(string keyName)
		{
			return QueryKey(keyName, downOnly: true);
		}

		private static bool QueryKey(string keyName, bool downOnly)
		{
			if (!_legacyDisabled)
			{
				try
				{
					KeyCode key = ParseLegacyKey(keyName);
					return downOnly ? Input.GetKeyDown(key) : Input.GetKey(key);
				}
				catch (InvalidOperationException)
				{
					_legacyDisabled = true;
				}
			}
			EnsureNewInputReflection();
			object obj = _kbCurrentProp?.GetValue(null);
			if (obj == null)
			{
				return false;
			}
			string name = MapNewInputKeyProp(keyName);
			object obj2 = obj.GetType().GetProperty(name)?.GetValue(obj);
			if (obj2 == null)
			{
				return false;
			}
			PropertyInfo property = obj2.GetType().GetProperty(downOnly ? "wasPressedThisFrame" : "isPressed");
			if (property != null)
			{
				return (bool)property.GetValue(obj2);
			}
			return false;
		}

		public static bool GetMouseButtonDown(int button)
		{
			if (!_legacyDisabled)
			{
				try
				{
					return Input.GetMouseButtonDown(button);
				}
				catch (InvalidOperationException)
				{
					_legacyDisabled = true;
				}
			}
			EnsureNewInputReflection();
			object obj = _mouseCurrentProp?.GetValue(null);
			if (obj == null)
			{
				return false;
			}
			object obj2 = ((button == 0) ? _mouseLeftProp : _mouseRightProp)?.GetValue(obj);
			if (obj2 == null)
			{
				return false;
			}
			PropertyInfo property = obj2.GetType().GetProperty("wasPressedThisFrame");
			if (property != null)
			{
				return (bool)property.GetValue(obj2);
			}
			return false;
		}

		public static Vector2 GetMouseDelta()
		{
			if (!_legacyDisabled)
			{
				try
				{
					return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
				}
				catch (InvalidOperationException)
				{
					_legacyDisabled = true;
				}
			}
			EnsureNewInputReflection();
			object obj = _mouseCurrentProp?.GetValue(null);
			object obj2 = ((obj == null) ? null : _mouseDeltaProp?.GetValue(obj));
			MethodInfo methodInfo = obj2?.GetType().GetMethod("ReadValue", Type.EmptyTypes);
			if (methodInfo != null)
			{
				return (Vector2)methodInfo.Invoke(obj2, null) * 0.08f;
			}
			return Vector2.zero;
		}

		public static Vector2 GetMouseScreenPos()
		{
			if (!_legacyDisabled)
			{
				try
				{
					return Input.mousePosition;
				}
				catch (InvalidOperationException)
				{
					_legacyDisabled = true;
				}
			}
			EnsureNewInputReflection();
			object obj = _mouseCurrentProp?.GetValue(null);
			object obj2 = ((obj == null) ? null : _mousePosProp?.GetValue(obj));
			MethodInfo methodInfo = obj2?.GetType().GetMethod("ReadValue", Type.EmptyTypes);
			if (!(methodInfo != null))
			{
				return Vector2.zero;
			}
			return (Vector2)methodInfo.Invoke(obj2, null);
		}

		private static KeyCode ParseLegacyKey(string k)
		{
			return k switch
			{
				"LeftShift" => KeyCode.LeftShift, 
				"Space" => KeyCode.Space, 
				"Escape" => KeyCode.Escape, 
				_ => (KeyCode)Enum.Parse(typeof(KeyCode), k, ignoreCase: true), 
			};
		}

		private static string MapNewInputKeyProp(string k)
		{
			return k switch
			{
				"LeftShift" => "leftShiftKey", 
				"Space" => "spaceKey", 
				"Escape" => "escapeKey", 
				_ => k.ToLowerInvariant() + "Key", 
			};
		}

		private static void EnsureNewInputReflection()
		{
			if (!_reflectionInitialized)
			{
				_reflectionInitialized = true;
				Type type = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
				Type type2 = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
				_kbCurrentProp = type?.GetProperty("current", BindingFlags.Static | BindingFlags.Public);
				_mouseCurrentProp = type2?.GetProperty("current", BindingFlags.Static | BindingFlags.Public);
				_mousePosProp = type2?.GetProperty("position");
				_mouseDeltaProp = type2?.GetProperty("delta");
				_mouseLeftProp = type2?.GetProperty("leftButton");
				_mouseRightProp = type2?.GetProperty("rightButton");
			}
		}
	}

	[Header("Auto-Setup Options")]
	public MonkeyKingHeroPawn HeroPawn;

	public MonkeyKingConfigSO OptionalConfig;

	public bool BuildTestArenaOnAwake = true;

	public bool LockCursorOnClick = true;

	public float MouseSensitivity = 2f;

	private HudSkillEventData _lastSkillEvent;

	private float _repulseBadgeEndTime;

	private int _lastRepulsedZombieCount;

	private Vector3 _heroSpawnPoint = new Vector3(0f, 1.15f, -6f);

	private void Awake()
	{
		if (BuildTestArenaOnAwake)
		{
			BuildTestArena();
		}
		if (HeroPawn == null)
		{
			GameObject gameObject = new GameObject("BioGameMonkeyKingHeroPawn");
			gameObject.transform.position = _heroSpawnPoint;
			CharacterController characterController = gameObject.AddComponent<CharacterController>();
			characterController.height = 1.85f;
			characterController.radius = 0.38f;
			characterController.center = new Vector3(0f, 0.93f, 0f);
			HeroPawn = gameObject.AddComponent<MonkeyKingHeroPawn>();
			if (OptionalConfig != null)
			{
				HeroPawn.Config = OptionalConfig;
			}
		}
		HeroPawn.OnHudSkillEvent += delegate(HudSkillEventData evt)
		{
			_lastSkillEvent = evt;
		};
		HeroPawn.OnMonkeyRepulseHudFeedback += delegate(int count, float dur)
		{
			_lastRepulsedZombieCount = count;
			_repulseBadgeEndTime = Time.time + dur;
		};
	}

	private void Update()
	{
		if (HeroPawn == null)
		{
			return;
		}
		if (CompatInput.GetKeyDown("Escape"))
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		else if (LockCursorOnClick && CompatInput.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked && GUIUtility.hotControl == 0)
		{
			Vector2 mouseScreenPos = CompatInput.GetMouseScreenPos();
			if (mouseScreenPos.x > 340f || mouseScreenPos.y < (float)Screen.height - 260f)
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
		}
		if (Cursor.lockState == CursorLockMode.Locked)
		{
			Vector2 mouseDelta = CompatInput.GetMouseDelta();
			HeroPawn.AddLookInput(mouseDelta.x * MouseSensitivity, mouseDelta.y * MouseSensitivity);
		}
		Vector2 zero = Vector2.zero;
		if (CompatInput.GetKey("W"))
		{
			zero.y += 1f;
		}
		if (CompatInput.GetKey("S"))
		{
			zero.y -= 1f;
		}
		if (CompatInput.GetKey("D"))
		{
			zero.x += 1f;
		}
		if (CompatInput.GetKey("A"))
		{
			zero.x -= 1f;
		}
		bool key = CompatInput.GetKey("LeftShift");
		HeroPawn.SetMoveInput(zero, key);
		if (CompatInput.GetKeyDown("Space"))
		{
			HeroPawn.TryNormalJump();
		}
		if (CompatInput.GetKeyDown("E") || CompatInput.GetKeyDown("F"))
		{
			HeroPawn.OnRequestCastSkill();
		}
		if (Cursor.lockState == CursorLockMode.Locked || !LockCursorOnClick)
		{
			if (CompatInput.GetMouseButtonDown(0))
			{
				HeroPawn.WeaponController.TryLightAttack();
			}
			if (CompatInput.GetMouseButtonDown(1))
			{
				HeroPawn.WeaponController.TryHeavyAttack();
			}
		}
		if (CompatInput.GetKeyDown("V"))
		{
			MonkeyKingViewMode newMode = (MonkeyKingViewMode)((int)(HeroPawn.ViewMode + 1) % 3);
			HeroPawn.SetViewMode(newMode);
		}
		if (CompatInput.GetKeyDown("B"))
		{
			HeroPawn.SetSpeedBuff(!HeroPawn.HasSpeedBuff);
		}
		if (CompatInput.GetKeyDown("K"))
		{
			HeroPawn.Die(killedByBaiGuJing: true);
		}
		if (CompatInput.GetKeyDown("R"))
		{
			HeroPawn.RespawnHero(_heroSpawnPoint);
		}
	}

	private void BuildTestArena()
	{
		GameObject gameObject = new GameObject("[DemoArena] CFM_MonkeyKing_Stage");
		if (UnityEngine.Object.FindAnyObjectByType<Light>() == null)
		{
			GameObject obj = new GameObject("Directional Light");
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			obj.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
			Light light = obj.AddComponent<Light>();
			light.type = LightType.Directional;
			light.intensity = 1.15f;
			light.color = new Color(1f, 0.96f, 0.88f);
		}
		GameObject obj2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj2.name = "ArenaFloor_Stone";
		obj2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj2.transform.position = new Vector3(0f, -0.5f, 0f);
		obj2.transform.localScale = new Vector3(44f, 1f, 44f);
		obj2.GetComponent<Renderer>().sharedMaterial = MonkeyKingRigFactory.CreateCompatibleMaterial("Mat_ArenaFloor", new Color(0.24f, 0.23f, 0.25f), 0.1f, 0.3f);
		obj2.AddComponent<MonkeyKingSurfaceTag>().SurfaceType = MonkeyKingSurfaceType.Stone;
		CreateSurfaceTestPillar(gameObject.transform, "Pillar_Metal (Decal 300000149)", new Vector3(-6.5f, 1.25f, 2.5f), new Color(0.58f, 0.62f, 0.68f), MonkeyKingSurfaceType.Metal);
		CreateSurfaceTestPillar(gameObject.transform, "Pillar_Stone (Decal 300000150)", new Vector3(-6.5f, 1.25f, 0f), new Color(0.42f, 0.4f, 0.38f), MonkeyKingSurfaceType.Stone);
		CreateSurfaceTestPillar(gameObject.transform, "Pillar_Wood (Decal 300000151)", new Vector3(-6.5f, 1.25f, -2.5f), new Color(0.48f, 0.3f, 0.14f), MonkeyKingSurfaceType.Wood);
		SpawnZombieDummy(gameObject.transform, "Zombie_Terminator_1", new Vector3(-1.8f, 1f, 3.5f), isBaiGuJing: false, 3500f);
		SpawnZombieDummy(gameObject.transform, "Zombie_Terminator_2", new Vector3(1.8f, 1f, 3.8f), isBaiGuJing: false, 3500f);
		SpawnZombieDummy(gameObject.transform, "Zombie_Terminator_3", new Vector3(0f, 1f, 5.5f), isBaiGuJing: false, 3500f);
		SpawnZombieDummy(gameObject.transform, "Boss_BaiGuJing (White Bone Demon)", new Vector3(0f, 1.15f, 2.6f), isBaiGuJing: true, 4800f);
		CreateBioPortalPair(gameObject.transform, new Vector3(7f, 1.1f, 0f), new Vector3(0f, 5.5f, 3.2f));
		GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		gameObject2.name = "Landmark_LianHuaTai (Audio 12411)";
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		gameObject2.transform.position = new Vector3(6.5f, 0.12f, -5f);
		gameObject2.transform.localScale = new Vector3(3.2f, 0.12f, 3.2f);
		gameObject2.GetComponent<Renderer>().sharedMaterial = MonkeyKingRigFactory.CreateCompatibleMaterial("Mat_LotusAltar", new Color(0.92f, 0.45f, 0.58f), 0.3f, 0.6f);
		GameObject obj3 = new GameObject("Trigger_LianHuaTai");
		obj3.transform.SetParent(gameObject2.transform, worldPositionStays: false);
		SphereCollider sphereCollider = obj3.AddComponent<SphereCollider>();
		sphereCollider.isTrigger = true;
		sphereCollider.radius = 0.85f;
		obj3.AddComponent<MonkeyKingLandmarkZone>().LandmarkSoundID = MonkeyKingSoundID.Interact_LianHuaTai;
	}

	private static void CreateSurfaceTestPillar(Transform parent, string name, Vector3 pos, Color color, MonkeyKingSurfaceType surface)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj.name = name;
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.position = pos;
		obj.transform.localScale = new Vector3(1.4f, 2.5f, 1.4f);
		obj.GetComponent<Renderer>().sharedMaterial = MonkeyKingRigFactory.CreateCompatibleMaterial("Mat_" + surface, color, (surface == MonkeyKingSurfaceType.Metal) ? 0.85f : 0.15f, 0.55f);
		obj.AddComponent<MonkeyKingSurfaceTag>().SurfaceType = surface;
	}

	private static void SpawnZombieDummy(Transform parent, string name, Vector3 pos, bool isBaiGuJing, float hp)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.position = pos;
		CharacterController characterController = gameObject.AddComponent<CharacterController>();
		characterController.height = (isBaiGuJing ? 2.1f : 1.85f);
		characterController.radius = 0.42f;
		characterController.center = new Vector3(0f, characterController.height * 0.5f, 0f);
		Color baseColor = (isBaiGuJing ? new Color(0.88f, 0.85f, 0.95f) : new Color(0.22f, 0.52f, 0.26f));
		Material sharedMaterial = MonkeyKingRigFactory.CreateCompatibleMaterial("Mat_" + name, baseColor, 0.2f, 0.45f);
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
		UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, characterController.height * 0.5f, 0f);
		obj.transform.localScale = (isBaiGuJing ? new Vector3(0.85f, 1.05f, 0.85f) : new Vector3(0.78f, 0.92f, 0.78f));
		obj.GetComponent<Renderer>().sharedMaterial = sharedMaterial;
		MonkeyKingZombieDummy monkeyKingZombieDummy = gameObject.AddComponent<MonkeyKingZombieDummy>();
		monkeyKingZombieDummy.ZombieName = name;
		monkeyKingZombieDummy.IsBaiGuJing = isBaiGuJing;
		monkeyKingZombieDummy.MaxHealth = hp;
		monkeyKingZombieDummy.CurrentHealth = hp;
	}

	private static void CreateBioPortalPair(Transform parent, Vector3 entryPos, Vector3 exitAboveZombiesPos)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		gameObject.name = "BioTransportPortal_Entry";
		UnityEngine.Object.Destroy(gameObject.GetComponent<Collider>());
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.position = entryPos;
		gameObject.transform.localScale = new Vector3(1.6f, 1.1f, 1.6f);
		gameObject.GetComponent<Renderer>().sharedMaterial = MonkeyKingRigFactory.CreateCompatibleMaterial("Mat_BioPortal", new Color(0.18f, 0.72f, 1f), 0.3f, 0.8f, new Color(0.08f, 0.42f, 0.85f));
		GameObject gameObject2 = new GameObject("BioTransportPortal_ExitAirDrop");
		gameObject2.transform.SetParent(parent, worldPositionStays: false);
		gameObject2.transform.position = exitAboveZombiesPos;
		gameObject2.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
		GameObject obj = new GameObject("BioTransportTrigger");
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.size = new Vector3(1.2f, 2f, 1.2f);
		obj.AddComponent<MonkeyKingBioTransportPortal>().DestinationPoint = gameObject2.transform;
	}

	private void OnGUI()
	{
		if (HeroPawn == null)
		{
			return;
		}
		GUI.Box(new Rect(14f, 14f, 335f, 252f), "CFM HERO: NGỘ KHÔNG (20220001000)");
		GUILayout.BeginArea(new Rect(24f, 40f, 315f, 220f));
		GUILayout.Label($"HP: {HeroPawn.CurrentHealth:F0} / {HeroPawn.MaxHealth:F0}  |  View [V]: {HeroPawn.ViewMode}");
		GUILayout.Label($"PhysicsState: {HeroPawn.PhysicsState} ({(int)HeroPawn.PhysicsState})  |  Vy: {HeroPawn.VerticalVelocity:F2} m/s");
		string text = ((HeroPawn.SkillActiveRemaining > 0f) ? $"ACTIVE ({HeroPawn.SkillActiveRemaining:F1}s) [LockFire=ON]" : ((HeroPawn.SkillCooldownRemaining > 0f) ? $"CD {HeroPawn.SkillCooldownRemaining:F1}s" : "READY [Press E]"));
		GUILayout.Label("Skill 10022 (Cân Đẩu Vân): " + text);
		GUILayout.Label(string.Format("Speed Buff [B]: {0}  |  Pitch: {1:F0}°", HeroPawn.HasSpeedBuff ? "ON (FOV Boost)" : "OFF", HeroPawn.AimPitchDegrees));
		GUILayout.Space(4f);
		GUILayout.Label("Controls: WASD + Space | LMB: Light 1/2 | RMB: Heavy Slam\n[E]: Skill 10022 | [V]: 1P/3P | [B]: Buff | [K]: Die | [R]: Reset");
		GUILayout.BeginHorizontal();
		if (GUILayout.Button("Cast Skill [E]"))
		{
			HeroPawn.OnRequestCastSkill();
		}
		if (GUILayout.Button("1P / 3P [V]"))
		{
			HeroPawn.SetViewMode((MonkeyKingViewMode)((int)(HeroPawn.ViewMode + 1) % 3));
		}
		if (GUILayout.Button("Heavy [RMB]"))
		{
			HeroPawn.WeaponController.TryHeavyAttack();
		}
		GUILayout.EndHorizontal();
		GUILayout.EndArea();
		if (Time.time < _repulseBadgeEndTime)
		{
			Color color = GUI.color;
			GUI.color = new Color(1f, 0.84f, 0.18f, 1f);
			GUI.Box(new Rect((float)Screen.width * 0.5f - 175f, 80f, 350f, 44f), $"★ MONKEY REPULSE! Đẩy lùi {_lastRepulsedZombieCount} Zombie (5.2m AoE) ★");
			GUI.color = color;
		}
		if (HeroPawn.SoundController != null && HeroPawn.SoundController.RecentSoundLog.Count > 0)
		{
			int count = HeroPawn.SoundController.RecentSoundLog.Count;
			float num = 26f + (float)count * 19f;
			GUI.Box(new Rect(14f, (float)Screen.height - num - 14f, 420f, num), "Wwise Sound Dispatch Log (1P=0.692 / 3P=0.415)");
			for (int i = 0; i < count; i++)
			{
				GUI.Label(new Rect(24f, (float)Screen.height - num + 10f + (float)i * 18f, 400f, 20f), HeroPawn.SoundController.RecentSoundLog[i]);
			}
		}
	}
}
