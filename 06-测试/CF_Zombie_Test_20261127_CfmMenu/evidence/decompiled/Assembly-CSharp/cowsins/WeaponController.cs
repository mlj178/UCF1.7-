using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace cowsins;

[Preserve]
public class WeaponController : MonoBehaviour, IWeaponReferenceProvider, IWeaponBehaviourProvider, IWeaponRecoilProvider, IWeaponEventsProvider
{
	public WeaponControllerSettings settings = new WeaponControllerSettings();

	private PlayerDependencies playerDependencies;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerMovementEvents;

	private IInteractEventsProvider interactEvents;

	private IPlayerStatsProvider statsProvider;

	private IPlayerControlProvider playerControl;

	private PlayerMultipliers playerMultipliers;

	private WeaponStates weaponStates;

	private PlayerMultipliers multipliers;

	public WeaponControllerEvents Events { get; private set; } = new WeaponControllerEvents();

	public Camera MainCamera => settings.mainCamera;

	public Weapon_SO Weapon { get; set; }

	public WeaponIdentification Id { get; set; }

	public int CurrentWeaponIndex { get; set; }

	public WeaponIdentification[] Inventory { get; set; }

	public AudioSource AudioSource { get; private set; }

	public Transform WeaponHolder => settings.weaponHolder;

	public bool IsMeleeAvailable { get; set; }

	public bool IsAiming { get; set; }

	public bool IsShooting { get; set; }

	public bool IsReloading { get; set; }

	public bool IsOverheated
	{
		get
		{
			if (Id != null)
			{
				if (!(Id.heatRatio >= 1f))
				{
					return Id.isOverheated;
				}
				return true;
			}
			return false;
		}
	}

	public bool AlternateAiming => settings.alternateAiming;

	public float AimingCamShakeMultiplier { get; } = 1f;

	public float CrouchingCamShakeMultiplier { get; set; } = 1f;

	public RecoilSystem recoilSystem { get; private set; }

	public SpreadSystem spreadSystem { get; private set; }

	public HitDetectionSystem hitDetectionSystem { get; private set; }

	public WeaponWeightSystem weaponWeightSystem { get; private set; }

	public AttachmentsSystem attachmentsSystem { get; private set; }

	public WeaponEffectsSystem weaponEffectsSystem { get; private set; }

	public WeaponContext weaponContext { get; private set; }

	public AimBehaviour aimBehaviour { get; private set; }

	public ReloadBehaviour reloadBehaviour { get; private set; }

	public ShootBehaviour shootBehaviour { get; private set; }

	public QuickActionBehaviour quickActionBehaviour { get; private set; }

	public WeaponInventorySystem weaponInventoryBehaviour { get; private set; }

	public float RecoilPitchOffset => recoilSystem.recoilPitchOffset;

	public float RecoilYawOffset => recoilSystem.recoilYawOffset;

	public bool IsRecoilRecovering => recoilSystem.IsRecovering;

	public float RecoilRecoverySpeed => recoilSystem.RecoverySpeed;

	private void Start()
	{
		GetReferences();
		weaponContext = new WeaponContext
		{
			Transform = base.transform,
			InputManager = playerDependencies.InputManager,
			Dependencies = playerDependencies,
			WeaponHolder = settings.weaponHolder,
			CoroutineRunner = GetComponent<MonoBehaviour>(),
			Settings = settings,
			AudioSource = AudioSource
		};
		InitializeBehaviours();
		Events.OnInitializeWeaponSystem?.Invoke(settings.inventorySize);
		weaponInventoryBehaviour.GetInitialWeapons();
		InitialSettings();
		interactEvents.Events.OnDrop.AddListener(ReleaseCurrentWeapon);
		playerMovementEvents.Events.OnCrouchStart.AddListener(SetCrouchCamShakeMultiplier);
		playerMovementEvents.Events.OnCrouchStop.AddListener(ResetCrouchCamShakeMultiplier);
	}

	private void OnDisable()
	{
		if (attachmentsSystem != null)
		{
			UIEvents.onAttachmentUIElementClickedNewAttachment = (Action<Attachment>)Delegate.Remove(UIEvents.onAttachmentUIElementClickedNewAttachment, new Action<Attachment>(attachmentsSystem.AssignNewAttachment));
		}
	}

	private void OnDestroy()
	{
		if (interactEvents != null && interactEvents.Events != null)
		{
			interactEvents.Events.OnDrop.RemoveListener(ReleaseCurrentWeapon);
		}
		if (playerMovementEvents != null && playerMovementEvents.Events != null)
		{
			playerMovementEvents.Events.OnCrouchStart.RemoveListener(SetCrouchCamShakeMultiplier);
			playerMovementEvents.Events.OnCrouchStop.RemoveListener(ResetCrouchCamShakeMultiplier);
		}
	}

	private void GetReferences()
	{
		playerDependencies = GetComponent<PlayerDependencies>();
		playerMovement = playerDependencies.PlayerMovementState;
		playerMovementEvents = playerDependencies.PlayerMovementEvents;
		interactEvents = playerDependencies.InteractEvents;
		playerControl = playerDependencies.PlayerControl;
		statsProvider = playerDependencies.PlayerStats;
		playerMultipliers = GetComponent<PlayerMultipliers>();
		weaponStates = GetComponent<WeaponStates>();
		multipliers = GetComponent<PlayerMultipliers>();
		AudioSource = GetComponent<AudioSource>();
		if (AudioSource == null)
		{
			AudioSource = base.gameObject.AddComponent<AudioSource>();
		}
		playerDependencies.InputManager.SetWeaponInputModes(settings);
	}

	private void InitialSettings()
	{
		CurrentWeaponIndex = 0;
	}

	private void InitializeBehaviours()
	{
		hitDetectionSystem = new HitDetectionSystem(weaponContext, settings);
		spreadSystem = new SpreadSystem(weaponContext);
		attachmentsSystem = new AttachmentsSystem(weaponContext);
		weaponEffectsSystem = new WeaponEffectsSystem(weaponContext, settings);
		recoilSystem = new RecoilSystem(weaponContext);
		weaponWeightSystem = new WeaponWeightSystem(weaponContext);
		weaponInventoryBehaviour = new WeaponInventorySystem(weaponContext, settings);
		aimBehaviour = new AimBehaviour(weaponContext);
		reloadBehaviour = new ReloadBehaviour(weaponContext);
		shootBehaviour = new ShootBehaviour(weaponContext);
		quickActionBehaviour = new QuickActionBehaviour(weaponContext);
	}

	private void Update()
	{
		HandleCrosshairEnemySpot();
		recoilSystem?.Tick();
		reloadBehaviour?.HandleHeatRatio();
	}

	public void InstantiateWeapon(Weapon_SO newWeapon, int inventoryIndex)
	{
		InstantiateWeapon(newWeapon, inventoryIndex, null, null, null);
	}

	public void InstantiateWeapon(Weapon_SO newWeapon, int inventoryIndex, int? _bulletsLeftInMagazine, int? _totalBullets)
	{
		InstantiateWeapon(newWeapon, inventoryIndex, _bulletsLeftInMagazine, _totalBullets, null);
	}

	public void InstantiateWeapon(Weapon_SO newWeapon, int inventoryIndex, int? _bulletsLeftInMagazine, int? _totalBullets, List<AttachmentIdentifier_SO> attachmentsToAssign)
	{
		weaponInventoryBehaviour.InstantiateWeapon(newWeapon, inventoryIndex, _bulletsLeftInMagazine, _totalBullets, attachmentsToAssign);
	}

	public void ReleaseCurrentWeapon()
	{
		ReleaseWeapon(CurrentWeaponIndex);
	}

	public void ReleaseWeapon(int index)
	{
		weaponInventoryBehaviour.ReleaseWeapon(index);
	}

	private void SetCrouchCamShakeMultiplier()
	{
		CrouchingCamShakeMultiplier = (Weapon ? Weapon.camShakeCrouchMultiplier : 1f);
	}

	private void ResetCrouchCamShakeMultiplier()
	{
		CrouchingCamShakeMultiplier = 1f;
	}

	private void HandleCrosshairEnemySpot()
	{
		RaycastHit hitInfo;
		if (Weapon == null)
		{
			Events.OnEnemySpotted?.Invoke(arg0: false);
		}
		else if (Physics.Raycast(MainCamera.transform.position, MainCamera.transform.forward, out hitInfo, Weapon.bulletRange) && (hitInfo.collider.CompareTag("Enemy") || hitInfo.collider.CompareTag("Critical")))
		{
			Events.OnEnemySpotted?.Invoke(arg0: true);
		}
		else
		{
			Events.OnEnemySpotted?.Invoke(arg0: false);
		}
	}

	public bool AddDuplicateWeaponAmmo(int amount)
	{
		return weaponInventoryBehaviour.AddDuplicateWeaponAmmo(amount);
	}

	public bool TryToAddWeapons(Weapon_SO weapon, int currentBullets, int totalBullets, List<AttachmentIdentifier_SO> attachments)
	{
		return weaponInventoryBehaviour.TryToAddWeapons(weapon, currentBullets, totalBullets, attachments);
	}

	public (Weapon_SO, int, int) SwapWeapons(Weapon_SO weapon, int currentBullets, int totalBullets, List<AttachmentIdentifier_SO> attachments)
	{
		return weaponInventoryBehaviour.SwapWeapons(weapon, currentBullets, totalBullets, attachments);
	}
}
