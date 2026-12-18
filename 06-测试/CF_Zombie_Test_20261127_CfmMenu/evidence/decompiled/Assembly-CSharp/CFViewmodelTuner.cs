using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CFBots;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

[DefaultExecutionOrder(900)]
public class CFViewmodelTuner : MonoBehaviour
{
	[Serializable]
	public class ViewSetting
	{
		public string weapon;

		public float fov;

		public Vector3 origin;
	}

	[Serializable]
	public class Profile
	{
		public string name;

		public List<ViewSetting> weapons = new List<ViewSetting>();
	}

	[Serializable]
	public class ProfileFile
	{
		public int version = 1;

		public string activeProfile = "";

		public List<Profile> profiles = new List<Profile>();
	}

	private sealed class HeroViewOption
	{
		public GameObject source;

		public string label;

		public string slot;
	}

	private const string ProjectProfile = "Mặc định project";

	private CFArsenalMenu menu;

	private WeaponController controller;

	private PlayerControl control;

	private CFEngineWeaponBridge current;

	private CFNanoHands currentHands;

	private CFNativeWeaponPlayer handInstance;

	private GameObject canvasObject;

	private GameObject panel;

	private Font font;

	private Text weaponLabel;

	private Text statusLabel;

	private Dropdown profileDropdown;

	private Dropdown weaponDropdown;

	private InputField profileName;

	private readonly Slider[] sliders = new Slider[4];

	private readonly InputField[] fields = new InputField[4];

	private readonly Dictionary<string, ViewSetting> defaults = new Dictionary<string, ViewSetting>(StringComparer.Ordinal);

	private Dictionary<string, ViewSetting> draft = new Dictionary<string, ViewSetting>(StringComparer.Ordinal);

	private ProfileFile file = new ProfileFile();

	private string active = "";

	private string weaponName = "";

	private int[] weaponIndexes;

	private readonly List<HeroViewOption> heroViews = new List<HeroViewOption>();

	private int optionsHero = -1;

	private bool initialized;

	private bool syncing;

	private bool dirty;

	private bool hadControl;

	private bool nativeOptionsShown;

	private CursorLockMode oldLock;

	private bool oldCursor;

	private float nextTestShot;

	private InputAction toggleAction;

	public bool IsOpen { get; private set; }

	public bool HasUnsavedChanges => dirty;

	public string ActiveProfile => active;

	public string CurrentWeapon => weaponName;

	public string ProfilePath => Path.Combine(Application.persistentDataPath, "CFViewmodelProfiles.json");

	public static bool IsAnyOpen { get; private set; }

	public string[] HeroWeaponOptions => heroViews.Select((HeroViewOption v) => v.label).ToArray();

	private static ViewSetting Copy(ViewSetting s)
	{
		return new ViewSetting
		{
			weapon = s.weapon,
			fov = s.fov,
			origin = s.origin
		};
	}

	private static float OriginLimit(string key)
	{
		if (key == null || !key.StartsWith("Hero/"))
		{
			return 0.3f;
		}
		return 1f;
	}

	private static bool Valid(ViewSetting s)
	{
		if (s != null && !string.IsNullOrWhiteSpace(s.weapon) && float.IsFinite(s.fov) && s.fov >= 20f && s.fov <= 100f && float.IsFinite(s.origin.x) && float.IsFinite(s.origin.y) && float.IsFinite(s.origin.z) && Mathf.Abs(s.origin.x) <= OriginLimit(s.weapon) && Mathf.Abs(s.origin.y) <= OriginLimit(s.weapon))
		{
			return Mathf.Abs(s.origin.z) <= OriginLimit(s.weapon);
		}
		return false;
	}

	public void Initialize(CFArsenalMenu owner)
	{
		if (initialized)
		{
			return;
		}
		menu = owner;
		controller = owner.controller;
		control = controller.GetComponent<PlayerControl>();
		weaponIndexes = (from i in Enumerable.Range(0, owner.catalog.entries.Length)
			where owner.catalog.entries[i].weapon.weaponObject.GetComponent<CFEngineWeaponBridge>() != null
			select i).ToArray();
		int[] array = weaponIndexes;
		foreach (int num2 in array)
		{
			CFArsenalCatalog.Entry entry = owner.catalog.entries[num2];
			CFEngineWeaponBridge component = entry.weapon.weaponObject.GetComponent<CFEngineWeaponBridge>();
			if ((bool)component)
			{
				defaults[entry.name] = new ViewSetting
				{
					weapon = entry.name,
					fov = component.viewModelFOV,
					origin = component.viewOffset
				};
			}
		}
		font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		BuildUI();
		initialized = true;
		toggleAction = new InputAction("CF Viewmodel Tuner", InputActionType.Button, "<Keyboard>/f6");
		toggleAction.performed += OnToggle;
		toggleAction.Enable();
		ReloadProfiles();
		CheckWeapon();
	}

	private void Update()
	{
		if (initialized)
		{
			if (IsOpen && PauseMenu.isPaused)
			{
				SetOpen(value: false);
			}
			CheckWeapon();
			if (IsOpen)
			{
				InputManager inputManager = controller.GetComponent<PlayerDependencies>().InputManager;
				inputManager.Shooting = false;
				inputManager.Aiming = false;
				inputManager.Reloading = false;
			}
		}
	}

	private void OnToggle(InputAction.CallbackContext context)
	{
		if (!PauseMenu.isPaused && !CFBotMatch.IsAnyMenuOpen)
		{
			SetOpen(!IsOpen);
		}
	}

	private void OnEnable()
	{
		toggleAction?.Enable();
	}

	private void OnDisable()
	{
		toggleAction?.Disable();
		if (IsOpen)
		{
			SetOpen(value: false);
		}
	}

	private void CheckWeapon()
	{
		CFNanoActor component = controller.GetComponent<CFNanoActor>();
		CFNanoHands cFNanoHands = (((bool)component && component.Alive && component.WeaponsLocked) ? component.GetComponent<CFNanoHands>() : null);
		if ((bool)cFNanoHands && (bool)cFNanoHands.Native)
		{
			CFNativeWeaponPlayer native = cFNanoHands.Native;
			if (!(currentHands == cFNanoHands) || !(handInstance == native) || !(weaponName == cFNanoHands.ViewKey))
			{
				currentHands = cFNanoHands;
				handInstance = native;
				current = null;
				weaponName = cFNanoHands.ViewKey;
				if (!draft.ContainsKey(weaponName) && cFNanoHands.LegacyViewKey != null && draft.TryGetValue(cFNanoHands.LegacyViewKey, out var value))
				{
					ViewSetting viewSetting = Copy(value);
					viewSetting.weapon = weaponName;
					draft[weaponName] = viewSetting;
				}
				if (!defaults.ContainsKey(weaponName))
				{
					defaults[weaponName] = new ViewSetting
					{
						weapon = weaponName,
						fov = currentHands.ViewFOV,
						origin = Vector3.zero
					};
				}
				ApplyCurrent();
				RefreshFields();
			}
			return;
		}
		CFEngineWeaponBridge cFEngineWeaponBridge = (controller.Id ? controller.Id.GetComponent<CFEngineWeaponBridge>() : null);
		if (cFEngineWeaponBridge == current && !currentHands)
		{
			return;
		}
		currentHands = null;
		handInstance = null;
		current = cFEngineWeaponBridge;
		weaponName = "";
		if ((bool)current)
		{
			CFArsenalItem component2 = current.GetComponent<CFArsenalItem>();
			if ((bool)component2 && defaults.ContainsKey(component2.displayName))
			{
				weaponName = component2.displayName;
			}
			else
			{
				CFArsenalCatalog.Entry entry = menu.catalog.entries.FirstOrDefault((CFArsenalCatalog.Entry x) => x.weapon == controller.Weapon || x.weapon.weaponObject.GetComponent<CFEngineWeaponBridge>()?.native.motion == current.native.motion);
				if (entry != null)
				{
					weaponName = entry.name;
				}
			}
		}
		ApplyCurrent();
		RefreshFields();
	}

	private void ApplyCurrent()
	{
		if (defaults.TryGetValue(weaponName, out var value))
		{
			ViewSetting value2;
			ViewSetting viewSetting = (draft.TryGetValue(weaponName, out value2) ? value2 : value);
			if ((bool)currentHands && (bool)currentHands.Native)
			{
				currentHands.SetView(viewSetting.fov, viewSetting.origin);
			}
			else if ((bool)current)
			{
				current.viewModelFOV = viewSetting.fov;
				current.viewOffset = viewSetting.origin;
			}
		}
	}

	public ViewSetting GetCurrentView()
	{
		if (!currentHands || !currentHands.Native)
		{
			if (!current || !defaults.ContainsKey(weaponName))
			{
				return null;
			}
			return new ViewSetting
			{
				weapon = weaponName,
				fov = current.viewModelFOV,
				origin = current.viewOffset
			};
		}
		return new ViewSetting
		{
			weapon = weaponName,
			fov = currentHands.ViewFOV,
			origin = currentHands.ViewOrigin
		};
	}

	public void SetCurrentView(float fov, Vector3 origin)
	{
		if (((bool)current || (bool)currentHands) && defaults.ContainsKey(weaponName))
		{
			ViewSetting viewSetting = new ViewSetting
			{
				weapon = weaponName,
				fov = fov,
				origin = origin
			};
			if (!Valid(viewSetting))
			{
				Status("Giá trị vượt phạm vi cho phép.");
				RefreshFields();
				return;
			}
			draft[weaponName] = viewSetting;
			dirty = true;
			ApplyCurrent();
			RefreshFields();
			Status("Đang xem thử • chưa lưu profile.");
		}
	}

	public void ResetCurrentWeapon()
	{
		if (defaults.ContainsKey(weaponName))
		{
			draft.Remove(weaponName);
			dirty = true;
			ApplyCurrent();
			RefreshFields();
			Status("Đã khôi phục mặc định vũ khí. Bấm Lưu để giữ.");
		}
	}

	public void RevertDraft()
	{
		LoadDraft(active);
		ApplyCurrent();
		RefreshFields();
		Status("Đã hoàn tác các thay đổi chưa lưu.");
	}

	private void LoadDraft(string name)
	{
		active = name;
		draft = new Dictionary<string, ViewSetting>(StringComparer.Ordinal);
		Profile profile = file.profiles.FirstOrDefault((Profile p) => p.name == name);
		if (profile != null)
		{
			foreach (ViewSetting weapon in profile.weapons)
			{
				if (Valid(weapon))
				{
					draft[weapon.weapon] = Copy(weapon);
				}
			}
		}
		dirty = false;
	}

	public bool SelectProfile(string name)
	{
		name = name ?? "";
		if (dirty)
		{
			Status("Lưu hoặc Hoàn tác trước khi đổi profile.");
			RefreshProfileOptions();
			return false;
		}
		if (name != "" && !file.profiles.Any((Profile p) => p.name == name))
		{
			return false;
		}
		LoadDraft(name);
		file.activeProfile = active;
		ApplyCurrent();
		RefreshProfileOptions();
		RefreshFields();
		if (File.Exists(ProfilePath))
		{
			WriteFile();
		}
		Status("Đã áp dụng " + ((active == "") ? "Mặc định project" : active) + ".");
		return true;
	}

	public bool SaveProfile(string name)
	{
		name = (name ?? "").Trim();
		if (name.Length == 0 || name.Length > 48 || name == "Mặc định project" || name.Any(char.IsControl))
		{
			Status("Tên profile cần 1–48 ký tự.");
			return false;
		}
		string json = JsonUtility.ToJson(file);
		Profile profile = file.profiles.FirstOrDefault((Profile p) => p.name.Equals(name, StringComparison.OrdinalIgnoreCase));
		if (profile == null)
		{
			profile = new Profile
			{
				name = name
			};
			file.profiles.Add(profile);
		}
		else
		{
			name = profile.name;
		}
		profile.weapons = draft.Values.Select(Copy).ToList();
		file.activeProfile = name;
		if (!WriteFile())
		{
			file = JsonUtility.FromJson<ProfileFile>(json);
			return false;
		}
		active = name;
		dirty = false;
		RefreshProfileOptions();
		Status("Đã lưu profile “" + name + "” • " + draft.Count + " súng tùy chỉnh.");
		return true;
	}

	private bool WriteFile()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
			string text = ProfilePath + ".tmp";
			File.WriteAllText(text, JsonUtility.ToJson(file, prettyPrint: true));
			if (File.Exists(ProfilePath))
			{
				File.Replace(text, ProfilePath, ProfilePath + ".bak");
			}
			else
			{
				File.Move(text, ProfilePath);
			}
			return true;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[CF Viewmodel] Cannot save profiles: " + ex.Message);
			Status("Không lưu được profile. Thay đổi vẫn đang giữ trong phiên này.");
			return false;
		}
	}

	public void ReloadProfiles()
	{
		file = new ProfileFile();
		try
		{
			if (File.Exists(ProfilePath))
			{
				ProfileFile profileFile = JsonUtility.FromJson<ProfileFile>(File.ReadAllText(ProfilePath));
				if (profileFile == null || profileFile.version != 1 || profileFile.profiles == null)
				{
					throw new InvalidDataException("Unsupported profile file");
				}
				file = profileFile;
				file.profiles = (from g in file.profiles.Where((Profile p) => p != null && !string.IsNullOrWhiteSpace(p.name)).GroupBy((Profile p) => p.name, StringComparer.OrdinalIgnoreCase)
					select g.First()).ToList();
				foreach (Profile profile in file.profiles)
				{
					profile.weapons = (from s in (profile.weapons ?? new List<ViewSetting>()).Where(Valid)
						group s by s.weapon into g
						select g.Last()).ToList();
				}
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[CF Viewmodel] Cannot read profiles: " + ex.Message);
			file = new ProfileFile();
			Status("Không đọc được profile. Đang dùng mặc định project.");
		}
		string text = (file.profiles.Any((Profile p) => p.name == file.activeProfile) ? file.activeProfile : "");
		LoadDraft(text);
		ApplyCurrent();
		RefreshProfileOptions();
		RefreshFields();
	}

	public void SetOpen(bool value)
	{
		if (!initialized || value == IsOpen || (value && PauseMenu.isPaused))
		{
			return;
		}
		CFNanoActor cFNanoActor = (controller ? controller.GetComponent<CFNanoActor>() : null);
		if (value && (bool)cFNanoActor && !cFNanoActor.Alive)
		{
			return;
		}
		if (value && (bool)cFNanoActor)
		{
			cFNanoActor.Mode.CloseWeaponMenus();
			if ((bool)cFNanoActor.HeroRuntime && cFNanoActor.HeroRuntime.ZoomLevel > 0)
			{
				cFNanoActor.HeroRuntime.CloseScope();
			}
			CheckWeapon();
		}
		if (value)
		{
			if (menu.IsOpen)
			{
				menu.Toggle(value: false);
			}
			hadControl = control.IsControllable;
			oldLock = Cursor.lockState;
			oldCursor = Cursor.visible;
			control.LoseControl();
			controller.aimBehaviour.Exit();
			InputManager inputManager = controller.GetComponent<PlayerDependencies>().InputManager;
			inputManager.Shooting = false;
			inputManager.Aiming = false;
			inputManager.Reloading = false;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		else
		{
			if ((bool)currentHands)
			{
				currentHands.EndTunerPreview();
			}
			CheckWeapon();
			if (hadControl && (bool)control)
			{
				control.CheckIfCanGrantControl();
			}
			if (!PauseMenu.isPaused)
			{
				Cursor.lockState = oldLock;
				Cursor.visible = oldCursor;
			}
		}
		IsOpen = value;
		IsAnyOpen = value;
		panel.SetActive(value);
		if (value)
		{
			CheckWeapon();
			RefreshFields();
		}
	}

	public bool TestShot()
	{
		if ((bool)currentHands)
		{
			return currentHands.TunerAction();
		}
		if (!current || !current.DrawComplete || controller.IsReloading || Time.time < nextTestShot || controller.Id.bulletsLeftInMagazine <= 0)
		{
			Status("Súng chưa sẵn sàng bắn.");
			return false;
		}
		nextTestShot = Time.time + Mathf.Max(0.05f, controller.Id.fireRate);
		controller.shootBehaviour.Shoot();
		return true;
	}

	private void ChangeValue(int index, float value)
	{
		if (syncing)
		{
			return;
		}
		ViewSetting currentView = GetCurrentView();
		if (currentView != null)
		{
			if (index == 0)
			{
				currentView.fov = value;
			}
			else
			{
				currentView.origin[index - 1] = value;
			}
			SetCurrentView(currentView.fov, currentView.origin);
		}
	}

	private void RefreshFields()
	{
		if (!initialized)
		{
			return;
		}
		syncing = true;
		ViewSetting currentView = GetCurrentView();
		weaponLabel.text = ((currentView == null) ? "Chọn vũ khí CF để chỉnh view" : ("VŨ KHÍ ĐANG CHỈNH · " + (currentHands ? currentHands.ViewLabel : weaponName)));
		if ((bool)currentHands && currentHands.actor.HeroProfile != null)
		{
			CFNanoActor actor = currentHands.actor;
			if (!nativeOptionsShown || optionsHero != actor.HeroIndex)
			{
				heroViews.Clear();
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				Add(heroProfile.hands, heroProfile.weapon ? heroProfile.weapon._name : "Vũ khí chính");
				if (heroProfile.kind == CFNanoHeroKind.Savior)
				{
					Add(heroProfile.hands, "FAL Custom · Phóng lựu", "launcher");
				}
				int num = 0;
				while (true)
				{
					int num2 = num;
					GameObject[] alternateHands = heroProfile.alternateHands;
					if (num2 >= ((alternateHands != null) ? alternateHands.Length : 0))
					{
						break;
					}
					Add(heroProfile.alternateHands[num], "Form " + (num + 2) + " · " + heroProfile.alternateHands[num].name.Replace("Hands_", ""));
					num++;
				}
				Add(heroProfile.skillHands, (heroProfile.kind == CFNanoHeroKind.MysticHero) ? "G · Lựu đạn băng" : "Vũ khí skill");
				Add(heroProfile.utilityHands, (heroProfile.kind == CFNanoHeroKind.MysticHero) ? "F · Nano Medical Gun" : "Vũ khí phụ");
				weaponDropdown.ClearOptions();
				weaponDropdown.AddOptions(heroViews.Select((HeroViewOption v) => v.label).ToList());
				nativeOptionsShown = true;
				optionsHero = actor.HeroIndex;
			}
			weaponDropdown.interactable = heroViews.Count > 1;
			int num3 = heroViews.FindIndex((HeroViewOption v) => currentHands.ViewKey == currentHands.ViewKeyFor(v.source, v.slot));
			if (num3 >= 0)
			{
				weaponDropdown.SetValueWithoutNotify(num3);
			}
		}
		else if ((bool)currentHands)
		{
			weaponDropdown.interactable = false;
			weaponDropdown.ClearOptions();
			weaponDropdown.AddOptions(new List<string> { currentHands.ViewLabel });
			nativeOptionsShown = true;
			optionsHero = -1;
		}
		else
		{
			weaponDropdown.interactable = true;
			if (nativeOptionsShown)
			{
				heroViews.Clear();
				optionsHero = -1;
				weaponDropdown.ClearOptions();
				weaponDropdown.AddOptions(weaponIndexes.Select((int i) => menu.catalog.entries[i].name).ToList());
				nativeOptionsShown = false;
			}
		}
		for (int num4 = 0; num4 < 4; num4++)
		{
			bool flag = currentView != null;
			Slider obj = sliders[num4];
			bool interactable = (fields[num4].interactable = flag);
			obj.interactable = interactable;
			float valueWithoutNotify = (flag ? ((num4 == 0) ? currentView.fov : currentView.origin[num4 - 1]) : 0f);
			sliders[num4].minValue = ((num4 == 0) ? 20f : (0f - OriginLimit(weaponName)));
			sliders[num4].maxValue = ((num4 == 0) ? 100f : OriginLimit(weaponName));
			sliders[num4].SetValueWithoutNotify(valueWithoutNotify);
			fields[num4].SetTextWithoutNotify(valueWithoutNotify.ToString((num4 == 0) ? "F2" : "F4", CultureInfo.InvariantCulture));
		}
		int num5 = (currentHands ? (-1) : Array.FindIndex(weaponIndexes, (int i) => menu.catalog.entries[i].name == weaponName));
		if (num5 >= 0)
		{
			weaponDropdown.SetValueWithoutNotify(num5);
		}
		syncing = false;
		void Add(GameObject source, string label, string slot = "")
		{
			if ((bool)source)
			{
				heroViews.Add(new HeroViewOption
				{
					source = source,
					label = label,
					slot = slot
				});
			}
		}
	}

	public bool SelectHeroWeapon(int index)
	{
		if (!currentHands || index < 0 || index >= heroViews.Count)
		{
			return false;
		}
		HeroViewOption heroViewOption = heroViews[index];
		currentHands.BeginTunerPreview(heroViewOption.source, heroViewOption.label, heroViewOption.slot);
		handInstance = null;
		CheckWeapon();
		Status("Đang chỉnh " + heroViewOption.label + ". Đóng F6 để về vũ khí đang trang bị.");
		Debug.Log("[CF F6] Hero view " + weaponName);
		return true;
	}

	private void RefreshProfileOptions()
	{
		if ((bool)profileDropdown)
		{
			syncing = true;
			profileDropdown.ClearOptions();
			profileDropdown.AddOptions(new string[1] { "Mặc định project" }.Concat(file.profiles.Select((Profile p) => p.name)).ToList());
			int num = file.profiles.FindIndex((Profile p) => p.name == active);
			profileDropdown.SetValueWithoutNotify(num + 1);
			profileName.SetTextWithoutNotify((active == "") ? "CF Cá nhân" : active);
			syncing = false;
		}
	}

	private void Status(string text)
	{
		if ((bool)statusLabel)
		{
			statusLabel.text = text;
		}
	}

	private static void Rect(RectTransform r, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
	{
		r.anchorMin = min;
		r.anchorMax = max;
		r.pivot = new Vector2(0.5f, 0.5f);
		r.anchoredPosition = pos;
		r.sizeDelta = size;
	}

	private GameObject Row(Transform parent, string name, float height)
	{
		GameObject obj = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.GetComponent<LayoutElement>().preferredHeight = height;
		return obj;
	}

	private Text Label(Transform parent, string name, string value, int size)
	{
		GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
		obj.transform.SetParent(parent, worldPositionStays: false);
		Text component = obj.GetComponent<Text>();
		component.font = font;
		component.fontSize = size;
		component.color = new Color(0.88f, 0.93f, 1f);
		component.text = value;
		component.alignment = TextAnchor.MiddleLeft;
		component.raycastTarget = false;
		Rect(component.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		CFL10n.Bind(component);
		return component;
	}

	private void Style(GameObject go)
	{
		Text[] componentsInChildren = go.GetComponentsInChildren<Text>(includeInactive: true);
		foreach (Text obj in componentsInChildren)
		{
			obj.font = font;
			obj.fontSize = 15;
			obj.color = new Color(0.08f, 0.12f, 0.18f);
		}
		ScrollRect[] componentsInChildren2 = go.GetComponentsInChildren<ScrollRect>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].scrollSensitivity = 25f;
		}
	}

	private Dropdown Dropdown(Transform parent, string name)
	{
		GameObject gameObject = DefaultControls.CreateDropdown(default(DefaultControls.Resources));
		gameObject.name = name;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		Style(gameObject);
		return gameObject.GetComponent<Dropdown>();
	}

	private InputField Input(Transform parent, string name)
	{
		GameObject gameObject = DefaultControls.CreateInputField(default(DefaultControls.Resources));
		gameObject.name = name;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		Style(gameObject);
		Text[] componentsInChildren = gameObject.GetComponentsInChildren<Text>(includeInactive: true);
		foreach (Text obj in componentsInChildren)
		{
			obj.rectTransform.offsetMin = new Vector2(8f, 1f);
			obj.rectTransform.offsetMax = new Vector2(-8f, -1f);
		}
		InputField component = gameObject.GetComponent<InputField>();
		component.characterLimit = 48;
		return component;
	}

	private void Button(Transform parent, string label, float anchor, UnityAction action)
	{
		GameObject gameObject = DefaultControls.CreateButton(default(DefaultControls.Resources));
		gameObject.name = label;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		Style(gameObject);
		Rect((RectTransform)gameObject.transform, new Vector2(anchor, 0.5f), new Vector2(anchor, 0.5f), Vector2.zero, new Vector2(198f, 34f));
		gameObject.GetComponent<Image>().color = new Color(0.15f, 0.34f, 0.47f);
		Text componentInChildren = gameObject.GetComponentInChildren<Text>();
		componentInChildren.text = label;
		componentInChildren.color = Color.white;
		gameObject.GetComponent<Button>().onClick.AddListener(action);
	}

	private void BuildUI()
	{
		canvasObject = new GameObject("CF Viewmodel Tuner UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		canvasObject.transform.SetParent(base.transform, worldPositionStays: false);
		canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
		canvasObject.GetComponent<Canvas>().sortingOrder = 150;
		CanvasScaler component = canvasObject.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component.referenceResolution = new Vector2(1280f, 720f);
		component.matchWidthOrHeight = 0.5f;
		panel = new GameObject("ViewmodelPanel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
		panel.transform.SetParent(canvasObject.transform, worldPositionStays: false);
		Rect((RectTransform)panel.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(238f, 0f), new Vector2(452f, 700f));
		panel.GetComponent<Image>().color = new Color(0.035f, 0.065f, 0.1f, 0.97f);
		VerticalLayoutGroup component2 = panel.GetComponent<VerticalLayoutGroup>();
		component2.padding = new RectOffset(18, 18, 16, 16);
		component2.spacing = 4f;
		component2.childControlWidth = true;
		component2.childControlHeight = true;
		component2.childForceExpandHeight = false;
		component2.childForceExpandWidth = true;
		Label(Row(panel.transform, "Title", 32f).transform, "Text", "VIEWMODEL · F6", 25).color = new Color(0.45f, 0.87f, 1f);
		Label(Row(panel.transform, "Intro", 18f).transform, "Text", "Lưu riêng từng vũ khí • F8: đổi Hero", 14);
		Label(Row(panel.transform, "ProfileLabel", 18f).transform, "Text", "PROFILE  |  Nhập tên mới để lưu bản riêng", 13);
		GameObject gameObject = Row(panel.transform, "ProfileRow", 32f);
		profileDropdown = Dropdown(gameObject.transform, "ProfileDropdown");
		Rect((RectTransform)profileDropdown.transform, new Vector2(0.245f, 0.5f), new Vector2(0.245f, 0.5f), Vector2.zero, new Vector2(198f, 32f));
		profileName = Input(gameObject.transform, "ProfileName");
		Rect((RectTransform)profileName.transform, new Vector2(0.755f, 0.5f), new Vector2(0.755f, 0.5f), Vector2.zero, new Vector2(198f, 32f));
		profileDropdown.onValueChanged.AddListener(delegate(int i)
		{
			if (!syncing)
			{
				SelectProfile((i == 0) ? "" : file.profiles[i - 1].name);
			}
		});
		weaponLabel = Label(Row(panel.transform, "WeaponLabel", 36f).transform, "Text", "VŨ KHÍ ĐANG CHỈNH", 13);
		weaponDropdown = Dropdown(Row(panel.transform, "WeaponDropdownRow", 32f).transform, "WeaponDropdown");
		Rect((RectTransform)weaponDropdown.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
		weaponDropdown.ClearOptions();
		weaponDropdown.AddOptions(weaponIndexes.Select((int i) => menu.catalog.entries[i].name).ToList());
		weaponDropdown.onValueChanged.AddListener(delegate(int i)
		{
			if (!syncing)
			{
				if ((bool)currentHands && currentHands.actor.HeroProfile != null)
				{
					SelectHeroWeapon(i);
				}
				else if (!currentHands && i >= 0 && i < weaponIndexes.Length)
				{
					menu.EquipEntry(weaponIndexes[i]);
				}
			}
		});
		string[] array = new string[4] { "FOV viewmodel (độ)", "Origin X · trái / phải (m)", "Origin Y · lên / xuống (m)", "Origin Z · gần / xa (m)" };
		for (int num = 0; num < 4; num++)
		{
			int index = num;
			GameObject gameObject2 = Row(panel.transform, "Field" + num, 54f);
			Rect(Label(gameObject2.transform, "Label", array[num], 14).rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -12f), new Vector2(-120f, 24f));
			fields[num] = Input(gameObject2.transform, "Value" + num);
			Rect((RectTransform)fields[num].transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -12f), new Vector2(112f, 24f));
			fields[num].onEndEdit.AddListener(delegate(string text)
			{
				if (!syncing)
				{
					if (float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
					{
						ChangeValue(index, result);
					}
					else
					{
						RefreshFields();
					}
				}
			});
			GameObject gameObject3 = DefaultControls.CreateSlider(default(DefaultControls.Resources));
			gameObject3.name = "Slider" + num;
			gameObject3.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			Style(gameObject3);
			Rect((RectTransform)gameObject3.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 11f), new Vector2(-80f, 20f));
			sliders[num] = gameObject3.GetComponent<Slider>();
			sliders[num].minValue = ((num == 0) ? 20f : (-0.3f));
			sliders[num].maxValue = ((num == 0) ? 100f : 0.3f);
			sliders[num].onValueChanged.AddListener(delegate(float v)
			{
				ChangeValue(index, v);
			});
			int[] array2 = new int[2] { -1, 1 };
			foreach (int num3 in array2)
			{
				int direction = num3;
				GameObject gameObject4 = DefaultControls.CreateButton(default(DefaultControls.Resources));
				gameObject4.name = ((num3 < 0) ? "Minus" : "Plus");
				gameObject4.transform.SetParent(gameObject2.transform, worldPositionStays: false);
				Style(gameObject4);
				gameObject4.GetComponentInChildren<Text>().text = ((num3 < 0) ? "−" : "+");
				Rect((RectTransform)gameObject4.transform, new Vector2((num3 >= 0) ? 1 : 0, 0f), new Vector2((num3 >= 0) ? 1 : 0, 0f), new Vector2((num3 < 0) ? 14 : (-14), 11f), new Vector2(28f, 22f));
				gameObject4.GetComponent<Button>().onClick.AddListener(delegate
				{
					ViewSetting currentView = GetCurrentView();
					if (currentView != null)
					{
						float num4 = ((index == 0) ? currentView.fov : currentView.origin[index - 1]);
						ChangeValue(index, Mathf.Clamp(num4 + (float)direction * ((index == 0) ? 1f : 0.001f), (index == 0) ? 20f : (0f - OriginLimit(weaponName)), (index == 0) ? 100f : OriginLimit(weaponName)));
					}
				});
			}
		}
		GameObject gameObject5 = Row(panel.transform, "Actions", 34f);
		Button(gameObject5.transform, "Lưu profile", 0.245f, delegate
		{
			SaveProfile(profileName.text);
		});
		Button(gameObject5.transform, "Bắn thử", 0.755f, delegate
		{
			TestShot();
		});
		GameObject gameObject6 = Row(panel.transform, "Reset", 34f);
		Button(gameObject6.transform, "Mặc định súng", 0.245f, ResetCurrentWeapon);
		Button(gameObject6.transform, "Hoàn tác profile", 0.755f, RevertDraft);
		statusLabel = Label(Row(panel.transform, "Status", 38f).transform, "Text", "FOV chỉ đổi camera súng. Origin tính bằng mét.", 13);
		statusLabel.color = new Color(0.95f, 0.78f, 0.4f);
		statusLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
		GameObject gameObject7 = Row(panel.transform, "Footer", 28f);
		Label(gameObject7.transform, "Hint", "F6: đóng / mở  •  ± origin: 1 mm", 13);
		GameObject gameObject8 = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
		gameObject8.transform.SetParent(gameObject7.transform, worldPositionStays: false);
		Rect((RectTransform)gameObject8.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-35f, 0f), new Vector2(70f, 28f));
		gameObject8.GetComponent<Image>().color = new Color(0.15f, 0.34f, 0.47f);
		Label(gameObject8.transform, "Label", "Đóng", 14).alignment = TextAnchor.MiddleCenter;
		gameObject8.GetComponent<Button>().onClick.AddListener(delegate
		{
			SetOpen(value: false);
		});
		panel.SetActive(value: false);
	}

	private void OnDestroy()
	{
		if (toggleAction != null)
		{
			toggleAction.performed -= OnToggle;
			toggleAction.Dispose();
		}
		if (IsOpen)
		{
			if ((bool)control && hadControl)
			{
				control.CheckIfCanGrantControl();
			}
			if (!PauseMenu.isPaused)
			{
				Cursor.lockState = oldLock;
				Cursor.visible = oldCursor;
			}
		}
		IsAnyOpen = false;
		if ((bool)canvasObject)
		{
			UnityEngine.Object.Destroy(canvasObject);
		}
	}
}
