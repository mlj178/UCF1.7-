using System;
using CFBots;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

[DefaultExecutionOrder(1100)]
public class CFScopedView : MonoBehaviour
{
	public float[] zoomScales = new float[2] { 3.5f, 17f };

	public bool closeZoomWhenShoot = true;

	public const float CFDefaultFOV = 67.51225f;

	private WeaponController controller;

	private PlayerDependencies dependencies;

	private InputManager input;

	private CFEngineWeaponBridge bridge;

	private CFNativeWeaponPlayer native;

	private CFMuzzleFlash muzzle;

	private Renderer[] renderers;

	private bool[] visibleBefore;

	private bool muzzleBefore;

	private bool visualScoped;

	private bool hooked;

	private bool closeAfterShot;

	private Crosshair crosshair;

	private GameObject overlay;

	private RectTransform maskRect;

	private RectTransform reticle;

	private RectTransform[] sides = new RectTransform[2];

	private CameraFOVManager fov;

	private int width;

	private int height;

	public int ZoomLevel { get; private set; }

	public float TargetFOV
	{
		get
		{
			if (ZoomLevel <= 0)
			{
				return dependencies.PlayerMovementState.NormalFOV;
			}
			return 67.51225f / zoomScales[ZoomLevel - 1];
		}
	}

	public float MouseSensitivityScale
	{
		get
		{
			if (ZoomLevel > 1)
			{
				return Mathf.Tan(TargetFOV * (MathF.PI / 180f) * 0.5f) / Mathf.Tan(67.51225f / zoomScales[0] * (MathF.PI / 180f) * 0.5f);
			}
			return 1f;
		}
	}

	public bool ScopeVisible
	{
		get
		{
			if ((bool)overlay)
			{
				return overlay.activeInHierarchy;
			}
			return false;
		}
	}

	public float ReticleDiameter
	{
		get
		{
			if (!reticle)
			{
				return 0f;
			}
			return reticle.sizeDelta.x;
		}
	}

	private bool Equipped
	{
		get
		{
			if ((bool)controller && (bool)controller.Id)
			{
				return controller.Id.gameObject == base.gameObject;
			}
			return false;
		}
	}

	private void Start()
	{
		controller = CFArsenalUtility.Owner(base.transform);
		if ((bool)controller)
		{
			dependencies = controller.GetComponent<PlayerDependencies>();
			input = dependencies.InputManager;
			bridge = GetComponent<CFEngineWeaponBridge>();
			native = GetComponentInChildren<CFNativeWeaponPlayer>();
			renderers = native.GetComponentsInChildren<Renderer>();
			visibleBefore = new bool[renderers.Length];
			muzzle = native.GetComponent<CFMuzzleFlash>();
			crosshair = dependencies.Crosshair;
			fov = controller.MainCamera.GetComponent<CameraFOVManager>();
			BuildHUD();
			Hook();
		}
	}

	private void OnEnable()
	{
		if ((bool)controller)
		{
			Hook();
		}
	}

	private void Hook()
	{
		if (!hooked)
		{
			hooked = true;
			input.AimInputOverride = HandleAimInput;
			controller.Events.OnAimStop.AddListener(Close);
			controller.Events.OnStartReload.AddListener(Close);
			controller.Events.OnSwitchingWeapon.AddListener(Close);
			controller.Events.OnShootHitscanProjectile.AddListener(OnShot);
			dependencies.GetComponent<PlayerStats>().AddOnDieListener(Close);
		}
	}

	private void Unhook()
	{
		if (hooked)
		{
			hooked = false;
			if ((bool)input && input.AimInputOverride == new Func<bool, bool>(HandleAimInput))
			{
				input.AimInputOverride = null;
			}
			if ((bool)controller)
			{
				controller.Events.OnAimStop.RemoveListener(Close);
				controller.Events.OnStartReload.RemoveListener(Close);
				controller.Events.OnSwitchingWeapon.RemoveListener(Close);
				controller.Events.OnShootHitscanProjectile.RemoveListener(OnShot);
				dependencies.GetComponent<PlayerStats>().RemoveOnDieListener(Close);
			}
		}
	}

	private bool CanAim()
	{
		if (Equipped && controller.Weapon.allowAim && !controller.IsReloading && (!bridge || bridge.DrawComplete) && !dependencies.GetComponent<PlayerStats>().IsDead && dependencies.GetComponent<PlayerControl>().IsControllable && dependencies.GetComponent<PlayerControl>().ActionsControllable && !PauseMenu.isPaused && !CFBotMatch.IsAnyMenuOpen)
		{
			return !CFViewmodelTuner.IsAnyOpen;
		}
		return false;
	}

	private bool HandleAimInput(bool pressed)
	{
		if (!Equipped)
		{
			return false;
		}
		if (pressed)
		{
			AdvanceZoom();
		}
		return true;
	}

	public bool AdvanceZoom()
	{
		if (!CanAim())
		{
			return false;
		}
		if (ZoomLevel >= zoomScales.Length)
		{
			Close();
			return true;
		}
		ZoomLevel++;
		input.Aiming = true;
		controller.aimBehaviour.Tick();
		Snap(TargetFOV);
		SetVisuals(show: true);
		return true;
	}

	public void Close()
	{
		bool num = ZoomLevel > 0 || visualScoped;
		ZoomLevel = 0;
		closeAfterShot = false;
		if (num && (bool)controller)
		{
			input.Aiming = false;
			controller.aimBehaviour.Exit();
			Snap(dependencies.PlayerMovementState.NormalFOV);
		}
		SetVisuals(show: false);
	}

	private void Snap(float value)
	{
		if ((bool)fov)
		{
			fov.SetImmediate(value);
		}
		else if ((bool)controller && (bool)controller.MainCamera)
		{
			controller.MainCamera.fieldOfView = value;
		}
	}

	private void OnShot()
	{
		if (Equipped && ZoomLevel > 0 && closeZoomWhenShoot)
		{
			closeAfterShot = true;
		}
	}

	private void LateUpdate()
	{
		if ((bool)controller && (bool)overlay)
		{
			if (width != Screen.width || height != Screen.height)
			{
				Resize();
			}
			if (ZoomLevel > 0 && (!CanAim() || !controller.IsAiming || closeAfterShot))
			{
				Close();
			}
			SetVisuals(Equipped && ZoomLevel > 0 && controller.IsAiming);
		}
	}

	private void SetVisuals(bool show)
	{
		if ((bool)overlay)
		{
			overlay.SetActive(show);
		}
		if (show && !visualScoped)
		{
			for (int i = 0; i < renderers.Length; i++)
			{
				if ((bool)renderers[i])
				{
					visibleBefore[i] = renderers[i].enabled;
				}
			}
			if ((bool)muzzle)
			{
				muzzleBefore = muzzle.enabled;
			}
		}
		if (renderers != null)
		{
			for (int j = 0; j < renderers.Length; j++)
			{
				if ((bool)renderers[j] && renderers[j].name != "CF source muzzle sprite")
				{
					if (show)
					{
						renderers[j].enabled = false;
					}
					else if (visualScoped)
					{
						renderers[j].enabled = visibleBefore[j];
					}
				}
			}
		}
		if ((bool)muzzle)
		{
			if (show)
			{
				muzzle.enabled = false;
			}
			else if (visualScoped)
			{
				muzzle.enabled = muzzleBefore;
			}
		}
		if ((bool)crosshair && show != visualScoped)
		{
			crosshair.SetVisibility(!show);
		}
		visualScoped = show;
	}

	private void BuildHUD()
	{
		overlay = new GameObject("CF Sniper Scope", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
		Canvas component = overlay.GetComponent<Canvas>();
		component.renderMode = RenderMode.ScreenSpaceOverlay;
		component.sortingOrder = -10;
		component.pixelPerfect = true;
		overlay.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		Image component2 = new GameObject("0_UI_TARGET", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		component2.transform.SetParent(overlay.transform, worldPositionStays: false);
		component2.sprite = Resources.Load<Sprite>("CFNativeScope/3352_0_UI_TARGET");
		component2.raycastTarget = false;
		maskRect = component2.rectTransform;
		RectTransform rectTransform = maskRect;
		RectTransform rectTransform2 = maskRect;
		Vector2 vector = (maskRect.pivot = new Vector2(0.5f, 0.5f));
		Vector2 anchorMin = (rectTransform2.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		for (int i = 0; i < 2; i++)
		{
			Image component3 = new GameObject("Black side", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			component3.transform.SetParent(overlay.transform, worldPositionStays: false);
			component3.color = Color.black;
			component3.raycastTarget = false;
			RectTransform rectTransform3 = component3.rectTransform;
			sides[i] = rectTransform3;
			rectTransform3.anchorMin = new Vector2(i, 0f);
			rectTransform3.anchorMax = new Vector2(i, 1f);
			rectTransform3.pivot = new Vector2(i, 0.5f);
			rectTransform3.anchoredPosition = Vector2.zero;
		}
		GameObject original = Resources.Load<GameObject>("CFNativeScope/CF_NativeSniperCross");
		reticle = (RectTransform)UnityEngine.Object.Instantiate(original, overlay.transform, worldPositionStays: false).transform;
		reticle.name = "SniperCross";
		Resize();
		overlay.SetActive(value: false);
	}

	private void Resize()
	{
		width = Screen.width;
		height = Screen.height;
		float num = (float)height * 0.95f;
		reticle.sizeDelta = Vector2.one * num;
		float num2 = num * 2.3378994f;
		maskRect.sizeDelta = Vector2.one * num2;
		RectTransform[] array = sides;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].sizeDelta = new Vector2(Mathf.Max(0f, ((float)width - num2) * 0.5f + 2f), 0f);
		}
	}

	private void OnDisable()
	{
		Close();
		Unhook();
	}

	private void OnDestroy()
	{
		if ((bool)overlay)
		{
			UnityEngine.Object.Destroy(overlay);
		}
	}
}
