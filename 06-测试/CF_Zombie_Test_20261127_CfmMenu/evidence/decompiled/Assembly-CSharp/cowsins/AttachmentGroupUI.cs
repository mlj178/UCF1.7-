using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace cowsins;

public class AttachmentGroupUI : MonoBehaviour, IPointerClickHandler, IEventSystemHandler
{
	[HideInInspector]
	public Transform target;

	[HideInInspector]
	public int groupIndex;

	private bool active;

	private IAttachmentLayoutStrategy layoutStrategy;

	private RectTransform rectTransform;

	private Camera mainCamera;

	private void OnEnable()
	{
		UIEvents.onEnableAttachmentUI = (Action<GameObject>)Delegate.Combine(UIEvents.onEnableAttachmentUI, new Action<GameObject>(Disable));
		rectTransform = GetComponent<RectTransform>();
		mainCamera = Camera.main;
		if (layoutStrategy == null)
		{
			layoutStrategy = new WorldSpaceLayoutStrategy(mainCamera);
		}
	}

	private void OnDisable()
	{
		UIEvents.onEnableAttachmentUI = (Action<GameObject>)Delegate.Remove(UIEvents.onEnableAttachmentUI, new Action<GameObject>(Disable));
	}

	private void Update()
	{
		if (layoutStrategy != null && !(rectTransform == null) && (!layoutStrategy.RequiresTarget || !(target == null)))
		{
			Vector3 vector = layoutStrategy.CalculatePosition(target, rectTransform, groupIndex);
			if (layoutStrategy.RequiresTarget)
			{
				base.transform.position = vector;
			}
			else
			{
				rectTransform.anchoredPosition = vector;
			}
		}
	}

	public void SetLayoutStrategy(AttachmentUILayoutMode mode, float spacing = 150f, Vector2? startPosition = null, bool spacingDown = true)
	{
		switch (mode)
		{
		case AttachmentUILayoutMode.WorldSpaceTracking:
			layoutStrategy = new WorldSpaceLayoutStrategy(mainCamera);
			break;
		case AttachmentUILayoutMode.VerticalLayout:
			layoutStrategy = new VerticalLayoutStrategy(spacing, startPosition, spacingDown);
			break;
		default:
			layoutStrategy = new WorldSpaceLayoutStrategy(mainCamera);
			break;
		}
	}

	public void OnPointerClick(PointerEventData eventData)
	{
		UIEvents.onEnableAttachmentUI?.Invoke(base.gameObject);
		if (active)
		{
			Disable(null);
		}
		else
		{
			Enable();
		}
	}

	private void Enable()
	{
		active = true;
		for (int i = 0; i < base.transform.childCount; i++)
		{
			base.transform.GetChild(i).gameObject.SetActive(value: true);
		}
	}

	private void Disable(GameObject go)
	{
		if (!(go != null) || !(go == base.gameObject))
		{
			active = false;
			for (int i = 1; i < base.transform.childCount; i++)
			{
				base.transform.GetChild(i).gameObject.SetActive(value: false);
			}
		}
	}
}
