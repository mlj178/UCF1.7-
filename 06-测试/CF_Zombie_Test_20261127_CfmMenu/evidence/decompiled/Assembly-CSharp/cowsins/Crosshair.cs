using System;
using CFBots;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace cowsins;

public class Crosshair : MonoBehaviour, IHUDModule
{
	[Serializable]
	public class CrosshairEvents
	{
		public UnityEvent OnEnemySpotted;

		public UnityEvent OnVisibilityChanged;

		public UnityEvent OnCrosshairResized;

		public UnityEvent OnCrosshairReset;
	}

	private PlayerDependencies playerDependencies;

	[Title("Settings", true, 0f)]
	[Tooltip("Parent transform for the crosshair UI. If null, a Canvas will be created dynamically.")]
	[SerializeField]
	private Transform crosshairParent;

	[SerializeField]
	[Tooltip("If true, the crosshair will resize to the default spread even if shooting.")]
	private bool resizeToDefaultIfShooting;

	[SerializeField]
	[Tooltip("If enabled, the crosshair will not be displayed when the game is paused.")]
	private bool hideCrosshairOnPaused;

	[SerializeField]
	[Tooltip("If enabled, the crosshair will not be displayed when the player is inspecting.")]
	private bool hideCrosshairOnInspecting;

	[Title("Dimensions", true, 0f)]
	[Tooltip(" How much space it takes from your screen")]
	[SerializeField]
	private float size = 10f;

	[Tooltip(" Thickness of the crosshair  ")]
	[SerializeField]
	private float width = 2f;

	[Tooltip(" Original spread you want to start with ")]
	[SerializeField]
	private float defaultSpread = 10f;

	[Title("Spread Settings", true, 0f)]
	[SerializeField]
	private bool resizeCrosshair;

	[SerializeField]
	private float walkSpread;

	[SerializeField]
	private float runSpread;

	[SerializeField]
	private float crouchSpread;

	[SerializeField]
	private float jumpSpread;

	[SerializeField]
	[Tooltip("Do not draw the crosshair when aiming a weapon")]
	private bool removeCrosshairOnAiming;

	[Title("Color Settings", true, 0f)]
	[Tooltip(" Crosshair Color ")]
	[SerializeField]
	private Color defaultColor;

	[Tooltip(" Color of the crosshair whenever you aim at an enemy ")]
	[SerializeField]
	private Color enemySpottedColor;

	[SerializeField]
	private float enemySpottedWidth;

	[Title("Speed", true, 0f)]
	[SerializeField]
	private float resizeSpeed = 3f;

	[Title("Outline Settings", true, 0f)]
	[SerializeField]
	private bool useOutline = true;

	[SerializeField]
	private Color outlineColor = new Color(0f, 0f, 0f, 0.5f);

	[SerializeField]
	private Vector2 outlineDistance = new Vector2(1f, -1f);

	[SerializeField]
	[Title("Events", true, 0f, upMargin = 10f)]
	private CrosshairEvents crosshairEvents;

	private IPlayerStatsProvider playerStatsProvider;

	private IPlayerMovementStateProvider playerProvider;

	private IWeaponReferenceProvider weaponController;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponEventsProvider weaponEvents;

	private IInteractManagerProvider interactManager;

	private CrosshairShape crosshairShape;

	private bool isVisible = true;

	private float spread;

	private float originalWidth;

	private Color color = Color.grey;

	private Transform crosshairContainer;

	private Image centerImage;

	private Image topImage;

	private Image downImage;

	private Image leftImage;

	private Image rightImage;

	private Image topLeftBracket1;

	private Image topLeftBracket2;

	private Image topRightBracket1;

	private Image topRightBracket2;

	private Image bottomLeftBracket1;

	private Image bottomLeftBracket2;

	private Image bottomRightBracket1;

	private Image bottomRightBracket2;

	private WeaponIdentification cfWeaponId;

	private CFRecoil cfRecoil;

	private Canvas crosshairCanvas;

	private float cfShotPulsePixels;

	private float heroShotPulsePixels;

	public float HeroShotPulsePixels => heroShotPulsePixels;

	public bool IsVisible => isVisible;

	public void NotifyHeroShot()
	{
		heroShotPulsePixels = Mathf.Min(24f, heroShotPulsePixels + 12f);
		crosshairEvents.OnCrosshairResized?.Invoke();
	}

	private void Awake()
	{
		ResetCrosshair();
		crosshairShape = GetComponent<CrosshairShape>();
		CreateCrosshairUI();
		crosshairCanvas = crosshairContainer.GetComponentInParent<Canvas>();
	}

	private void CreateCrosshairUI()
	{
		Transform transform = crosshairParent;
		if (transform == null)
		{
			GameObject obj = new GameObject("Crosshair Canvas");
			obj.transform.SetParent(base.transform);
			obj.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
			obj.AddComponent<CanvasScaler>();
			transform = obj.transform;
		}
		GameObject gameObject = new GameObject("Crosshair Elements");
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		crosshairContainer = gameObject.transform;
		centerImage = CreateImage("Center");
		topImage = CreateImage("Top");
		downImage = CreateImage("Down");
		leftImage = CreateImage("Left");
		rightImage = CreateImage("Right");
		topLeftBracket1 = CreateImage("TopLeftBracket1");
		topLeftBracket2 = CreateImage("TopLeftBracket2");
		topRightBracket1 = CreateImage("TopRightBracket1");
		topRightBracket2 = CreateImage("TopRightBracket2");
		bottomLeftBracket1 = CreateImage("BottomLeftBracket1");
		bottomLeftBracket2 = CreateImage("BottomLeftBracket2");
		bottomRightBracket1 = CreateImage("BottomRightBracket1");
		bottomRightBracket2 = CreateImage("BottomRightBracket2");
	}

	private Image CreateImage(string name)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(crosshairContainer, worldPositionStays: false);
		Image image = gameObject.AddComponent<Image>();
		image.color = color;
		if (useOutline)
		{
			Outline outline = gameObject.AddComponent<Outline>();
			outline.effectColor = outlineColor;
			outline.effectDistance = outlineDistance;
		}
		return image;
	}

	public void Initialize(PlayerDependencies dependencies)
	{
		playerDependencies = dependencies;
		playerStatsProvider = playerDependencies.PlayerStats;
		playerProvider = playerDependencies.PlayerMovementState;
		weaponController = playerDependencies.WeaponReference;
		weaponBehaviour = playerDependencies.WeaponBehaviour;
		weaponEvents = playerDependencies.WeaponEvents;
		interactManager = playerDependencies.InteractManager;
		weaponEvents.Events.OnShootHitscanProjectile.AddListener(Resize);
		weaponEvents.Events.OnShoot.AddListener(HideEnemySpotted);
		weaponEvents.Events.OnEnemySpotted.AddListener(SpotEnemy);
	}

	private void OnDestroy()
	{
		if (weaponEvents != null && weaponEvents.Events != null)
		{
			weaponEvents.Events.OnShootHitscanProjectile.RemoveListener(Resize);
			weaponEvents.Events.OnShoot.RemoveListener(HideEnemySpotted);
			weaponEvents.Events.OnEnemySpotted.RemoveListener(SpotEnemy);
		}
	}

	private void Update()
	{
		if (weaponBehaviour == null)
		{
			return;
		}
		CFNanoActor cFNanoActor = (weaponController as Component)?.GetComponent<CFNanoActor>();
		if ((bool)cFNanoActor && cFNanoActor.Alive && cFNanoActor.Role == CFNanoRole.Hero && (bool)cFNanoActor.HeroRuntime && cFNanoActor.HeroRuntime.UsesGun && !cFNanoActor.HeroProfile.sniper && resizeCrosshair)
		{
			heroShotPulsePixels *= Mathf.Exp(-8f * Time.deltaTime);
			float num = (crosshairCanvas ? Mathf.Max(0.001f, crosshairCanvas.scaleFactor) : 1f);
			float num2 = defaultSpread + heroShotPulsePixels * ((float)weaponController.MainCamera.pixelHeight / 720f) / num;
			spread = Mathf.Lerp(spread, num2, 1f - Mathf.Exp((float)(-((num2 > spread) ? 55 : 12)) * Time.deltaTime));
			return;
		}
		heroShotPulsePixels = 0f;
		if (GetCFRecoil() != null && resizeCrosshair)
		{
			Camera mainCamera = weaponController.MainCamera;
			float num3 = (float)mainCamera.pixelHeight / (2f * Mathf.Tan(mainCamera.fieldOfView * 0.5f * (MathF.PI / 180f)));
			float num4 = (crosshairCanvas ? Mathf.Max(0.001f, crosshairCanvas.scaleFactor) : 1f);
			float num5 = 2f * cfRecoil.State.Spread(cfRecoil.Posture) * num3 / num4;
			cfShotPulsePixels *= Mathf.Exp(-8f * Time.deltaTime);
			num5 += cfShotPulsePixels * ((float)mainCamera.pixelHeight / 720f) / num4;
			float num6 = ((num5 > spread) ? 55f : 12f);
			spread = Mathf.Lerp(spread, num5, 1f - Mathf.Exp((0f - num6) * Time.deltaTime));
		}
		else
		{
			if (weaponBehaviour.IsShooting && !resizeToDefaultIfShooting)
			{
				return;
			}
			if (spread != defaultSpread)
			{
				spread = Mathf.MoveTowards(spread, defaultSpread, resizeSpeed * Time.deltaTime / 10f);
			}
			if (playerProvider.Grounded)
			{
				if (playerProvider.CurrentSpeed == playerProvider.RunSpeed && !playerProvider.IsIdle)
				{
					Resize(runSpread);
					return;
				}
				if (playerProvider.CurrentSpeed == playerProvider.WalkSpeed)
				{
					if (playerProvider.IsIdle)
					{
						Resize(defaultSpread);
					}
					else
					{
						Resize(walkSpread);
					}
				}
				if (playerProvider.CurrentSpeed == playerProvider.CrouchSpeed)
				{
					Resize(crouchSpread);
				}
			}
			else
			{
				Resize(jumpSpread);
			}
		}
	}

	private void LateUpdate()
	{
		if (playerStatsProvider == null || weaponController == null)
		{
			return;
		}
		CFNanoActor cFNanoActor = (weaponController as Component)?.GetComponent<CFNanoActor>();
		bool flag = ((!cFNanoActor || cFNanoActor.Role != CFNanoRole.Hero) ? ((bool)weaponController.Id && (weaponController.Id.GetComponent<CFArsenalItem>()?.scoped ?? false)) : (cFNanoActor.HeroProfile?.sniper ?? false));
		if (!isVisible || flag || playerStatsProvider.IsDead || (weaponController.Weapon != null && weaponBehaviour.IsAiming && removeCrosshairOnAiming) || (PauseMenu.Instance != null && PauseMenu.isPaused && hideCrosshairOnPaused) || (interactManager.Inspecting && hideCrosshairOnInspecting))
		{
			ToggleImages(active: false);
			return;
		}
		ToggleImages(active: true);
		CrosshairParts currentCrosshairParts = crosshairShape.CurrentCrosshairParts;
		if (currentCrosshairParts != null)
		{
			UpdateImageRect(centerImage, currentCrosshairParts.center, Vector2.zero, new Vector2(Mathf.Min(width, size), Mathf.Min(width, size)));
			UpdateImageRect(downImage, currentCrosshairParts.downPart, new Vector2(0f, (0f - spread) / 2f - size / 2f), new Vector2(width, size));
			UpdateImageRect(topImage, currentCrosshairParts.topPart, new Vector2(0f, spread / 2f + size / 2f), new Vector2(width, size));
			UpdateImageRect(rightImage, currentCrosshairParts.rightPart, new Vector2(spread / 2f + size / 2f, 0f), new Vector2(size, width));
			UpdateImageRect(leftImage, currentCrosshairParts.leftPart, new Vector2((0f - spread) / 2f - size / 2f, 0f), new Vector2(size, width));
			UpdateImageRect(topLeftBracket1, currentCrosshairParts.topLeftBracket, new Vector2(0f - spread + size / 2f, spread - width / 2f), new Vector2(size, width));
			UpdateImageRect(topLeftBracket2, currentCrosshairParts.topLeftBracket, new Vector2(0f - spread + width / 2f, spread - size / 2f), new Vector2(width, size));
			UpdateImageRect(topRightBracket1, currentCrosshairParts.topRightBracket, new Vector2(spread - size / 2f, spread - width / 2f), new Vector2(size, width));
			UpdateImageRect(topRightBracket2, currentCrosshairParts.topRightBracket, new Vector2(spread - width / 2f, spread - size / 2f), new Vector2(width, size));
			UpdateImageRect(bottomLeftBracket1, currentCrosshairParts.bottomLeftBracket, new Vector2(0f - spread + size / 2f, 0f - spread + width / 2f), new Vector2(size, width));
			UpdateImageRect(bottomLeftBracket2, currentCrosshairParts.bottomLeftBracket, new Vector2(0f - spread + width / 2f, 0f - spread + size / 2f), new Vector2(width, size));
			UpdateImageRect(bottomRightBracket1, currentCrosshairParts.bottomRightBracket, new Vector2(spread - size / 2f, 0f - spread + width / 2f), new Vector2(size, width));
			UpdateImageRect(bottomRightBracket2, currentCrosshairParts.bottomRightBracket, new Vector2(spread - width / 2f, 0f - spread + size / 2f), new Vector2(width, size));
		}
	}

	private void UpdateImageRect(Image img, bool active, Vector2 anchoredPosition, Vector2 sizeDelta)
	{
		if (img.gameObject.activeSelf != active)
		{
			img.gameObject.SetActive(active);
		}
		if (active)
		{
			img.color = color;
			img.rectTransform.anchoredPosition = anchoredPosition;
			img.rectTransform.sizeDelta = sizeDelta;
		}
	}

	private void ToggleImages(bool active)
	{
		if (crosshairContainer.gameObject.activeSelf != active)
		{
			crosshairContainer.gameObject.SetActive(active);
		}
	}

	private void ResetCrosshair()
	{
		spread = defaultSpread;
		color = defaultColor;
		originalWidth = width;
		crosshairEvents.OnCrosshairReset?.Invoke();
	}

	public void Resize()
	{
		if (weaponController == null || weaponController.Weapon == null)
		{
			return;
		}
		if (GetCFRecoil() != null)
		{
			if (resizeCrosshair)
			{
				cfShotPulsePixels = Mathf.Min(24f, cfShotPulsePixels + (weaponBehaviour.IsAiming ? 7f : 12f));
				crosshairEvents.OnCrosshairResized?.Invoke();
			}
		}
		else
		{
			Resize(weaponController.Weapon.crosshairResize * 10f);
		}
	}

	private CFRecoil GetCFRecoil()
	{
		if (weaponController == null)
		{
			return null;
		}
		if (cfWeaponId != weaponController.Id)
		{
			cfShotPulsePixels = 0f;
			cfWeaponId = weaponController.Id;
			cfRecoil = (cfWeaponId ? cfWeaponId.GetComponent<CFRecoil>() : null);
		}
		if (!cfRecoil || !cfRecoil.Equipped || cfRecoil.State == null)
		{
			return null;
		}
		return cfRecoil;
	}

	public void Resize(float newSize)
	{
		if (resizeCrosshair)
		{
			spread = Mathf.Lerp(spread, newSize, resizeSpeed * Time.deltaTime);
			crosshairEvents.OnCrosshairResized?.Invoke();
		}
	}

	public void SpotEnemy(bool condition)
	{
		color = (condition ? enemySpottedColor : defaultColor);
		width = (condition ? Mathf.Lerp(width, enemySpottedWidth, resizeSpeed) : Mathf.Lerp(width, originalWidth, resizeSpeed));
		if (condition)
		{
			crosshairEvents.OnEnemySpotted?.Invoke();
		}
	}

	public void ShowEnemySpotted()
	{
		color = enemySpottedColor;
		width = Mathf.Lerp(width, enemySpottedWidth, resizeSpeed);
		crosshairEvents.OnEnemySpotted?.Invoke();
	}

	public void HideEnemySpotted()
	{
		color = defaultColor;
		width = Mathf.Lerp(width, originalWidth, resizeSpeed);
	}

	public void SetVisibility(bool visible)
	{
		isVisible = visible;
		crosshairEvents.OnVisibilityChanged?.Invoke();
	}
}
