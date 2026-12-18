using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace cowsins;

public class AttachmentInspectionHUDModule : MonoBehaviour, IHUDModule
{
	[Title("Inspection UI", true, 0f)]
	[Tooltip("UI enabled when inspecting.")]
	[SerializeField]
	private CanvasGroup inspectionUI;

	[SerializeField]
	private float inspectionFadeDuration = 0.5f;

	[SerializeField]
	[Tooltip("Text that displays the name of the current weapon when inspecting.")]
	private TextMeshProUGUI weaponDisplayText_AttachmentsUI;

	[SerializeField]
	[Tooltip("Prefab of the UI element that represents an attachment on-screen when inspecting")]
	private GameObject attachmentDisplay_UIElement;

	[Title("Attachment Groups", true, 0f)]
	[SerializeField]
	[Tooltip("Group of attachments. Attachment UI elements are wrapped inside these.")]
	private GameObject barrels_AttachmentsGroup;

	[SerializeField]
	private GameObject scopes_AttachmentsGroup;

	[SerializeField]
	private GameObject stocks_AttachmentsGroup;

	[SerializeField]
	private GameObject grips_AttachmentsGroup;

	[SerializeField]
	private GameObject magazines_AttachmentsGroup;

	[SerializeField]
	private GameObject flashlights_AttachmentsGroup;

	[SerializeField]
	private GameObject lasers_AttachmentsGroup;

	[Title("Colors", true, 0f)]
	[SerializeField]
	[Tooltip("Color of an attachment UI element when it is equipped.")]
	private Color usingAttachmentColor;

	[SerializeField]
	[Tooltip("Color of an attachment UI element when it is unequipped. This is the default color.")]
	private Color notUsingAttachmentColor;

	[Title("Attachment Layout Settings", true, 0f)]
	[SerializeField]
	[Tooltip("Defines how attachment groups are displayed on screen when inspecting")]
	private AttachmentUILayoutMode attachmentLayoutMode;

	[SerializeField]
	[Tooltip("Spacing between attachment groups")]
	private float attachmentGroupSpacing = 150f;

	[SerializeField]
	[Tooltip("Starting position for attachment groups in the UI ( 0,0 = Top Left Corner )")]
	private Vector2 attachmentGroupStartPosition = Vector2.zero;

	[SerializeField]
	[Tooltip("Spacing direction for Vertical layout. True = downwards, False = upwards")]
	private bool verticalSpacingDown = true;

	private IInteractEventsProvider interactEvents;

	private PlayerDependencies dependencies;

	private Coroutine inspectFadeRoutine;

	private UIManager uiManager;

	public void Initialize(PlayerDependencies dependencies)
	{
		this.dependencies = dependencies;
		interactEvents = dependencies.InteractEvents;
		uiManager = GetComponentInParent<UIManager>();
		if ((bool)inspectionUI)
		{
			inspectionUI.alpha = 0f;
		}
		interactEvents.Events.OnStartRealtimeInspection.AddListener(StartRealtimeInspection);
		interactEvents.Events.OnStopInspect.AddListener(StopInspection);
		interactEvents.Events.OnInspectionUIRefreshRequested.AddListener(GenerateInspectionUI);
	}

	private void OnDestroy()
	{
		if (interactEvents != null)
		{
			interactEvents.Events.OnStartRealtimeInspection.RemoveListener(StartRealtimeInspection);
			interactEvents.Events.OnStopInspect.RemoveListener(StopInspection);
			interactEvents.Events.OnInspectionUIRefreshRequested.RemoveListener(GenerateInspectionUI);
		}
	}

	private void StartRealtimeInspection(bool displayCurrentAttachmentsOnly)
	{
		uiManager?.UnlockMouse();
		GenerateInspectionUI(displayCurrentAttachmentsOnly);
		StartFadeCoroutine(1f);
	}

	private void StopInspection()
	{
		uiManager?.LockMouse();
		StartFadeCoroutine(0f);
	}

	private void StartFadeCoroutine(float targetAlpha)
	{
		if (inspectFadeRoutine != null)
		{
			StopCoroutine(inspectFadeRoutine);
		}
		base.gameObject.SetActive(value: true);
		inspectFadeRoutine = StartCoroutine(FadeInspectionUI(targetAlpha));
	}

	private IEnumerator FadeInspectionUI(float targetAlpha)
	{
		if (!(inspectionUI == null))
		{
			inspectionUI.gameObject.SetActive(value: true);
			float startAlpha = inspectionUI.alpha;
			float elapsedTime = 0f;
			while (elapsedTime < inspectionFadeDuration)
			{
				elapsedTime += Time.deltaTime;
				inspectionUI.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsedTime / inspectionFadeDuration);
				yield return null;
			}
			inspectionUI.alpha = targetAlpha;
			if (Mathf.Approximately(targetAlpha, 0f))
			{
				inspectionUI.gameObject.SetActive(value: false);
			}
		}
	}

	private void GenerateInspectionUI(bool displayCurrentAttachments)
	{
		IWeaponReferenceProvider weaponReference = dependencies.WeaponReference;
		WeaponIdentification id = weaponReference.Id;
		if (weaponDisplayText_AttachmentsUI != null)
		{
			weaponDisplayText_AttachmentsUI.text = weaponReference.Weapon._name;
		}
		CleanAttachmentGroup(barrels_AttachmentsGroup);
		CleanAttachmentGroup(scopes_AttachmentsGroup);
		CleanAttachmentGroup(stocks_AttachmentsGroup);
		CleanAttachmentGroup(grips_AttachmentsGroup);
		CleanAttachmentGroup(magazines_AttachmentsGroup);
		CleanAttachmentGroup(flashlights_AttachmentsGroup);
		CleanAttachmentGroup(lasers_AttachmentsGroup);
		AttachmentStateManager attachmentState = weaponReference.Id.AttachmentState;
		CompatibleAttachments compatibleAttachments = id.compatibleAttachments;
		int groupIndex = 0;
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Barrel), barrels_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Barrel), attachmentState.GetDefault(AttachmentType.Barrel), groupIndex);
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Scope), scopes_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Scope), attachmentState.GetDefault(AttachmentType.Scope), groupIndex);
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Stock), stocks_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Stock), attachmentState.GetDefault(AttachmentType.Stock), groupIndex);
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Grip), grips_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Grip), attachmentState.GetDefault(AttachmentType.Grip), groupIndex);
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Magazine), magazines_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Magazine), attachmentState.GetDefault(AttachmentType.Magazine), groupIndex);
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Flashlight), flashlights_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Flashlight), attachmentState.GetDefault(AttachmentType.Flashlight), groupIndex);
		groupIndex = GenerateAttachmentGroup(displayCurrentAttachments, compatibleAttachments.GetCompatible(AttachmentType.Laser), lasers_AttachmentsGroup, attachmentState.GetCurrent(AttachmentType.Laser), attachmentState.GetDefault(AttachmentType.Laser), groupIndex);
	}

	private int GenerateAttachmentGroup(bool displayCurrentAttachments, IReadOnlyList<Attachment> attachments, GameObject attachmentsGroup, Attachment atc, Attachment defaultAttachment, int groupIndex)
	{
		if (attachmentDisplay_UIElement == null)
		{
			return groupIndex;
		}
		if (attachments.Count == 0 || (displayCurrentAttachments && atc == null))
		{
			attachmentsGroup.SetActive(value: false);
			return groupIndex;
		}
		AttachmentGroupUI component = attachmentsGroup.GetComponent<AttachmentGroupUI>();
		if (atc != null)
		{
			component.target = atc.transform;
		}
		else if (attachments[0] != null)
		{
			component.target = attachments[0].transform;
		}
		component.groupIndex = groupIndex;
		component.SetLayoutStrategy(attachmentLayoutMode, attachmentGroupSpacing, attachmentGroupStartPosition, verticalSpacingDown);
		attachmentsGroup.SetActive(value: true);
		for (int i = 0; i < attachments.Count; i++)
		{
			if (!(attachments[i] == defaultAttachment) && (!displayCurrentAttachments || !(attachments[i] != atc)))
			{
				GameObject obj = Object.Instantiate(attachmentDisplay_UIElement, attachmentsGroup.transform);
				AttachmentUIElement component2 = obj.GetComponent<AttachmentUIElement>();
				if (attachments[i].attachmentIdentifier?.icon != null)
				{
					component2.SetIcon(attachments[i].attachmentIdentifier.icon);
				}
				component2.assignedColor = usingAttachmentColor;
				component2.unAssignedColor = notUsingAttachmentColor;
				component2.DeselectAll(atc);
				if (attachments[i] == atc)
				{
					component2.SelectAsAssigned();
				}
				component2.atc = attachments[i];
				component2.id = i;
				obj.SetActive(value: false);
			}
		}
		return groupIndex + 1;
	}

	private void CleanAttachmentGroup(GameObject attachmentsGroup)
	{
		if (!(attachmentsGroup == null))
		{
			for (int i = 1; i < attachmentsGroup.transform.childCount; i++)
			{
				Object.Destroy(attachmentsGroup.transform.GetChild(i).gameObject);
			}
		}
	}
}
