using System;
using CFBots;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class InteractManager : MonoBehaviour, IInteractManagerProvider, IInteractEventsProvider
{
	[Serializable]
	public class InteractEvents
	{
		public UnityEvent OnFinishInteraction;

		public UnityEvent<Pickeable> onDrop;

		public UnityEvent onDropWeapon;

		public UnityEvent onDetectInteractable;

		public UnityEvent onDetectForbiddenInteraction;
	}

	[Tooltip("Attach your main camera")]
	[SerializeField]
	private Camera mainCamera;

	[Tooltip("Bitmask that defines the interactable layer")]
	[SerializeField]
	private LayerMask mask;

	[Tooltip("Enable this toggle if you want to be able to drop your weapons")]
	[SerializeField]
	private bool canDrop;

	[Tooltip("Attach the generic pickeable object here")]
	[SerializeField]
	private Pickeable weaponGenericPickeable;

	[Tooltip("Attach the generic pickeable object here")]
	[SerializeField]
	private Pickeable attachmentGenericPickeable;

	[Tooltip("Distance from the player to detect interactable objects")]
	[SerializeField]
	private float detectInteractionDistance;

	[Tooltip("Distance from the player where the pickeable will be instantiated")]
	[SerializeField]
	private float droppingDistance;

	[Tooltip("Randomize drop offset (from -randomDropOffset to +randomDropOffset)")]
	[SerializeField]
	[Range(0f, 1f)]
	private float randomDropOffset = 0.2f;

	[SerializeField]
	[Tooltip("How much time player has to hold the interact button in order to successfully interact")]
	private float progressRequiredToInteract;

	[Tooltip("Adjust the interaction interval, the lower, the faster you will be able to interact")]
	[Range(0.2f, 0.7f)]
	[SerializeField]
	private float interactInterval = 0.4f;

	[Tooltip("When picking up a duplicate weapon, if duplicateWeaponAddsBullets is true, the bullets will be added to the total count of the current weapon instead of creating a new instance of the same weapon. This feature is only applicable to weapons with limited magazines.")]
	[SerializeField]
	private bool duplicateWeaponAddsBullets;

	[Tooltip("If true, the player will be able to inspect the current weapon.")]
	[SerializeField]
	private bool canInspect;

	[Tooltip("Allows the player to equip and unequip attachments while inspecting. It also displays a custom UI for that.")]
	[SerializeField]
	private bool realtimeAttachmentCustomization;

	[Tooltip("When inspecting, display current attachments only. Otherwise you will be able to see all compatible attachments.")]
	[SerializeField]
	private bool displayCurrentAttachmentsOnly;

	[Tooltip("While Inspecting the weapon, if an attachment is dettached and this field is true, the attachment will be dropped.")]
	[SerializeField]
	private bool dropAttachmentOnDettachUI;

	private bool isForbiddenInteraction;

	private float progressElapsed;

	private bool alreadyInteracted;

	private bool inspecting;

	private PlayerOrientation orientation;

	private PlayerDependencies playerDependencies;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerControlProvider playerControl;

	private IWeaponBehaviourProvider weaponController;

	private IWeaponReferenceProvider weaponReferences;

	private IWeaponEventsProvider weaponEvents;

	private InputManager inputManager;

	private Interactable highlightedInteractable;

	public InteractEvents userEvents;

	public float ProgressElapsed => progressElapsed;

	public bool Inspecting => inspecting;

	public bool CanDrop => canDrop;

	public float DroppingDistance => droppingDistance;

	public bool DuplicateWeaponAddsBullets => duplicateWeaponAddsBullets;

	public bool CanInspect => canInspect;

	public bool RealtimeAttachmentCustomization => realtimeAttachmentCustomization;

	public bool DisplayCurrentAttachmentsOnly => displayCurrentAttachmentsOnly;

	public Interactable HighlightedInteractable => highlightedInteractable;

	public InteractManagerEvents Events { get; private set; } = new InteractManagerEvents();

	private void OnEnable()
	{
		if (realtimeAttachmentCustomization)
		{
			if (dropAttachmentOnDettachUI)
			{
				UIEvents.onAttachmentUIElementClicked = (Action<Attachment, bool>)Delegate.Combine(UIEvents.onAttachmentUIElementClicked, new Action<Attachment, bool>(DropAttachment));
			}
			else
			{
				UIEvents.onAttachmentUIElementClicked = (Action<Attachment, bool>)Delegate.Combine(UIEvents.onAttachmentUIElementClicked, new Action<Attachment, bool>(DeactivateCurrentAttachment));
			}
		}
	}

	private void Start()
	{
		playerDependencies = GetComponent<PlayerDependencies>();
		weaponController = playerDependencies.WeaponBehaviour;
		weaponReferences = playerDependencies.WeaponReference;
		weaponEvents = playerDependencies.WeaponEvents;
		playerMovement = playerDependencies.PlayerMovementState;
		playerControl = playerDependencies.PlayerControl;
		orientation = playerMovement.Orientation;
		mainCamera = weaponReferences.MainCamera;
		inputManager = playerDependencies.InputManager;
		if (canDrop)
		{
			inputManager.OnDrop += HandleDrop;
		}
		weaponEvents.Events.OnSwitchingWeapon.AddListener(DisableInteractionUI);
	}

	private void OnDisable()
	{
		UIEvents.onAttachmentUIElementClicked = (Action<Attachment, bool>)Delegate.Remove(UIEvents.onAttachmentUIElementClicked, new Action<Attachment, bool>(DropAttachment));
		UIEvents.onAttachmentUIElementClicked = (Action<Attachment, bool>)Delegate.Remove(UIEvents.onAttachmentUIElementClicked, new Action<Attachment, bool>(DeactivateCurrentAttachment));
	}

	private void OnDestroy()
	{
		if (canDrop && inputManager != null)
		{
			inputManager.OnDrop -= HandleDrop;
		}
		if (weaponEvents != null && weaponEvents.Events != null)
		{
			weaponEvents.Events.OnSwitchingWeapon.RemoveListener(DisableInteractionUI);
		}
	}

	private void Update()
	{
		if (playerControl == null)
		{
			return;
		}
		if (alreadyInteracted || !playerControl.IsControllable || !playerControl.ActionsControllable)
		{
			if (highlightedInteractable != null)
			{
				DisableInteractionUI();
			}
		}
		else
		{
			DetectInteractable();
			DetectInput();
		}
	}

	private void DetectInteractable()
	{
		if (mainCamera == null)
		{
			return;
		}
		if (Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out var hitInfo, detectInteractionDistance, mask))
		{
			if (!(highlightedInteractable == null) && !(highlightedInteractable.transform != hitInfo.transform))
			{
				return;
			}
			if (!hitInfo.collider.TryGetComponent<Interactable>(out var component) || highlightedInteractable != null)
			{
				DisableInteractionUI();
				return;
			}
			if (component.IsForbiddenInteraction(weaponReferences))
			{
				isForbiddenInteraction = true;
				Events.OnForbiddenInteraction?.Invoke();
				userEvents.onDetectForbiddenInteraction?.Invoke();
			}
			else
			{
				EnableInteractionUI(component);
				isForbiddenInteraction = false;
				userEvents.onDetectInteractable?.Invoke();
			}
			highlightedInteractable = component;
		}
		else if (highlightedInteractable != null)
		{
			DisableInteractionUI();
		}
	}

	private void EnableInteractionUI(Interactable interactable)
	{
		if (interactable == null)
		{
			DisableInteractionUI();
			return;
		}
		interactable.interactable = true;
		if (!(highlightedInteractable == interactable))
		{
			highlightedInteractable = interactable;
			interactable.Highlight(base.transform);
			Events.OnAllowedInteraction?.Invoke(interactable.interactText);
		}
	}

	private void DisableInteractionUI()
	{
		if ((bool)highlightedInteractable)
		{
			highlightedInteractable.interactable = false;
			highlightedInteractable.Unhighlight();
		}
		highlightedInteractable = null;
		Events.OnDisableInteraction?.Invoke();
	}

	private void DetectInput()
	{
		if (highlightedInteractable == null || isForbiddenInteraction)
		{
			ResetInteractionProgress();
		}
		else if (inputManager.Interacting)
		{
			progressElapsed += Time.deltaTime;
			if (progressRequiredToInteract > 0f)
			{
				Events.OnInteractionProgressChanged?.Invoke(progressElapsed / progressRequiredToInteract);
			}
			if (progressElapsed >= progressRequiredToInteract || (highlightedInteractable.InstantInteraction && progressElapsed > 0f))
			{
				PerformInteraction();
			}
		}
		else
		{
			ResetInteractionProgress();
		}
	}

	private void PerformInteraction()
	{
		ResetInteractionProgress();
		alreadyInteracted = true;
		if (highlightedInteractable.TryGetComponent<IInteractAuthority>(out var component))
		{
			component.RequestInteract(base.transform);
		}
		else
		{
			highlightedInteractable.Interact(base.transform);
		}
		Invoke("ResetInteractTimer", interactInterval);
		Events.OnPerformInteraction?.Invoke();
		highlightedInteractable?.Unhighlight();
		highlightedInteractable = null;
		userEvents.OnFinishInteraction.Invoke();
		Events.OnFinishInteraction?.Invoke();
	}

	private void ResetInteractionProgress()
	{
		progressElapsed = -0.01f;
		Events.OnInteractionProgressChanged?.Invoke(0f);
	}

	private void HandleDrop()
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if ((!component || !component.Mode || !component.WeaponsLocked) && !(weaponReferences.Weapon == null) && (!weaponController.IsReloading || weaponReferences.Weapon.allowCancelReload) && weaponController.IsMeleeAvailable && !inspecting && playerControl.IsControllable && playerControl.ActionsControllable)
		{
			WeaponPickeable component2 = SpawnService.Spawn(weaponGenericPickeable.gameObject, orientation.Position + orientation.Forward * droppingDistance + base.transform.right * randomDropOffset, orientation.Rotation).GetComponent<WeaponPickeable>();
			component2.Drop(playerDependencies, orientation);
			WeaponIdentification id = weaponReferences.Id;
			component2.SetPickeableAttachments(id);
			Events.OnDrop?.Invoke();
			userEvents.onDrop?.Invoke(component2);
		}
	}

	private void ResetInteractTimer()
	{
		alreadyInteracted = false;
	}

	public void ToggleInspectionState(bool state)
	{
		inspecting = state;
	}

	public void DropAttachment(Attachment atc, bool enableDefault)
	{
		if (!(atc == null))
		{
			if (dropAttachmentOnDettachUI)
			{
				InstantiateAttachmentPickeable(atc.attachmentIdentifier);
			}
			DeactivateCurrentAttachment(atc, enableDefault);
			if (displayCurrentAttachmentsOnly)
			{
				Events.OnInspectionUIRefreshRequested?.Invoke(displayCurrentAttachmentsOnly);
			}
		}
	}

	private void DeactivateCurrentAttachment(Attachment atc, bool enableDefault)
	{
		WeaponIdentification id = weaponReferences.Id;
		if (id == null || atc == null || atc.attachmentIdentifier == null)
		{
			return;
		}
		AttachmentStateManager attachmentState = id.AttachmentState;
		AttachmentType attachmentType = atc.attachmentIdentifier.attachmentType;
		if (attachmentState.HasCurrent(attachmentType))
		{
			atc.Dettach(id);
			Attachment attachment = attachmentState.GetDefault(attachmentType);
			attachmentState.DeactivateCurrent(attachmentType);
			if (attachment != null && enableDefault)
			{
				attachmentState.SetCurrent(attachmentType, attachment);
				attachment.gameObject.SetActive(value: true);
			}
			else
			{
				attachmentState.SetCurrent(attachmentType, null);
			}
		}
	}

	private void InstantiateAttachmentPickeable(AttachmentIdentifier_SO atcIdentifier)
	{
		if (atcIdentifier == null)
		{
			Debug.LogError("<color=red>[COWSINS]</color> Attachment Pickeable couldnt be instantiated, Attachment Identifier is null. Ensure all attachments in your weapon have an attachment identifier assigned.");
			return;
		}
		AttachmentPickeable component = SpawnService.Spawn(attachmentGenericPickeable.gameObject, orientation.Position + orientation.Forward * droppingDistance, orientation.Rotation).GetComponent<AttachmentPickeable>();
		component.attachmentIdentifier = atcIdentifier;
		component.Drop(playerDependencies, orientation);
	}

	private void ResetInteractable()
	{
		highlightedInteractable = null;
	}
}
