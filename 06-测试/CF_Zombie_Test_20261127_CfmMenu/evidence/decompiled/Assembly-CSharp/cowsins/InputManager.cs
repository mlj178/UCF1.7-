using System;
using CFBots;
using UnityEngine;
using UnityEngine.InputSystem;

namespace cowsins;

public class InputManager : MonoBehaviour
{
	public Func<bool, bool> AimInputOverride;

	private const float MOUSE_SENSITIVITY_MULTIPLIER = 0.02f;

	private const float CONTROLLER_SENSITIVITY_MULTIPLIER = 2.5f;

	[HideInInspector]
	public bool Jumping;

	[HideInInspector]
	public bool Sprinting;

	[HideInInspector]
	public bool Crouching;

	[HideInInspector]
	public bool Dashing;

	[HideInInspector]
	public bool Shooting;

	[HideInInspector]
	public bool Reloading;

	[HideInInspector]
	public bool Aiming;

	[HideInInspector]
	public bool Melee;

	[HideInInspector]
	public bool Inspecting;

	[HideInInspector]
	public bool Interacting;

	[HideInInspector]
	public bool StartInteraction;

	[HideInInspector]
	public bool Dropping;

	[HideInInspector]
	public bool NextWeapon;

	[HideInInspector]
	public bool PreviousWeapon;

	[HideInInspector]
	public bool Pausing;

	[HideInInspector]
	public bool OpenInventory;

	[HideInInspector]
	public bool OpenFavMenu;

	[HideInInspector]
	public bool ToggleFlashlight;

	[HideInInspector]
	public bool Grappling;

	[HideInInspector]
	public bool BackUI;

	[HideInInspector]
	public bool SelectUI;

	[HideInInspector]
	public bool WestButtonUI;

	[HideInInspector]
	public bool NorthButtonUI;

	[HideInInspector]
	public float X;

	[HideInInspector]
	public float Y;

	[HideInInspector]
	public float Scrolling;

	[HideInInspector]
	public float MouseX;

	[HideInInspector]
	public float MouseY;

	[HideInInspector]
	public float ControllerX;

	[HideInInspector]
	public float ControllerY;

	public static PlayerActions inputActions;

	private static int enabledInstances;

	private PlayerDependencies playerDependencies;

	private Vector2 lastMoveInput;

	private bool lastSprintState;

	private bool lastCrouchState;

	private bool lastAimState;

	private bool alternateAiming;

	private bool alternateSprint;

	private bool alternateCrouch;

	private Action<InputAction.CallbackContext> sprintStarted;

	private Action<InputAction.CallbackContext> sprintCanceled;

	private Action<InputAction.CallbackContext> crouchStarted;

	private Action<InputAction.CallbackContext> crouchCanceled;

	private Action<InputAction.CallbackContext> aimStarted;

	private Action<InputAction.CallbackContext> aimCanceled;

	private Action<InputAction.CallbackContext> pauseHandler;

	private Action<InputAction.CallbackContext> inventoryOpenHandler;

	private Action<InputAction.CallbackContext> inventoryFavOpenHandler;

	private Action<InputAction.CallbackContext> dropHandler;

	private Action<InputAction.CallbackContext> jumpHandler;

	private Action<InputAction.CallbackContext> dashHandler;

	private Action<InputAction.CallbackContext> inspectHandler;

	private Action<InputAction.CallbackContext> meleeHandler;

	private Action<InputAction.CallbackContext> flashlightHandler;

	private Action<InputAction.CallbackContext> grappleStartHandler;

	private Action<InputAction.CallbackContext> grappleStopHandler;

	private Action<InputAction.CallbackContext> backUIHandler;

	private Action<InputAction.CallbackContext> firingStartHandler;

	private Action<InputAction.CallbackContext> firingStopHandler;

	public event Action OnInventoryOpenPressed;

	public event Action OnInventoryFavOpenPressed;

	public event Action OnDrop;

	public event Action OnInspect;

	public event Action OnMelee;

	public event Action OnShoot;

	public event Action OnStopShoot;

	public event Action OnTogglePause;

	public event Action OnToggleFlashlight;

	public event Action OnBackUI;

	public event Action OnAimPressed;

	public event Action OnAimReleased;

	public event Action OnJump;

	public event Action OnDash;

	public event Action OnStartGrapple;

	public event Action OnStopGrapple;

	public event Action OnMoveInputChanged;

	public event Action OnSprintPressed;

	public event Action OnSprintReleased;

	public event Action OnCrouchPressed;

	public event Action OnCrouchReleased;

	private void Awake()
	{
		sprintStarted = delegate
		{
			HandleActionInput(ref Sprinting, ref lastSprintState, pressed: true, alternateSprint, this.OnSprintPressed, this.OnSprintReleased);
		};
		sprintCanceled = delegate
		{
			HandleActionInput(ref Sprinting, ref lastSprintState, pressed: false, alternateSprint, this.OnSprintPressed, this.OnSprintReleased);
		};
		crouchStarted = delegate
		{
			HandleActionInput(ref Crouching, ref lastCrouchState, pressed: true, alternateCrouch, this.OnCrouchPressed, this.OnCrouchReleased);
		};
		crouchCanceled = delegate
		{
			HandleActionInput(ref Crouching, ref lastCrouchState, pressed: false, alternateCrouch, this.OnCrouchPressed, this.OnCrouchReleased);
		};
		aimStarted = delegate
		{
			Func<bool, bool> aimInputOverride = AimInputOverride;
			if (aimInputOverride == null || !aimInputOverride(arg: true))
			{
				HandleActionInput(ref Aiming, ref lastAimState, pressed: true, alternateAiming, this.OnAimPressed, this.OnAimReleased);
			}
		};
		aimCanceled = delegate
		{
			Func<bool, bool> aimInputOverride = AimInputOverride;
			if (aimInputOverride == null || !aimInputOverride(arg: false))
			{
				HandleActionInput(ref Aiming, ref lastAimState, pressed: false, alternateAiming, this.OnAimPressed, this.OnAimReleased);
			}
		};
		pauseHandler = delegate
		{
			CFNanoActor cFNanoActor = (CFNanoMode.Active ? CFNanoMode.Active.PlayerActor : null);
			if ((bool)cFNanoActor)
			{
				CFZombieRuntime zombieRuntime = cFNanoActor.ZombieRuntime;
				if ((object)zombieRuntime != null && zombieRuntime.Demon?.ConsumeCancelInput() == true)
				{
					return;
				}
			}
			this.OnTogglePause?.Invoke();
		};
		inventoryOpenHandler = delegate
		{
			this.OnInventoryOpenPressed?.Invoke();
		};
		inventoryFavOpenHandler = delegate
		{
			this.OnInventoryFavOpenPressed?.Invoke();
		};
		dropHandler = delegate
		{
			this.OnDrop?.Invoke();
		};
		jumpHandler = delegate
		{
			this.OnJump?.Invoke();
		};
		dashHandler = delegate
		{
			this.OnDash?.Invoke();
		};
		inspectHandler = delegate
		{
			this.OnInspect?.Invoke();
		};
		meleeHandler = delegate
		{
			this.OnMelee?.Invoke();
		};
		flashlightHandler = delegate
		{
			this.OnToggleFlashlight?.Invoke();
		};
		grappleStartHandler = delegate
		{
			this.OnStartGrapple?.Invoke();
		};
		grappleStopHandler = delegate
		{
			this.OnStopGrapple?.Invoke();
		};
		backUIHandler = delegate
		{
			this.OnBackUI?.Invoke();
		};
		firingStartHandler = delegate
		{
			Shooting = true;
			this.OnShoot?.Invoke();
		};
		firingStopHandler = delegate
		{
			Shooting = false;
			this.OnStopShoot?.Invoke();
		};
	}

	private void OnEnable()
	{
		Init();
		enabledInstances++;
		inputActions.GameControls.Crouching.started += crouchStarted;
		inputActions.GameControls.Crouching.canceled += crouchCanceled;
		inputActions.GameControls.Sprinting.started += sprintStarted;
		inputActions.GameControls.Sprinting.canceled += sprintCanceled;
		inputActions.GameControls.Aiming.started += aimStarted;
		inputActions.GameControls.Aiming.canceled += aimCanceled;
		inputActions.GameControls.Pause.started += pauseHandler;
		inputActions.GameControls.InventoryOpen.performed += inventoryOpenHandler;
		inputActions.GameControls.InventoryFavOpen.performed += inventoryFavOpenHandler;
		inputActions.GameControls.Drop.started += dropHandler;
		inputActions.GameControls.Jumping.started += jumpHandler;
		inputActions.GameControls.Dashing.started += dashHandler;
		inputActions.GameControls.Inspect.started += inspectHandler;
		inputActions.GameControls.Melee.started += meleeHandler;
		inputActions.GameControls.ToggleFlashLight.started += flashlightHandler;
		inputActions.GameControls.Grapple.started += grappleStartHandler;
		inputActions.GameControls.Grapple.canceled += grappleStopHandler;
		inputActions.UI.Back.started += backUIHandler;
		inputActions.GameControls.Firing.started += firingStartHandler;
		inputActions.GameControls.Firing.canceled += firingStopHandler;
	}

	private void OnDisable()
	{
		inputActions.GameControls.Sprinting.started -= sprintStarted;
		inputActions.GameControls.Sprinting.canceled -= sprintCanceled;
		inputActions.GameControls.Crouching.started -= crouchStarted;
		inputActions.GameControls.Crouching.canceled -= crouchCanceled;
		inputActions.GameControls.Aiming.started -= aimStarted;
		inputActions.GameControls.Aiming.canceled -= aimCanceled;
		inputActions.GameControls.Pause.started -= pauseHandler;
		inputActions.GameControls.InventoryOpen.performed -= inventoryOpenHandler;
		inputActions.GameControls.InventoryFavOpen.performed -= inventoryFavOpenHandler;
		inputActions.GameControls.Drop.started -= dropHandler;
		inputActions.GameControls.Jumping.started -= jumpHandler;
		inputActions.GameControls.Dashing.started -= dashHandler;
		inputActions.GameControls.Inspect.started -= inspectHandler;
		inputActions.GameControls.Melee.started -= meleeHandler;
		inputActions.GameControls.ToggleFlashLight.started -= flashlightHandler;
		inputActions.GameControls.Grapple.started -= grappleStartHandler;
		inputActions.GameControls.Grapple.canceled -= grappleStopHandler;
		inputActions.UI.Back.started -= backUIHandler;
		inputActions.GameControls.Firing.started -= firingStartHandler;
		inputActions.GameControls.Firing.canceled -= firingStopHandler;
		enabledInstances = Mathf.Max(0, enabledInstances - 1);
		if (enabledInstances == 0)
		{
			inputActions.Disable();
		}
	}

	private void OnDestroy()
	{
		if (enabledInstances == 0 && inputActions != null)
		{
			inputActions.Dispose();
			inputActions = null;
		}
	}

	private void Update()
	{
		if (!(playerDependencies == null))
		{
			UpdateLookInput();
			UpdateMovementInput();
			UpdateWeaponInput();
			UpdateActionInput();
			UpdateUIInput();
		}
	}

	private void UpdateLookInput()
	{
		if (Mouse.current != null)
		{
			bool num = Cursor.lockState == CursorLockMode.Locked;
			float num2 = (num ? Mouse.current.delta.x.ReadValue() : 0f);
			float num3 = (num ? Mouse.current.delta.y.ReadValue() : 0f);
			MouseX = (float.IsNaN(num2) ? 0f : num2);
			MouseY = (float.IsNaN(num3) ? 0f : num3);
		}
		else
		{
			MouseX = 0f;
			MouseY = 0f;
		}
		if (Gamepad.current != null)
		{
			bool num4 = Cursor.lockState == CursorLockMode.Locked;
			float num5 = (num4 ? Gamepad.current.rightStick.x.ReadValue() : 0f);
			float num6 = (num4 ? (0f - Gamepad.current.rightStick.y.ReadValue()) : 0f);
			ControllerX = (float.IsNaN(num5) ? 0f : num5);
			ControllerY = (float.IsNaN(num6) ? 0f : num6);
		}
		else
		{
			ControllerX = 0f;
			ControllerY = 0f;
		}
	}

	private void UpdateMovementInput()
	{
		PlayerActions.GameControlsActions gameControls = inputActions.GameControls;
		Vector2 vector = gameControls.Movement.ReadValue<Vector2>();
		CFNanoMode active = CFNanoMode.Active;
		CFViperConfusion cFViperConfusion = (((bool)active && (bool)active.PlayerActor) ? active.PlayerActor.GetComponent<CFViperConfusion>() : null);
		if ((bool)cFViperConfusion)
		{
			vector = cFViperConfusion.Rotate(vector);
		}
		bool flag = (bool)active && (bool)active.PlayerActor && Time.time < active.PlayerActor.FrozenUntil;
		if (flag)
		{
			vector = Vector2.zero;
		}
		if (vector != lastMoveInput)
		{
			lastMoveInput = vector;
			X = vector.x;
			Y = vector.y;
			this.OnMoveInputChanged?.Invoke();
		}
		Dashing = gameControls.Dashing.WasPressedThisFrame();
		Jumping = !flag && gameControls.Jumping.WasPressedThisFrame();
		Grappling = gameControls.Grapple.IsPressed();
	}

	private void UpdateWeaponInput()
	{
		PlayerActions.GameControlsActions gameControls = inputActions.GameControls;
		Reloading = gameControls.Reloading.IsPressed();
		Melee = gameControls.Melee.WasPressedThisFrame();
		Scrolling = gameControls.Scrolling.ReadValue<Vector2>().y;
		InputAction changeWeapons = gameControls.ChangeWeapons;
		bool flag = changeWeapons.WasPressedThisFrame();
		float num = changeWeapons.ReadValue<float>();
		NextWeapon = flag && num > 0f;
		PreviousWeapon = flag && num < 0f;
		Dropping = gameControls.Drop.WasPressedThisFrame();
		Inspecting = gameControls.Inspect.IsPressed();
	}

	private void UpdateActionInput()
	{
		PlayerActions.GameControlsActions gameControls = inputActions.GameControls;
		Interacting = gameControls.Interacting.IsPressed();
		StartInteraction = gameControls.Interacting.WasPressedThisFrame();
		OpenInventory = gameControls.InventoryOpen.WasPressedThisFrame();
		OpenFavMenu = gameControls.InventoryFavOpen.WasPressedThisFrame();
		ToggleFlashlight = gameControls.ToggleFlashLight.WasPressedThisFrame();
		Pausing = gameControls.Pause.WasPressedThisFrame();
	}

	private void UpdateUIInput()
	{
		PlayerActions.UIActions uI = inputActions.UI;
		BackUI = uI.Back.WasPressedThisFrame();
		SelectUI = uI.Select.WasPressedThisFrame();
		WestButtonUI = uI.WestButton.WasPressedThisFrame();
		NorthButtonUI = uI.NorthButton.WasPressedThisFrame();
	}

	public void ForceUncrouch()
	{
		if (Crouching)
		{
			Crouching = false;
			lastCrouchState = false;
			this.OnCrouchReleased?.Invoke();
		}
	}

	private static void HandleActionInput(ref bool currentState, ref bool lastState, bool pressed, bool useToggleMode, Action onPressed, Action onReleased)
	{
		bool flag = ((!useToggleMode) ? pressed : (pressed ? (!currentState) : currentState));
		if (flag != lastState)
		{
			currentState = flag;
			lastState = flag;
			if (flag)
			{
				onPressed?.Invoke();
			}
			else
			{
				onReleased?.Invoke();
			}
		}
	}

	public static void ToggleGameControls(bool enable)
	{
		if (enable)
		{
			inputActions.GameControls.Enable();
		}
		else
		{
			inputActions.GameControls.Disable();
		}
	}

	public static void ToggleUIControls(bool enable)
	{
		if (enable)
		{
			inputActions.UI.Enable();
		}
		else
		{
			inputActions.UI.Disable();
		}
	}

	public float GatherRawMouseX(float currentSensX, float currentControllerSensX)
	{
		return MouseX * currentSensX * 0.02f + ControllerX * Time.unscaledDeltaTime * currentControllerSensX * 2.5f;
	}

	public float GatherRawMouseY(int sensYInverted, int sensYInvertedController, float currentSensY, float currentControllerSensY)
	{
		return MouseY * currentSensY * (float)sensYInverted * 0.02f + ControllerY * (float)sensYInvertedController * Time.unscaledDeltaTime * currentControllerSensY * 2.5f;
	}

	private void Init()
	{
		if (inputActions == null)
		{
			inputActions = new PlayerActions();
		}
		inputActions.Enable();
		InputRebindingService.LoadAllBindings();
		ToggleGameControls(enable: true);
		ToggleUIControls(enable: false);
	}

	public void SetPlayer(PlayerDependencies player)
	{
		playerDependencies = player;
	}

	public void SetPlayerInputModes(PlayerMovementSettings playerSettings)
	{
		alternateSprint = playerSettings.alternateSprint;
		alternateCrouch = playerSettings.alternateCrouch;
	}

	public void SetWeaponInputModes(WeaponControllerSettings weaponControllerSettings)
	{
		alternateAiming = weaponControllerSettings.alternateAiming;
	}
}
