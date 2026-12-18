using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace cowsins;

public class AttachmentUIElement : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler, IPointerClickHandler
{
	[SerializeField]
	[Tooltip("Image that represents the background you want to use. This will change colour depending if the attachment is equipped or not")]
	private Image background;

	[SerializeField]
	[Tooltip("Displays the attachment icon. The attachment Icon can be set on its Attachment Identifier SO")]
	private Image iconDisplay;

	[HideInInspector]
	public Attachment atc;

	[HideInInspector]
	public int id;

	[HideInInspector]
	public bool assigned;

	[HideInInspector]
	public Color assignedColor;

	[HideInInspector]
	public Color unAssignedColor;

	private bool highlighted;

	private void OnEnable()
	{
		UIEvents.onAttachmentUIElementClickedNewAttachment = (Action<Attachment>)Delegate.Combine(UIEvents.onAttachmentUIElementClickedNewAttachment, new Action<Attachment>(DeselectAll));
	}

	private void OnDisable()
	{
		UIEvents.onAttachmentUIElementClickedNewAttachment = (Action<Attachment>)Delegate.Remove(UIEvents.onAttachmentUIElementClickedNewAttachment, new Action<Attachment>(DeselectAll));
	}

	private void Update()
	{
		Vector3 b = (highlighted ? (Vector3.one * 1.2f) : Vector3.one);
		base.transform.localScale = Vector3.Lerp(base.transform.localScale, b, 5f * Time.deltaTime);
	}

	public void OnPointerEnter(PointerEventData eventData)
	{
		highlighted = true;
	}

	public void OnPointerExit(PointerEventData eventData)
	{
		highlighted = false;
	}

	public void OnPointerClick(PointerEventData eventData)
	{
		if (assigned)
		{
			UIEvents.onAttachmentUIElementClicked?.Invoke(atc, arg2: true);
			DeselectAll(atc);
		}
		else
		{
			UIEvents.onAttachmentUIElementClickedNewAttachment?.Invoke(atc);
			SelectAsAssigned();
		}
	}

	public void DeselectAll(Attachment atc)
	{
		background.color = unAssignedColor;
		assigned = false;
	}

	public void SelectAsAssigned()
	{
		background.color = assignedColor;
		assigned = true;
	}

	public void SetIcon(Sprite icon)
	{
		iconDisplay.sprite = icon;
	}
}
