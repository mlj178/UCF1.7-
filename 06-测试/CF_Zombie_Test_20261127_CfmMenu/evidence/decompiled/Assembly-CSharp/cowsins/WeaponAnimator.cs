using UnityEngine;

namespace cowsins;

public class WeaponAnimator : MonoBehaviour
{
	[SerializeField]
	private CameraAnimations cameraAnimations;

	[SerializeField]
	private Animator holsterMotionObject;

	[Header("Locomotion Transition Speeds")]
	[Tooltip("Speed of transition from Idle (0) to Walk (0.5) Lower = Smoother & Slower, Higher = Snappier & Faster")]
	[SerializeField]
	[Range(0.1f, 10f)]
	private float idleToWalkSpeed;

	[Tooltip("Speed of transition from Walk (0.5) to Idle (0) Lower = Smoother & Slower, Higher = Snappier & Faster")]
	[SerializeField]
	[Range(0.1f, 10f)]
	private float walkToIdleSpeed;

	[Tooltip("Speed of transition from Walk (0.5) to Run (1.0) Lower = Smoother & Slower, Higher = Snappier & Faster")]
	[SerializeField]
	[Range(0.1f, 10f)]
	private float walkToRunSpeed;

	[Tooltip("Speed of transition from Run (1.0) to Walk (0.5) Lower = Smoother & Slower, Higher = Snappier & Faster")]
	[SerializeField]
	[Range(0.1f, 10f)]
	private float runToWalkSpeed;

	private PlayerDependencies playerDependencies;

	private WeaponStates weaponStates;

	private IPlayerMovementStateProvider player;

	private IPlayerMovementEventsProvider playerEvents;

	private IWeaponReferenceProvider weaponController;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponEventsProvider weaponEvents;

	private IInteractManagerProvider interactManager;

	private const string UNHOLSTER_KEY = "unholster";

	private const string SPEED_KEY = "speed";

	private const string RELOADING_KEY = "reloading";

	private const string EMPTY_RELOADING_KEY = "emptyReloading";

	private const string INSPECT_KEY = "inspect";

	private const string FINISHED_INSPECT_KEY = "finishedInspect";

	private static readonly int UNHOLSTER_HASH = Animator.StringToHash("unholster");

	private static readonly int SPEED_HASH = Animator.StringToHash("speed");

	private static readonly int RELOADING_HASH = Animator.StringToHash("reloading");

	private static readonly int EMPTY_RELOADING_HASH = Animator.StringToHash("emptyReloading");

	private static readonly int INSPECT_HASH = Animator.StringToHash("inspect");

	private static readonly int FINISHED_INSPECT_HASH = Animator.StringToHash("finishedInspect");

	private float currentAnimatorSpeed;

	public Animator HolsterMotionObject => holsterMotionObject;

	private void Start()
	{
		playerDependencies = GetComponent<PlayerDependencies>();
		weaponStates = GetComponent<WeaponStates>();
		player = playerDependencies.PlayerMovementState;
		playerEvents = playerDependencies.PlayerMovementEvents;
		weaponController = playerDependencies.WeaponReference;
		weaponBehaviour = playerDependencies.WeaponBehaviour;
		weaponEvents = playerDependencies.WeaponEvents;
		interactManager = playerDependencies.InteractManager;
		playerEvents.Events.OnClimbStart.AddListener(TryHideWeapon);
		playerEvents.Events.OnClimbStop.AddListener(TryShowWeapon);
		weaponEvents.Events.OnUnholster.AddListener(OnUnholster);
		weaponEvents.Events.OnSecondaryAttack.AddListener(SetParentConstraintSource);
		weaponEvents.Events.OnStartReload.AddListener(StartReload);
		weaponEvents.Events.OnCancelReload.AddListener(CancelReload);
	}

	private void OnDestroy()
	{
		if (playerEvents != null && playerEvents.Events != null)
		{
			playerEvents.Events.OnClimbStart.RemoveListener(TryHideWeapon);
			playerEvents.Events.OnClimbStop.RemoveListener(TryShowWeapon);
		}
		if (weaponEvents != null && weaponEvents.Events != null)
		{
			weaponEvents.Events.OnUnholster.RemoveListener(OnUnholster);
			weaponEvents.Events.OnSecondaryAttack.RemoveListener(SetParentConstraintSource);
			weaponEvents.Events.OnStartReload.RemoveListener(StartReload);
			weaponEvents.Events.OnCancelReload.RemoveListener(CancelReload);
		}
	}

	private void Update()
	{
		if (weaponController != null && !(weaponController.Id == null))
		{
			Animator animator = weaponController.Id.Animator;
			currentAnimatorSpeed = SmoothSpeedTransition(target: CalculateNormalizedSpeed(), current: currentAnimatorSpeed);
			animator.SetFloat(SPEED_HASH, currentAnimatorSpeed);
		}
	}

	private float CalculateNormalizedSpeed()
	{
		if (weaponBehaviour.IsReloading || player.IsCrouching || player.IsIdle || weaponBehaviour.IsAiming || (!player.Grounded && !player.IsWallRunning))
		{
			return 0f;
		}
		if (player.IsWallRunning)
		{
			return 0.5f;
		}
		if (!(player.CurrentSpeed >= player.RunSpeed))
		{
			if (!(player.CurrentSpeed > player.CrouchSpeed) || interactManager.Inspecting)
			{
				return 0f;
			}
			return 0.5f;
		}
		return 1f;
	}

	private float SmoothSpeedTransition(float current, float target)
	{
		float transitionSpeed = GetTransitionSpeed(current, target);
		return Mathf.MoveTowards(current, target, transitionSpeed * Time.deltaTime);
	}

	private float GetTransitionSpeed(float current, float target)
	{
		if (target == current)
		{
			return 0f;
		}
		Weapon_SO weapon_SO = weaponController.Id?.weapon;
		bool flag = weapon_SO != null && weapon_SO.locomotionTransitions.overrideTransitions;
		if (target > current)
		{
			if (!(target <= 0.5f))
			{
				if (!flag)
				{
					return walkToRunSpeed;
				}
				return weapon_SO.locomotionTransitions.walkToRunSpeed;
			}
			if (!flag)
			{
				return idleToWalkSpeed;
			}
			return weapon_SO.locomotionTransitions.idleToWalkSpeed;
		}
		if (!(target >= 0.5f))
		{
			if (!flag)
			{
				return walkToIdleSpeed;
			}
			return weapon_SO.locomotionTransitions.walkToIdleSpeed;
		}
		if (!flag)
		{
			return runToWalkSpeed;
		}
		return weapon_SO.locomotionTransitions.runToWalkSpeed;
	}

	public void StopWalkAndRunMotion()
	{
		if (weaponController != null)
		{
			Animator animator = weaponController.Id.Animator;
			ResetSpeed(animator);
		}
	}

	private void ResetSpeed(Animator animator)
	{
		if (!(animator == null))
		{
			currentAnimatorSpeed = CalculateNormalizedSpeed();
			animator.SetFloat(SPEED_HASH, currentAnimatorSpeed);
		}
	}

	private void TryHideWeapon(bool? hide)
	{
		if (hide == true)
		{
			HideWeapon();
		}
	}

	private void TryShowWeapon(bool? show)
	{
		if (show == true)
		{
			ShowWeapon();
		}
	}

	public void HideWeapon()
	{
		weaponStates.ForceChangeState(weaponStates._States.Hidden());
	}

	public void ShowWeapon()
	{
		weaponStates.ForceChangeState(weaponStates._States.Default());
	}

	public void SetParentConstraintSource(Transform transform)
	{
		cameraAnimations?.SetTarget(transform);
	}

	private void OnUnholster(bool prop, bool playAnim)
	{
		Animator componentInChildren = weaponController.Id.GetComponentInChildren<Animator>(includeInactive: true);
		componentInChildren.Rebind();
		if (componentInChildren.gameObject.activeInHierarchy)
		{
			componentInChildren.Update(0f);
		}
		componentInChildren.enabled = true;
		if (playAnim && componentInChildren.gameObject.activeInHierarchy)
		{
			CowsinsUtilities.PlayAnim(UNHOLSTER_HASH, componentInChildren);
		}
		StopWalkAndRunMotion();
		SetParentConstraintSource(weaponController.Id.HeadBone);
	}

	private void StartReload()
	{
		if (weaponController != null)
		{
			CowsinsUtilities.PlayAnim((weaponController.Id.bulletsLeftInMagazine == 0) ? EMPTY_RELOADING_HASH : RELOADING_HASH, weaponController.Id.Animator);
		}
	}

	private void CancelReload()
	{
		if (weaponController != null && !(weaponController.Id == null))
		{
			Animator animator = weaponController.Id.Animator;
			if (!(animator == null))
			{
				animator.CrossFadeInFixedTime("Locomotion", 0.1f, 0);
			}
		}
	}

	private bool IsAnimatorLocked(Animator animator)
	{
		if (animator == null)
		{
			return false;
		}
		if (animator.GetCurrentAnimatorStateInfo(0).IsTag("Locked"))
		{
			return true;
		}
		if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsTag("Locked"))
		{
			return true;
		}
		return false;
	}

	public void InitializeInspection()
	{
		WeaponIdentification id = weaponController.Id;
		CowsinsUtilities.PlayAnim(INSPECT_HASH, id.Animator);
		CowsinsUtilities.StopAnim(FINISHED_INSPECT_HASH, id.Animator);
	}

	public void DisableInspection()
	{
		WeaponIdentification id = weaponController.Id;
		CowsinsUtilities.PlayAnim(FINISHED_INSPECT_HASH, id.Animator);
		CowsinsUtilities.StopAnim(INSPECT_HASH, id.Animator);
	}
}
