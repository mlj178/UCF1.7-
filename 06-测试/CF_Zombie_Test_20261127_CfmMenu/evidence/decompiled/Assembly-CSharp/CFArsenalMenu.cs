using System.Linq;
using CFBots;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

public class CFArsenalMenu : MonoBehaviour
{
	public CFArsenalCatalog catalog;

	public WeaponController controller;

	private static CFArsenalMenu instance;

	private GameObject panel;

	private GameObject buttonRoot;

	private Text statusText;

	private Image flashImage;

	private CFMatchFlow matchFlow;

	private PlayerControl control;

	private bool open;

	private bool hadControl;

	private CursorLockMode previousLock;

	private bool previousCursor;

	private float statusUntil;

	private float flashAlpha;

	private string message;

	private Font font;

	public bool IsOpen => open;

	private void Start()
	{
		matchFlow = Object.FindAnyObjectByType<CFMatchFlow>();
		instance = this;
		if (!controller)
		{
			controller = Object.FindAnyObjectByType<WeaponController>();
		}
		control = controller.GetComponent<PlayerControl>();
		font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		GameObject gameObject = new GameObject("CF Arsenal UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		Canvas component = gameObject.GetComponent<Canvas>();
		component.renderMode = RenderMode.ScreenSpaceOverlay;
		component.sortingOrder = 100;
		CanvasScaler component2 = gameObject.GetComponent<CanvasScaler>();
		component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component2.referenceResolution = new Vector2(1280f, 720f);
		component2.matchWidthOrHeight = 0.5f;
		statusText = Text("Status", gameObject.transform, "", 19);
		Rect(statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(950f, 32f));
		panel = new GameObject("Arsenal Panel", typeof(RectTransform), typeof(Image));
		panel.transform.SetParent(gameObject.transform, worldPositionStays: false);
		Rect((RectTransform)panel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 640f));
		panel.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.065f, 0.98f);
		Rect(Text("Title", panel.transform, "KHO VŨ KHÍ CF", 27).rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 45f));
		string[] array = new string[8] { "Rifle", "Sniper", "SMG", "Shotgun", "Machine gun", "Pistol", "Melee", "Equipment" };
		string[] array2 = new string[8] { "Súng trường", "Bắn tỉa", "Tiểu liên", "Shotgun", "Súng máy", "Súng ngắn", "Cận chiến", "Trang bị" };
		for (int i = 0; i < array.Length; i++)
		{
			string group = array[i];
			Rect((RectTransform)Button(panel.transform, array2[i], delegate
			{
				ShowCategory(group);
			}).transform, new Vector2(0.5f, 1f), new Vector2(-455 + i * 130, -104f), new Vector2(122f, 42f));
		}
		buttonRoot = new GameObject("Weapons", typeof(RectTransform));
		buttonRoot.transform.SetParent(panel.transform, worldPositionStays: false);
		Rect((RectTransform)buttonRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(1040f, 410f));
		Rect((RectTransform)Button(panel.transform, "Đóng / B", delegate
		{
			Toggle(value: false);
		}).transform, new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(180f, 38f));
		Rect(Text("Footer", panel.transform, "1: Chính • 2: Lục • 3: Dao • 4: Bom • Q: Vũ khí trước. Chọn súng thay đúng slot cùng loại.", 15).rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(700f, 24f));
		flashImage = new GameObject("Flashbang", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		flashImage.transform.SetParent(gameObject.transform, worldPositionStays: false);
		flashImage.rectTransform.anchorMin = Vector2.zero;
		flashImage.rectTransform.anchorMax = Vector2.one;
		RectTransform rectTransform = flashImage.rectTransform;
		Vector2 offsetMin = (flashImage.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		flashImage.raycastTarget = false;
		flashImage.color = Color.clear;
		ShowCategory("Rifle");
		panel.SetActive(value: false);
		CFViewmodelTuner cFViewmodelTuner = GetComponent<CFViewmodelTuner>();
		if (!cFViewmodelTuner)
		{
			cFViewmodelTuner = base.gameObject.AddComponent<CFViewmodelTuner>();
		}
		cFViewmodelTuner.Initialize(this);
	}

	private static void Rect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
	{
		Vector2 anchorMin = (rect.anchorMax = anchor);
		rect.anchorMin = anchorMin;
		rect.anchoredPosition = position;
		rect.sizeDelta = size;
	}

	private Text Text(string name, Transform parent, string value, int size)
	{
		Text component = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
		component.transform.SetParent(parent, worldPositionStays: false);
		component.font = font;
		component.text = value;
		component.fontSize = size;
		component.alignment = TextAnchor.MiddleCenter;
		component.color = Color.white;
		component.raycastTarget = false;
		CFL10n.Bind(component);
		return component;
	}

	private Button Button(Transform parent, string label, UnityAction action)
	{
		GameObject gameObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.GetComponent<Image>().color = new Color(0.13f, 0.21f, 0.27f, 1f);
		Button component = gameObject.GetComponent<Button>();
		component.onClick.AddListener(action);
		Text text = Text("Label", gameObject.transform, label, 18);
		text.rectTransform.anchorMin = Vector2.zero;
		text.rectTransform.anchorMax = Vector2.one;
		RectTransform rectTransform = text.rectTransform;
		Vector2 offsetMin = (text.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		return component;
	}

	private void ShowCategory(string category)
	{
		foreach (Transform item in buttonRoot.transform)
		{
			Object.Destroy(item.gameObject);
		}
		int[] array = (from i in Enumerable.Range(0, catalog.entries.Length)
			where catalog.entries[i].category == category
			select i).ToArray();
		for (int num = 0; num < array.Length; num++)
		{
			int index = array[num];
			CFArsenalCatalog.Entry entry = catalog.entries[index];
			Rect((RectTransform)Button(buttonRoot.transform, entry.name, delegate
			{
				EquipEntry(index);
			}).transform, new Vector2(0.5f, 1f), new Vector2((num % 2 == 0) ? (-260) : 260, -30 - num / 2 * 53), new Vector2(495f, 45f));
		}
	}

	private void Update()
	{
		if ((!CFNanoMode.Active || CFNanoMode.Active.Phase == CFNanoPhase.Countdown) && !controller.GetComponent<PlayerStats>().IsDead && ((bool)CFNanoMode.Active || !matchFlow || matchFlow.Running) && !CFViewmodelTuner.IsAnyOpen && !CFBotMatch.IsAnyMenuOpen && Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame && !PauseMenu.isPaused)
		{
			Toggle(!open);
		}
		if ((bool)statusText)
		{
			statusText.text = ((Time.time < statusUntil) ? message : "");
		}
		flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.deltaTime * 0.35f);
		if ((bool)flashImage)
		{
			flashImage.color = new Color(1f, 1f, 1f, flashAlpha);
		}
	}

	public void Toggle(bool value)
	{
		if (value == open)
		{
			return;
		}
		CFNanoActor cFNanoActor = (controller ? controller.GetComponent<CFNanoActor>() : null);
		if (value && (bool)cFNanoActor && (cFNanoActor.WeaponsLocked || cFNanoActor.Mode.Phase != CFNanoPhase.Countdown))
		{
			return;
		}
		open = value;
		panel.SetActive(open);
		if (open)
		{
			hadControl = control.IsControllable;
			previousLock = Cursor.lockState;
			previousCursor = Cursor.visible;
			control.LoseControl();
			controller.GetComponent<PlayerDependencies>().InputManager.Shooting = false;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		else
		{
			if (hadControl)
			{
				control.CheckIfCanGrantControl();
			}
			Cursor.lockState = previousLock;
			Cursor.visible = previousCursor;
		}
	}

	public void EquipEntry(int index)
	{
		CFNanoActor cFNanoActor = (controller ? controller.GetComponent<CFNanoActor>() : null);
		if ((!cFNanoActor || !cFNanoActor.WeaponsLocked) && index >= 0 && index < catalog.entries.Length)
		{
			CFArsenalCatalog.Entry entry = catalog.entries[index];
			controller.reloadBehaviour.StopReload();
			controller.aimBehaviour.Exit();
			controller.GetComponent<PlayerDependencies>().InputManager.Aiming = false;
			controller.weaponInventoryBehaviour.SwapWeapons(entry.weapon, entry.weapon.magazineSize, entry.weapon.totalMagazines * entry.weapon.magazineSize, null);
			if (open)
			{
				Toggle(value: false);
			}
		}
	}

	public static void Status(string value, float duration)
	{
		if ((bool)instance)
		{
			instance.message = value;
			instance.statusUntil = Time.time + duration;
		}
	}

	public static void Flash(float strength)
	{
		if ((bool)instance)
		{
			instance.flashAlpha = Mathf.Max(instance.flashAlpha, strength);
		}
	}

	private void OnDestroy()
	{
		if (open && (bool)control && hadControl)
		{
			control.CheckIfCanGrantControl();
		}
		if (instance == this)
		{
			instance = null;
		}
	}
}
