using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

public class PlayerActions : IInputActionCollection2, IInputActionCollection, IEnumerable<InputAction>, IEnumerable, IDisposable
{
	public struct GameControlsActions
	{
		private PlayerActions m_Wrapper;

		public InputAction Jumping => m_Wrapper.m_GameControls_Jumping;

		public InputAction Dashing => m_Wrapper.m_GameControls_Dashing;

		public InputAction Reloading => m_Wrapper.m_GameControls_Reloading;

		public InputAction Melee => m_Wrapper.m_GameControls_Melee;

		public InputAction Crouching => m_Wrapper.m_GameControls_Crouching;

		public InputAction Sprinting => m_Wrapper.m_GameControls_Sprinting;

		public InputAction Firing => m_Wrapper.m_GameControls_Firing;

		public InputAction Grapple => m_Wrapper.m_GameControls_Grapple;

		public InputAction Scrolling => m_Wrapper.m_GameControls_Scrolling;

		public InputAction Aiming => m_Wrapper.m_GameControls_Aiming;

		public InputAction Interacting => m_Wrapper.m_GameControls_Interacting;

		public InputAction Inspect => m_Wrapper.m_GameControls_Inspect;

		public InputAction Drop => m_Wrapper.m_GameControls_Drop;

		public InputAction ChangeWeapons => m_Wrapper.m_GameControls_ChangeWeapons;

		public InputAction Pause => m_Wrapper.m_GameControls_Pause;

		public InputAction Movement => m_Wrapper.m_GameControls_Movement;

		public InputAction ToggleFlashLight => m_Wrapper.m_GameControls_ToggleFlashLight;

		public InputAction InventoryOpen => m_Wrapper.m_GameControls_InventoryOpen;

		public InputAction InventoryFavOpen => m_Wrapper.m_GameControls_InventoryFavOpen;

		public InputAction ToggleTipsCanvas => m_Wrapper.m_GameControls_ToggleTipsCanvas;

		public bool enabled => Get().enabled;

		public GameControlsActions(PlayerActions wrapper)
		{
			m_Wrapper = wrapper;
		}

		public InputActionMap Get()
		{
			return m_Wrapper.m_GameControls;
		}

		public void Enable()
		{
			Get().Enable();
		}

		public void Disable()
		{
			Get().Disable();
		}

		public static implicit operator InputActionMap(GameControlsActions set)
		{
			return set.Get();
		}

		public void AddCallbacks(IGameControlsActions instance)
		{
			if (instance != null && !m_Wrapper.m_GameControlsActionsCallbackInterfaces.Contains(instance))
			{
				m_Wrapper.m_GameControlsActionsCallbackInterfaces.Add(instance);
				Jumping.started += instance.OnJumping;
				Jumping.performed += instance.OnJumping;
				Jumping.canceled += instance.OnJumping;
				Dashing.started += instance.OnDashing;
				Dashing.performed += instance.OnDashing;
				Dashing.canceled += instance.OnDashing;
				Reloading.started += instance.OnReloading;
				Reloading.performed += instance.OnReloading;
				Reloading.canceled += instance.OnReloading;
				Melee.started += instance.OnMelee;
				Melee.performed += instance.OnMelee;
				Melee.canceled += instance.OnMelee;
				Crouching.started += instance.OnCrouching;
				Crouching.performed += instance.OnCrouching;
				Crouching.canceled += instance.OnCrouching;
				Sprinting.started += instance.OnSprinting;
				Sprinting.performed += instance.OnSprinting;
				Sprinting.canceled += instance.OnSprinting;
				Firing.started += instance.OnFiring;
				Firing.performed += instance.OnFiring;
				Firing.canceled += instance.OnFiring;
				Grapple.started += instance.OnGrapple;
				Grapple.performed += instance.OnGrapple;
				Grapple.canceled += instance.OnGrapple;
				Scrolling.started += instance.OnScrolling;
				Scrolling.performed += instance.OnScrolling;
				Scrolling.canceled += instance.OnScrolling;
				Aiming.started += instance.OnAiming;
				Aiming.performed += instance.OnAiming;
				Aiming.canceled += instance.OnAiming;
				Interacting.started += instance.OnInteracting;
				Interacting.performed += instance.OnInteracting;
				Interacting.canceled += instance.OnInteracting;
				Inspect.started += instance.OnInspect;
				Inspect.performed += instance.OnInspect;
				Inspect.canceled += instance.OnInspect;
				Drop.started += instance.OnDrop;
				Drop.performed += instance.OnDrop;
				Drop.canceled += instance.OnDrop;
				ChangeWeapons.started += instance.OnChangeWeapons;
				ChangeWeapons.performed += instance.OnChangeWeapons;
				ChangeWeapons.canceled += instance.OnChangeWeapons;
				Pause.started += instance.OnPause;
				Pause.performed += instance.OnPause;
				Pause.canceled += instance.OnPause;
				Movement.started += instance.OnMovement;
				Movement.performed += instance.OnMovement;
				Movement.canceled += instance.OnMovement;
				ToggleFlashLight.started += instance.OnToggleFlashLight;
				ToggleFlashLight.performed += instance.OnToggleFlashLight;
				ToggleFlashLight.canceled += instance.OnToggleFlashLight;
				InventoryOpen.started += instance.OnInventoryOpen;
				InventoryOpen.performed += instance.OnInventoryOpen;
				InventoryOpen.canceled += instance.OnInventoryOpen;
				InventoryFavOpen.started += instance.OnInventoryFavOpen;
				InventoryFavOpen.performed += instance.OnInventoryFavOpen;
				InventoryFavOpen.canceled += instance.OnInventoryFavOpen;
				ToggleTipsCanvas.started += instance.OnToggleTipsCanvas;
				ToggleTipsCanvas.performed += instance.OnToggleTipsCanvas;
				ToggleTipsCanvas.canceled += instance.OnToggleTipsCanvas;
			}
		}

		private void UnregisterCallbacks(IGameControlsActions instance)
		{
			Jumping.started -= instance.OnJumping;
			Jumping.performed -= instance.OnJumping;
			Jumping.canceled -= instance.OnJumping;
			Dashing.started -= instance.OnDashing;
			Dashing.performed -= instance.OnDashing;
			Dashing.canceled -= instance.OnDashing;
			Reloading.started -= instance.OnReloading;
			Reloading.performed -= instance.OnReloading;
			Reloading.canceled -= instance.OnReloading;
			Melee.started -= instance.OnMelee;
			Melee.performed -= instance.OnMelee;
			Melee.canceled -= instance.OnMelee;
			Crouching.started -= instance.OnCrouching;
			Crouching.performed -= instance.OnCrouching;
			Crouching.canceled -= instance.OnCrouching;
			Sprinting.started -= instance.OnSprinting;
			Sprinting.performed -= instance.OnSprinting;
			Sprinting.canceled -= instance.OnSprinting;
			Firing.started -= instance.OnFiring;
			Firing.performed -= instance.OnFiring;
			Firing.canceled -= instance.OnFiring;
			Grapple.started -= instance.OnGrapple;
			Grapple.performed -= instance.OnGrapple;
			Grapple.canceled -= instance.OnGrapple;
			Scrolling.started -= instance.OnScrolling;
			Scrolling.performed -= instance.OnScrolling;
			Scrolling.canceled -= instance.OnScrolling;
			Aiming.started -= instance.OnAiming;
			Aiming.performed -= instance.OnAiming;
			Aiming.canceled -= instance.OnAiming;
			Interacting.started -= instance.OnInteracting;
			Interacting.performed -= instance.OnInteracting;
			Interacting.canceled -= instance.OnInteracting;
			Inspect.started -= instance.OnInspect;
			Inspect.performed -= instance.OnInspect;
			Inspect.canceled -= instance.OnInspect;
			Drop.started -= instance.OnDrop;
			Drop.performed -= instance.OnDrop;
			Drop.canceled -= instance.OnDrop;
			ChangeWeapons.started -= instance.OnChangeWeapons;
			ChangeWeapons.performed -= instance.OnChangeWeapons;
			ChangeWeapons.canceled -= instance.OnChangeWeapons;
			Pause.started -= instance.OnPause;
			Pause.performed -= instance.OnPause;
			Pause.canceled -= instance.OnPause;
			Movement.started -= instance.OnMovement;
			Movement.performed -= instance.OnMovement;
			Movement.canceled -= instance.OnMovement;
			ToggleFlashLight.started -= instance.OnToggleFlashLight;
			ToggleFlashLight.performed -= instance.OnToggleFlashLight;
			ToggleFlashLight.canceled -= instance.OnToggleFlashLight;
			InventoryOpen.started -= instance.OnInventoryOpen;
			InventoryOpen.performed -= instance.OnInventoryOpen;
			InventoryOpen.canceled -= instance.OnInventoryOpen;
			InventoryFavOpen.started -= instance.OnInventoryFavOpen;
			InventoryFavOpen.performed -= instance.OnInventoryFavOpen;
			InventoryFavOpen.canceled -= instance.OnInventoryFavOpen;
			ToggleTipsCanvas.started -= instance.OnToggleTipsCanvas;
			ToggleTipsCanvas.performed -= instance.OnToggleTipsCanvas;
			ToggleTipsCanvas.canceled -= instance.OnToggleTipsCanvas;
		}

		public void RemoveCallbacks(IGameControlsActions instance)
		{
			if (m_Wrapper.m_GameControlsActionsCallbackInterfaces.Remove(instance))
			{
				UnregisterCallbacks(instance);
			}
		}

		public void SetCallbacks(IGameControlsActions instance)
		{
			foreach (IGameControlsActions gameControlsActionsCallbackInterface in m_Wrapper.m_GameControlsActionsCallbackInterfaces)
			{
				UnregisterCallbacks(gameControlsActionsCallbackInterface);
			}
			m_Wrapper.m_GameControlsActionsCallbackInterfaces.Clear();
			AddCallbacks(instance);
		}
	}

	public struct UIActions
	{
		private PlayerActions m_Wrapper;

		public InputAction Navigate => m_Wrapper.m_UI_Navigate;

		public InputAction Submit => m_Wrapper.m_UI_Submit;

		public InputAction Cancel => m_Wrapper.m_UI_Cancel;

		public InputAction Point => m_Wrapper.m_UI_Point;

		public InputAction Click => m_Wrapper.m_UI_Click;

		public InputAction ScrollWheel => m_Wrapper.m_UI_ScrollWheel;

		public InputAction MiddleClick => m_Wrapper.m_UI_MiddleClick;

		public InputAction RightClick => m_Wrapper.m_UI_RightClick;

		public InputAction TrackedDevicePosition => m_Wrapper.m_UI_TrackedDevicePosition;

		public InputAction TrackedDeviceOrientation => m_Wrapper.m_UI_TrackedDeviceOrientation;

		public InputAction Select => m_Wrapper.m_UI_Select;

		public InputAction NorthButton => m_Wrapper.m_UI_NorthButton;

		public InputAction WestButton => m_Wrapper.m_UI_WestButton;

		public InputAction Back => m_Wrapper.m_UI_Back;

		public bool enabled => Get().enabled;

		public UIActions(PlayerActions wrapper)
		{
			m_Wrapper = wrapper;
		}

		public InputActionMap Get()
		{
			return m_Wrapper.m_UI;
		}

		public void Enable()
		{
			Get().Enable();
		}

		public void Disable()
		{
			Get().Disable();
		}

		public static implicit operator InputActionMap(UIActions set)
		{
			return set.Get();
		}

		public void AddCallbacks(IUIActions instance)
		{
			if (instance != null && !m_Wrapper.m_UIActionsCallbackInterfaces.Contains(instance))
			{
				m_Wrapper.m_UIActionsCallbackInterfaces.Add(instance);
				Navigate.started += instance.OnNavigate;
				Navigate.performed += instance.OnNavigate;
				Navigate.canceled += instance.OnNavigate;
				Submit.started += instance.OnSubmit;
				Submit.performed += instance.OnSubmit;
				Submit.canceled += instance.OnSubmit;
				Cancel.started += instance.OnCancel;
				Cancel.performed += instance.OnCancel;
				Cancel.canceled += instance.OnCancel;
				Point.started += instance.OnPoint;
				Point.performed += instance.OnPoint;
				Point.canceled += instance.OnPoint;
				Click.started += instance.OnClick;
				Click.performed += instance.OnClick;
				Click.canceled += instance.OnClick;
				ScrollWheel.started += instance.OnScrollWheel;
				ScrollWheel.performed += instance.OnScrollWheel;
				ScrollWheel.canceled += instance.OnScrollWheel;
				MiddleClick.started += instance.OnMiddleClick;
				MiddleClick.performed += instance.OnMiddleClick;
				MiddleClick.canceled += instance.OnMiddleClick;
				RightClick.started += instance.OnRightClick;
				RightClick.performed += instance.OnRightClick;
				RightClick.canceled += instance.OnRightClick;
				TrackedDevicePosition.started += instance.OnTrackedDevicePosition;
				TrackedDevicePosition.performed += instance.OnTrackedDevicePosition;
				TrackedDevicePosition.canceled += instance.OnTrackedDevicePosition;
				TrackedDeviceOrientation.started += instance.OnTrackedDeviceOrientation;
				TrackedDeviceOrientation.performed += instance.OnTrackedDeviceOrientation;
				TrackedDeviceOrientation.canceled += instance.OnTrackedDeviceOrientation;
				Select.started += instance.OnSelect;
				Select.performed += instance.OnSelect;
				Select.canceled += instance.OnSelect;
				NorthButton.started += instance.OnNorthButton;
				NorthButton.performed += instance.OnNorthButton;
				NorthButton.canceled += instance.OnNorthButton;
				WestButton.started += instance.OnWestButton;
				WestButton.performed += instance.OnWestButton;
				WestButton.canceled += instance.OnWestButton;
				Back.started += instance.OnBack;
				Back.performed += instance.OnBack;
				Back.canceled += instance.OnBack;
			}
		}

		private void UnregisterCallbacks(IUIActions instance)
		{
			Navigate.started -= instance.OnNavigate;
			Navigate.performed -= instance.OnNavigate;
			Navigate.canceled -= instance.OnNavigate;
			Submit.started -= instance.OnSubmit;
			Submit.performed -= instance.OnSubmit;
			Submit.canceled -= instance.OnSubmit;
			Cancel.started -= instance.OnCancel;
			Cancel.performed -= instance.OnCancel;
			Cancel.canceled -= instance.OnCancel;
			Point.started -= instance.OnPoint;
			Point.performed -= instance.OnPoint;
			Point.canceled -= instance.OnPoint;
			Click.started -= instance.OnClick;
			Click.performed -= instance.OnClick;
			Click.canceled -= instance.OnClick;
			ScrollWheel.started -= instance.OnScrollWheel;
			ScrollWheel.performed -= instance.OnScrollWheel;
			ScrollWheel.canceled -= instance.OnScrollWheel;
			MiddleClick.started -= instance.OnMiddleClick;
			MiddleClick.performed -= instance.OnMiddleClick;
			MiddleClick.canceled -= instance.OnMiddleClick;
			RightClick.started -= instance.OnRightClick;
			RightClick.performed -= instance.OnRightClick;
			RightClick.canceled -= instance.OnRightClick;
			TrackedDevicePosition.started -= instance.OnTrackedDevicePosition;
			TrackedDevicePosition.performed -= instance.OnTrackedDevicePosition;
			TrackedDevicePosition.canceled -= instance.OnTrackedDevicePosition;
			TrackedDeviceOrientation.started -= instance.OnTrackedDeviceOrientation;
			TrackedDeviceOrientation.performed -= instance.OnTrackedDeviceOrientation;
			TrackedDeviceOrientation.canceled -= instance.OnTrackedDeviceOrientation;
			Select.started -= instance.OnSelect;
			Select.performed -= instance.OnSelect;
			Select.canceled -= instance.OnSelect;
			NorthButton.started -= instance.OnNorthButton;
			NorthButton.performed -= instance.OnNorthButton;
			NorthButton.canceled -= instance.OnNorthButton;
			WestButton.started -= instance.OnWestButton;
			WestButton.performed -= instance.OnWestButton;
			WestButton.canceled -= instance.OnWestButton;
			Back.started -= instance.OnBack;
			Back.performed -= instance.OnBack;
			Back.canceled -= instance.OnBack;
		}

		public void RemoveCallbacks(IUIActions instance)
		{
			if (m_Wrapper.m_UIActionsCallbackInterfaces.Remove(instance))
			{
				UnregisterCallbacks(instance);
			}
		}

		public void SetCallbacks(IUIActions instance)
		{
			foreach (IUIActions uIActionsCallbackInterface in m_Wrapper.m_UIActionsCallbackInterfaces)
			{
				UnregisterCallbacks(uIActionsCallbackInterface);
			}
			m_Wrapper.m_UIActionsCallbackInterfaces.Clear();
			AddCallbacks(instance);
		}
	}

	public interface IGameControlsActions
	{
		void OnJumping(InputAction.CallbackContext context);

		void OnDashing(InputAction.CallbackContext context);

		void OnReloading(InputAction.CallbackContext context);

		void OnMelee(InputAction.CallbackContext context);

		void OnCrouching(InputAction.CallbackContext context);

		void OnSprinting(InputAction.CallbackContext context);

		void OnFiring(InputAction.CallbackContext context);

		void OnGrapple(InputAction.CallbackContext context);

		void OnScrolling(InputAction.CallbackContext context);

		void OnAiming(InputAction.CallbackContext context);

		void OnInteracting(InputAction.CallbackContext context);

		void OnInspect(InputAction.CallbackContext context);

		void OnDrop(InputAction.CallbackContext context);

		void OnChangeWeapons(InputAction.CallbackContext context);

		void OnPause(InputAction.CallbackContext context);

		void OnMovement(InputAction.CallbackContext context);

		void OnToggleFlashLight(InputAction.CallbackContext context);

		void OnInventoryOpen(InputAction.CallbackContext context);

		void OnInventoryFavOpen(InputAction.CallbackContext context);

		void OnToggleTipsCanvas(InputAction.CallbackContext context);
	}

	public interface IUIActions
	{
		void OnNavigate(InputAction.CallbackContext context);

		void OnSubmit(InputAction.CallbackContext context);

		void OnCancel(InputAction.CallbackContext context);

		void OnPoint(InputAction.CallbackContext context);

		void OnClick(InputAction.CallbackContext context);

		void OnScrollWheel(InputAction.CallbackContext context);

		void OnMiddleClick(InputAction.CallbackContext context);

		void OnRightClick(InputAction.CallbackContext context);

		void OnTrackedDevicePosition(InputAction.CallbackContext context);

		void OnTrackedDeviceOrientation(InputAction.CallbackContext context);

		void OnSelect(InputAction.CallbackContext context);

		void OnNorthButton(InputAction.CallbackContext context);

		void OnWestButton(InputAction.CallbackContext context);

		void OnBack(InputAction.CallbackContext context);
	}

	private readonly InputActionMap m_GameControls;

	private List<IGameControlsActions> m_GameControlsActionsCallbackInterfaces = new List<IGameControlsActions>();

	private readonly InputAction m_GameControls_Jumping;

	private readonly InputAction m_GameControls_Dashing;

	private readonly InputAction m_GameControls_Reloading;

	private readonly InputAction m_GameControls_Melee;

	private readonly InputAction m_GameControls_Crouching;

	private readonly InputAction m_GameControls_Sprinting;

	private readonly InputAction m_GameControls_Firing;

	private readonly InputAction m_GameControls_Grapple;

	private readonly InputAction m_GameControls_Scrolling;

	private readonly InputAction m_GameControls_Aiming;

	private readonly InputAction m_GameControls_Interacting;

	private readonly InputAction m_GameControls_Inspect;

	private readonly InputAction m_GameControls_Drop;

	private readonly InputAction m_GameControls_ChangeWeapons;

	private readonly InputAction m_GameControls_Pause;

	private readonly InputAction m_GameControls_Movement;

	private readonly InputAction m_GameControls_ToggleFlashLight;

	private readonly InputAction m_GameControls_InventoryOpen;

	private readonly InputAction m_GameControls_InventoryFavOpen;

	private readonly InputAction m_GameControls_ToggleTipsCanvas;

	private readonly InputActionMap m_UI;

	private List<IUIActions> m_UIActionsCallbackInterfaces = new List<IUIActions>();

	private readonly InputAction m_UI_Navigate;

	private readonly InputAction m_UI_Submit;

	private readonly InputAction m_UI_Cancel;

	private readonly InputAction m_UI_Point;

	private readonly InputAction m_UI_Click;

	private readonly InputAction m_UI_ScrollWheel;

	private readonly InputAction m_UI_MiddleClick;

	private readonly InputAction m_UI_RightClick;

	private readonly InputAction m_UI_TrackedDevicePosition;

	private readonly InputAction m_UI_TrackedDeviceOrientation;

	private readonly InputAction m_UI_Select;

	private readonly InputAction m_UI_NorthButton;

	private readonly InputAction m_UI_WestButton;

	private readonly InputAction m_UI_Back;

	private int m_GamepadSchemeIndex = -1;

	private int m_KeyboardSchemeIndex = -1;

	public InputActionAsset asset { get; }

	public InputBinding? bindingMask
	{
		get
		{
			return asset.bindingMask;
		}
		set
		{
			asset.bindingMask = value;
		}
	}

	public ReadOnlyArray<InputDevice>? devices
	{
		get
		{
			return asset.devices;
		}
		set
		{
			asset.devices = value;
		}
	}

	public ReadOnlyArray<InputControlScheme> controlSchemes => asset.controlSchemes;

	public IEnumerable<InputBinding> bindings => asset.bindings;

	public GameControlsActions GameControls => new GameControlsActions(this);

	public UIActions UI => new UIActions(this);

	public InputControlScheme GamepadScheme
	{
		get
		{
			if (m_GamepadSchemeIndex == -1)
			{
				m_GamepadSchemeIndex = asset.FindControlSchemeIndex("Gamepad");
			}
			return asset.controlSchemes[m_GamepadSchemeIndex];
		}
	}

	public InputControlScheme KeyboardScheme
	{
		get
		{
			if (m_KeyboardSchemeIndex == -1)
			{
				m_KeyboardSchemeIndex = asset.FindControlSchemeIndex("Keyboard");
			}
			return asset.controlSchemes[m_KeyboardSchemeIndex];
		}
	}

	public PlayerActions()
	{
		asset = InputActionAsset.FromJson("{\n    \"version\": 1,\n    \"name\": \"PlayerActions\",\n    \"maps\": [\n        {\n            \"name\": \"GameControls\",\n            \"id\": \"8e11a806-753d-41d8-af38-51876e9ea8b1\",\n            \"actions\": [\n                {\n                    \"name\": \"Jumping\",\n                    \"type\": \"Value\",\n                    \"id\": \"8df4ee36-3570-472b-820d-e079ae218de2\",\n                    \"expectedControlType\": \"\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": true,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Dashing\",\n                    \"type\": \"Button\",\n                    \"id\": \"cc42ae66-7d05-421b-ab53-c2fca1120619\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Reloading\",\n                    \"type\": \"Button\",\n                    \"id\": \"55a2b128-526c-4037-9a46-07cd6bbad325\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Melee\",\n                    \"type\": \"Button\",\n                    \"id\": \"830659d6-a47d-4333-b270-44974daf4e87\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Crouching\",\n                    \"type\": \"Button\",\n                    \"id\": \"013e6093-a830-4359-af93-a767734de8b2\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Sprinting\",\n                    \"type\": \"Button\",\n                    \"id\": \"177b7412-8bd9-4700-bf67-3ffc438a5455\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Firing\",\n                    \"type\": \"Button\",\n                    \"id\": \"5441c1b3-966f-4a69-a2c5-27dfcbd0fe9c\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Grapple\",\n                    \"type\": \"Button\",\n                    \"id\": \"8343eef6-dde5-475a-a9a0-56191f1758f0\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Scrolling\",\n                    \"type\": \"Value\",\n                    \"id\": \"d906d97d-9e07-4725-aab7-189ad97c1a90\",\n                    \"expectedControlType\": \"Vector2\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": true,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Aiming\",\n                    \"type\": \"Button\",\n                    \"id\": \"8eb3e718-5d82-4d68-964e-3aed5e2c4e26\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Interacting\",\n                    \"type\": \"Button\",\n                    \"id\": \"972464b8-bf5b-4681-88cc-ce762fb7218a\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Inspect\",\n                    \"type\": \"Button\",\n                    \"id\": \"69906d68-6b32-42a6-a2fa-3b64680bf0c1\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Drop\",\n                    \"type\": \"Button\",\n                    \"id\": \"6585e1ce-930d-419c-b8a7-4bec2d88309e\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"ChangeWeapons\",\n                    \"type\": \"Value\",\n                    \"id\": \"223d3d3c-488b-41b3-8a8c-a655223ef323\",\n                    \"expectedControlType\": \"Axis\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": true,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Pause\",\n                    \"type\": \"Button\",\n                    \"id\": \"993d9484-9810-4c28-b59b-344c4816bf4f\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Movement\",\n                    \"type\": \"Value\",\n                    \"id\": \"63bd04ec-bf4b-41a3-940d-e8482e2c3125\",\n                    \"expectedControlType\": \"\",\n                    \"processors\": \"AxisDeadzone\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": true,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"ToggleFlashLight\",\n                    \"type\": \"Button\",\n                    \"id\": \"bf1e5da3-d0ea-4067-b0ee-4a35ca3f536f\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"InventoryOpen\",\n                    \"type\": \"Button\",\n                    \"id\": \"12bec09d-821f-4113-802d-4b4d4239c04b\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"InventoryFavOpen\",\n                    \"type\": \"Button\",\n                    \"id\": \"9ad71647-bdf1-4fda-829f-451732854ff8\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"ToggleTipsCanvas\",\n                    \"type\": \"Button\",\n                    \"id\": \"d73a9e9b-d4d5-474b-a466-667dcb30a86f\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                }\n            ],\n            \"bindings\": [\n                {\n                    \"name\": \"\",\n                    \"id\": \"39848753-f13e-4d1b-a875-330621b40463\",\n                    \"path\": \"<Keyboard>/space\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Jumping\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"8b28bc4f-4efc-4987-9ed8-300440f8cf88\",\n                    \"path\": \"<Gamepad>/buttonSouth\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Jumping\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"d6acc991-259c-4322-b78a-2b7b4b4998e9\",\n                    \"path\": \"<Mouse>/middleButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Dashing\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"4deb4fe1-c690-42ac-8d37-6d7932abbe23\",\n                    \"path\": \"<Keyboard>/r\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Reloading\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"7480a0b2-7af4-4469-958e-ca11145b5b04\",\n                    \"path\": \"<Gamepad>/buttonWest\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Reloading\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"276acd54-2076-42e5-8200-012158dc82b0\",\n                    \"path\": \"<Keyboard>/f\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Melee\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"a765ab71-0ad2-475c-a6a8-44ef7d41b104\",\n                    \"path\": \"<Gamepad>/rightStickPress\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Melee\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"bb6b520c-bdba-4ad6-b728-1119faaba832\",\n                    \"path\": \"<Keyboard>/leftCtrl\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Crouching\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"e9747f3e-51dc-4195-918c-a75a0bd7c076\",\n                    \"path\": \"<Gamepad>/buttonEast\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Crouching\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"64abd303-6df8-4a07-b887-e5bc2f09f37f\",\n                    \"path\": \"<Keyboard>/leftShift\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Sprinting\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"0af82f1b-c4d2-4f92-b598-64df5764658a\",\n                    \"path\": \"<Gamepad>/leftStickPress\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Sprinting\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"9cb4cc00-4b75-44b9-b25e-c53260dba8ce\",\n                    \"path\": \"<Mouse>/leftButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Firing\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"1374b78d-3c41-4d34-ae0f-531302b88d19\",\n                    \"path\": \"<Gamepad>/rightTrigger\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Firing\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"64442dcf-27a3-4539-8a9f-250353c47fc2\",\n                    \"path\": \"<Keyboard>/c\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Grapple\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"a2f71a14-8dc4-4fb9-80f4-a04925bfbc2f\",\n                    \"path\": \"<Mouse>/scroll\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Scrolling\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"3dc0832f-af26-4448-9774-f8a0c59a8deb\",\n                    \"path\": \"<Mouse>/rightButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Aiming\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"45e86397-9f86-40c2-b914-6ca1d4f4aacf\",\n                    \"path\": \"<Gamepad>/leftTrigger\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Aiming\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"8b8c282e-df28-4d06-b6a1-3df0d79e7b36\",\n                    \"path\": \"<Keyboard>/e\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Interacting\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"d02faacd-b399-437e-82f6-63ba905bbb16\",\n                    \"path\": \"<Gamepad>/buttonNorth\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Interacting\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"6e152139-58ec-4deb-b8a6-65908f043e58\",\n                    \"path\": \"<Keyboard>/i\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Inspect\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"a4ffcbce-e73a-41ce-aec0-a234c7a4dc3d\",\n                    \"path\": \"<Gamepad>/dpad/down\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Inspect\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"ab03914d-c2c1-4e35-ba1d-aed93f505d9d\",\n                    \"path\": \"<Keyboard>/g\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Drop\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"1dc19de7-6b7f-495d-ad4e-111722434112\",\n                    \"path\": \"<Gamepad>/select\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Drop\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"Bumpers\",\n                    \"id\": \"9cd62b2a-9937-4bcb-a50e-2e80c5f9323a\",\n                    \"path\": \"1DAxis\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"ChangeWeapons\",\n                    \"isComposite\": true,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"negative\",\n                    \"id\": \"8ddd408d-dd90-476c-83c4-402c7d9d4000\",\n                    \"path\": \"<Gamepad>/leftShoulder\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"ChangeWeapons\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"positive\",\n                    \"id\": \"74bb7606-6aca-4498-953d-5c541655065e\",\n                    \"path\": \"<Gamepad>/rightShoulder\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"ChangeWeapons\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"6afb8098-b82a-4392-90ab-a2940b4ebc30\",\n                    \"path\": \"<Keyboard>/escape\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Pause\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"1da08bf1-5561-4b8b-885d-1429c1ce476b\",\n                    \"path\": \"<Gamepad>/start\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Pause\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"Movement\",\n                    \"id\": \"84ab3c89-0117-44de-a563-c6400f221f2b\",\n                    \"path\": \"2DVector\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": true,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"c12441e0-e973-453d-9715-418e6e769685\",\n                    \"path\": \"<Keyboard>/w\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"7fb153e5-a0bc-4b9b-8152-4d9f63e47805\",\n                    \"path\": \"<Keyboard>/s\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"1a45a25b-a257-4279-8fb0-5cd0666291e1\",\n                    \"path\": \"<Keyboard>/a\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"265982aa-a748-4ca1-83ea-3af6a30d1891\",\n                    \"path\": \"<Keyboard>/d\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"Movement\",\n                    \"id\": \"98f44165-fe46-4c03-8ed5-a7ac76d66222\",\n                    \"path\": \"2DVector(mode=2)\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": true,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"abae5f93-8511-455f-939c-e0e7c3bc3584\",\n                    \"path\": \"<Gamepad>/leftStick/up\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"f50e096e-5547-47b3-bfc4-e264a7ff934c\",\n                    \"path\": \"<Gamepad>/leftStick/down\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"98cb2ce9-8e8b-4c55-ad2a-545e2ed1ac8e\",\n                    \"path\": \"<Gamepad>/leftStick/left\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"8e68089c-4427-42a9-ac7b-8743ce8dc914\",\n                    \"path\": \"<Gamepad>/leftStick/right\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Movement\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"7f6030f7-1403-434c-8279-39ac19948c7c\",\n                    \"path\": \"<Keyboard>/t\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"ToggleFlashLight\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"f4bef574-9c22-4c9d-80ad-5959b0f41942\",\n                    \"path\": \"<Keyboard>/tab\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"InventoryOpen\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"68d7a2fa-e6cb-469b-b990-f3cf23c07f56\",\n                    \"path\": \"<Gamepad>/select\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"InventoryOpen\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"7e9425b0-bc48-4d5e-af82-a12c5e4f1b31\",\n                    \"path\": \"<Keyboard>/f1\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"ToggleTipsCanvas\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"9174a35d-8b82-4d97-8241-27be7b6b1e00\",\n                    \"path\": \"<Keyboard>/f2\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard\",\n                    \"action\": \"InventoryFavOpen\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                }\n            ]\n        },\n        {\n            \"name\": \"UI\",\n            \"id\": \"eaff9765-843c-4934-b73c-1f334f7c8547\",\n            \"actions\": [\n                {\n                    \"name\": \"Navigate\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"0896704c-a4ee-46d0-9e31-f6e1db7d8c02\",\n                    \"expectedControlType\": \"Vector2\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Submit\",\n                    \"type\": \"Button\",\n                    \"id\": \"387dfc1d-85d3-4a57-85e1-49619d5e9f55\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Cancel\",\n                    \"type\": \"Button\",\n                    \"id\": \"f95f6db5-41dd-4076-8b46-de0885073760\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Point\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"e01a1311-ba7c-4aca-b277-9b343f8fe0bb\",\n                    \"expectedControlType\": \"Vector2\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": true,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Click\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"83395676-024f-4a61-8508-f7fdcd7d0c58\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": true,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"ScrollWheel\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"d8994dee-549e-409f-85ff-f033b659723a\",\n                    \"expectedControlType\": \"Vector2\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"MiddleClick\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"caebcea6-a587-45a6-9274-66b9def1fb99\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"RightClick\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"e05f7236-eb63-4996-af0f-e0b162a46fed\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"TrackedDevicePosition\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"7f3b3735-3613-408b-a96b-aa3fd937ac21\",\n                    \"expectedControlType\": \"Vector3\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"TrackedDeviceOrientation\",\n                    \"type\": \"PassThrough\",\n                    \"id\": \"afe14e83-3475-47b0-a3c7-e1abdf766884\",\n                    \"expectedControlType\": \"Quaternion\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Select\",\n                    \"type\": \"Button\",\n                    \"id\": \"b243f87a-4989-4ee0-bcc7-a61c785e8b51\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"NorthButton\",\n                    \"type\": \"Button\",\n                    \"id\": \"98162998-2d2f-4d5a-a581-1fdc47f14797\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"WestButton\",\n                    \"type\": \"Button\",\n                    \"id\": \"4e92177a-4410-4b75-b75a-1b37eb42286e\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                },\n                {\n                    \"name\": \"Back\",\n                    \"type\": \"Button\",\n                    \"id\": \"40390a06-cede-480e-9680-8314207a8f01\",\n                    \"expectedControlType\": \"Button\",\n                    \"processors\": \"\",\n                    \"interactions\": \"\",\n                    \"initialStateCheck\": false,\n                    \"priority\": 0\n                }\n            ],\n            \"bindings\": [\n                {\n                    \"name\": \"Gamepad\",\n                    \"id\": \"ba957e6e-ef90-4a98-86b6-41ddffeec2ff\",\n                    \"path\": \"2DVector\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": true,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"2c75b530-d7ad-4643-a821-618355999324\",\n                    \"path\": \"<Gamepad>/leftStick/up\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"b3a35498-7793-458e-8cb8-a37ae5b50435\",\n                    \"path\": \"<Gamepad>/rightStick/up\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"0a1687a9-bdfb-405a-9c65-b41c1d230730\",\n                    \"path\": \"<Gamepad>/leftStick/down\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"199751a1-670e-49d9-bff6-2d9c80d99193\",\n                    \"path\": \"<Gamepad>/rightStick/down\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"1fd70818-f0ec-42ac-8dd6-9b81ffd9e945\",\n                    \"path\": \"<Gamepad>/leftStick/left\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"7beb7fad-9792-43aa-8033-b67e34d31a09\",\n                    \"path\": \"<Gamepad>/rightStick/left\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"8ec84be3-0d55-454b-8a2a-e1cd77d7d14f\",\n                    \"path\": \"<Gamepad>/leftStick/right\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"d5dd2611-d5cf-4f6f-8c4a-2ec4ffaa8994\",\n                    \"path\": \"<Gamepad>/rightStick/right\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"5dc84f42-2530-432b-a5ff-0639db0b9caa\",\n                    \"path\": \"<Gamepad>/dpad\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Gamepad\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"Joystick\",\n                    \"id\": \"c06385af-12b1-4537-8c7b-88136f7590d3\",\n                    \"path\": \"2DVector\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": true,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"afa980f0-2a1e-42d0-a891-7f5fa5fb2f6e\",\n                    \"path\": \"<Joystick>/stick/up\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Joystick\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"bbab155e-52e8-46d2-874f-2acb4f3e7c9a\",\n                    \"path\": \"<Joystick>/stick/down\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Joystick\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"f19f2e32-c038-40db-88af-f2b7c225843d\",\n                    \"path\": \"<Joystick>/stick/left\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Joystick\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"86c92265-36a1-4894-b37a-1c9db7fc47a5\",\n                    \"path\": \"<Joystick>/stick/right\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Joystick\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"Keyboard\",\n                    \"id\": \"f7d58820-a43d-45b8-8786-17571576f5d6\",\n                    \"path\": \"2DVector\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": true,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"0529d603-170a-4bd3-8cf4-bd8e55e7a039\",\n                    \"path\": \"<Keyboard>/w\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"up\",\n                    \"id\": \"6ebb09aa-aea8-49d2-885f-36de95135826\",\n                    \"path\": \"<Keyboard>/upArrow\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"5f7027bf-3398-4229-8046-d3722e256cfd\",\n                    \"path\": \"<Keyboard>/s\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"down\",\n                    \"id\": \"dd4c7ec6-4dbf-4fcb-8fe1-58b2e6c4bf2b\",\n                    \"path\": \"<Keyboard>/downArrow\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"b8fee9ff-ac5f-4c95-83f0-253e4e88633a\",\n                    \"path\": \"<Keyboard>/a\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"left\",\n                    \"id\": \"7bf3c86a-549d-4b08-a81b-bbb555e14c31\",\n                    \"path\": \"<Keyboard>/leftArrow\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"0cf370f3-6b62-46ef-a251-2b0a27a16a20\",\n                    \"path\": \"<Keyboard>/d\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"right\",\n                    \"id\": \"82800227-134a-4af8-99de-b0b566bd7c4d\",\n                    \"path\": \"<Keyboard>/rightArrow\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Navigate\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": true\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"9322410c-8bbe-4cee-ad4e-dbbe22841101\",\n                    \"path\": \"*/{Submit}\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse;Gamepad;Touch;Joystick;XR\",\n                    \"action\": \"Submit\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"41872a91-39ec-4e69-9de2-87e5d623e679\",\n                    \"path\": \"*/{Cancel}\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse;Gamepad;Touch;Joystick;XR\",\n                    \"action\": \"Cancel\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"018fdecb-34ba-47f4-9e0c-9238320d22ce\",\n                    \"path\": \"<Mouse>/position\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Point\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"8fd3968e-7c41-4a50-94d5-30bc8d508cea\",\n                    \"path\": \"<Pen>/position\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Keyboard&Mouse\",\n                    \"action\": \"Point\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"48be1885-30bf-4c16-ae70-8f88d7c4838e\",\n                    \"path\": \"<Touchscreen>/touch*/position\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Touch\",\n                    \"action\": \"Point\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"3b3080ce-935e-4b9c-b0a9-5bf418ea2c06\",\n                    \"path\": \"<VirtualMouse>/position\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Point\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"510badb3-6d27-4948-b91b-8df1a299fa18\",\n                    \"path\": \"<Mouse>/leftButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Keyboard&Mouse\",\n                    \"action\": \"Click\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"bdfac0d2-0ce3-449f-a8fd-a8513a50705a\",\n                    \"path\": \"<Pen>/tip\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Keyboard&Mouse\",\n                    \"action\": \"Click\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"fe2578cd-3e81-46ea-af0a-4abe56f0baf8\",\n                    \"path\": \"<Touchscreen>/touch*/press\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Touch\",\n                    \"action\": \"Click\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"67967fa6-3cc3-4b3d-97bf-71c3133b0626\",\n                    \"path\": \"<XRController>/trigger\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"XR\",\n                    \"action\": \"Click\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"18725244-548e-48ee-95f7-19eba67ffedd\",\n                    \"path\": \"<VirtualMouse>/leftButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"\",\n                    \"action\": \"Click\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"d86c317c-7e9b-46c0-bd01-ffea3c1948cd\",\n                    \"path\": \"<Mouse>/scroll\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Keyboard&Mouse\",\n                    \"action\": \"ScrollWheel\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"9f5443d1-bc20-4876-a4f9-4de1434cd69c\",\n                    \"path\": \"<Mouse>/middleButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Keyboard&Mouse\",\n                    \"action\": \"MiddleClick\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"69bb5bdd-6ec1-461d-a868-fd9b4d9997e7\",\n                    \"path\": \"<Mouse>/rightButton\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \";Keyboard&Mouse\",\n                    \"action\": \"RightClick\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"0d62f4eb-7371-482a-8e5f-00b318222f8c\",\n                    \"path\": \"<XRController>/devicePosition\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"XR\",\n                    \"action\": \"TrackedDevicePosition\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"41502b57-6bfc-4c96-80f4-007c2991fd09\",\n                    \"path\": \"<XRController>/deviceRotation\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"XR\",\n                    \"action\": \"TrackedDeviceOrientation\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"b573b86b-3a7f-46ee-9ab0-9ac0c09baffd\",\n                    \"path\": \"<Gamepad>/buttonEast\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Back\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"4afd0ab7-b2c1-4b5e-8036-83f0c9dba8dc\",\n                    \"path\": \"<Gamepad>/select\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Back\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"4ddf353e-2b28-4036-b194-7772963f2b26\",\n                    \"path\": \"<Keyboard>/tab\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Back\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"d419b3db-c6bc-4fb9-8863-095893239fa5\",\n                    \"path\": \"<Keyboard>/escape\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Back\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"9a685f8b-9e48-4b8e-8e5e-e80ceb4fe803\",\n                    \"path\": \"<Gamepad>/buttonWest\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"WestButton\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"480ab836-28dc-4a9e-94a3-8cb313e683d5\",\n                    \"path\": \"<Gamepad>/buttonSouth\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"Select\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                },\n                {\n                    \"name\": \"\",\n                    \"id\": \"be6983e9-a81c-4b29-bc89-22abf58c3220\",\n                    \"path\": \"<Gamepad>/buttonNorth\",\n                    \"interactions\": \"\",\n                    \"processors\": \"\",\n                    \"groups\": \"Gamepad\",\n                    \"action\": \"NorthButton\",\n                    \"isComposite\": false,\n                    \"isPartOfComposite\": false\n                }\n            ]\n        }\n    ],\n    \"controlSchemes\": [\n        {\n            \"name\": \"Gamepad\",\n            \"bindingGroup\": \"Gamepad\",\n            \"devices\": [\n                {\n                    \"devicePath\": \"<Gamepad>\",\n                    \"isOptional\": false,\n                    \"isOR\": false\n                }\n            ]\n        },\n        {\n            \"name\": \"Keyboard\",\n            \"bindingGroup\": \"Keyboard\",\n            \"devices\": [\n                {\n                    \"devicePath\": \"<Keyboard>\",\n                    \"isOptional\": false,\n                    \"isOR\": false\n                },\n                {\n                    \"devicePath\": \"<Mouse>\",\n                    \"isOptional\": false,\n                    \"isOR\": false\n                }\n            ]\n        }\n    ]\n}");
		m_GameControls = asset.FindActionMap("GameControls", throwIfNotFound: true);
		m_GameControls_Jumping = m_GameControls.FindAction("Jumping", throwIfNotFound: true);
		m_GameControls_Dashing = m_GameControls.FindAction("Dashing", throwIfNotFound: true);
		m_GameControls_Reloading = m_GameControls.FindAction("Reloading", throwIfNotFound: true);
		m_GameControls_Melee = m_GameControls.FindAction("Melee", throwIfNotFound: true);
		m_GameControls_Crouching = m_GameControls.FindAction("Crouching", throwIfNotFound: true);
		m_GameControls_Sprinting = m_GameControls.FindAction("Sprinting", throwIfNotFound: true);
		m_GameControls_Firing = m_GameControls.FindAction("Firing", throwIfNotFound: true);
		m_GameControls_Grapple = m_GameControls.FindAction("Grapple", throwIfNotFound: true);
		m_GameControls_Scrolling = m_GameControls.FindAction("Scrolling", throwIfNotFound: true);
		m_GameControls_Aiming = m_GameControls.FindAction("Aiming", throwIfNotFound: true);
		m_GameControls_Interacting = m_GameControls.FindAction("Interacting", throwIfNotFound: true);
		m_GameControls_Inspect = m_GameControls.FindAction("Inspect", throwIfNotFound: true);
		m_GameControls_Drop = m_GameControls.FindAction("Drop", throwIfNotFound: true);
		m_GameControls_ChangeWeapons = m_GameControls.FindAction("ChangeWeapons", throwIfNotFound: true);
		m_GameControls_Pause = m_GameControls.FindAction("Pause", throwIfNotFound: true);
		m_GameControls_Movement = m_GameControls.FindAction("Movement", throwIfNotFound: true);
		m_GameControls_ToggleFlashLight = m_GameControls.FindAction("ToggleFlashLight", throwIfNotFound: true);
		m_GameControls_InventoryOpen = m_GameControls.FindAction("InventoryOpen", throwIfNotFound: true);
		m_GameControls_InventoryFavOpen = m_GameControls.FindAction("InventoryFavOpen", throwIfNotFound: true);
		m_GameControls_ToggleTipsCanvas = m_GameControls.FindAction("ToggleTipsCanvas", throwIfNotFound: true);
		m_UI = asset.FindActionMap("UI", throwIfNotFound: true);
		m_UI_Navigate = m_UI.FindAction("Navigate", throwIfNotFound: true);
		m_UI_Submit = m_UI.FindAction("Submit", throwIfNotFound: true);
		m_UI_Cancel = m_UI.FindAction("Cancel", throwIfNotFound: true);
		m_UI_Point = m_UI.FindAction("Point", throwIfNotFound: true);
		m_UI_Click = m_UI.FindAction("Click", throwIfNotFound: true);
		m_UI_ScrollWheel = m_UI.FindAction("ScrollWheel", throwIfNotFound: true);
		m_UI_MiddleClick = m_UI.FindAction("MiddleClick", throwIfNotFound: true);
		m_UI_RightClick = m_UI.FindAction("RightClick", throwIfNotFound: true);
		m_UI_TrackedDevicePosition = m_UI.FindAction("TrackedDevicePosition", throwIfNotFound: true);
		m_UI_TrackedDeviceOrientation = m_UI.FindAction("TrackedDeviceOrientation", throwIfNotFound: true);
		m_UI_Select = m_UI.FindAction("Select", throwIfNotFound: true);
		m_UI_NorthButton = m_UI.FindAction("NorthButton", throwIfNotFound: true);
		m_UI_WestButton = m_UI.FindAction("WestButton", throwIfNotFound: true);
		m_UI_Back = m_UI.FindAction("Back", throwIfNotFound: true);
	}

	~PlayerActions()
	{
	}

	public void Dispose()
	{
		UnityEngine.Object.Destroy(asset);
	}

	public bool Contains(InputAction action)
	{
		return asset.Contains(action);
	}

	public IEnumerator<InputAction> GetEnumerator()
	{
		return asset.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	public void Enable()
	{
		asset.Enable();
	}

	public void Disable()
	{
		asset.Disable();
	}

	public InputAction FindAction(string actionNameOrId, bool throwIfNotFound = false)
	{
		return asset.FindAction(actionNameOrId, throwIfNotFound);
	}

	public int FindBinding(InputBinding bindingMask, out InputAction action)
	{
		return asset.FindBinding(bindingMask, out action);
	}
}
