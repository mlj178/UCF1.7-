using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace cowsins;

[Serializable]
public class CowsinsButton : Button
{
	public enum ButtonType
	{
		GameObjectTransition,
		SceneTransition,
		Other
	}

	[SerializeField]
	[Tooltip("Select the behaviour of the button.")]
	private ButtonType buttonType;

	[SerializeField]
	[Tooltip("GameObject to enable.You can add a CanvasGroup to this object to seamlessly play a fade in effect")]
	private GameObject gameObjectToEnable;

	[SerializeField]
	[Tooltip("GameObjects to disable. No fade effect is played on these.")]
	private GameObject[] gameObjectsToDisable;

	[SerializeField]
	[Tooltip("Sound effect when hovered")]
	private AudioClip hoverSFX;

	[SerializeField]
	[Tooltip("Sound effect when clicked")]
	private AudioClip clickSFX;

	[SerializeField]
	[HideInInspector]
	private string sceneName;

	[SerializeField]
	[Tooltip("Tag used to group selected buttons. Buttons with the same tag will act like radio buttons. Leave empty to ignore.")]
	private string selectionTag;

	[SerializeField]
	[Tooltip("Graphics to enable when this button is selected. Other buttons with the same tag will disable theirs.")]
	private GameObject selectedGraphics;

	[SerializeField]
	[Tooltip("If true, this button will start as selected by default.")]
	private bool isDefault;

	private static List<CowsinsButton> allButtons = new List<CowsinsButton>();

	public ButtonType _ButtonType => buttonType;

	public bool IsDefault
	{
		get
		{
			return isDefault;
		}
		set
		{
			isDefault = value;
		}
	}

	protected override void Awake()
	{
		base.Awake();
		if (!allButtons.Contains(this))
		{
			allButtons.Add(this);
		}
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		allButtons.Remove(this);
	}

	protected override void Start()
	{
		base.Start();
		base.onClick.AddListener(ButtonClick);
		if (selectedGraphics != null)
		{
			selectedGraphics.SetActive(isDefault);
		}
	}

	public void ButtonClick()
	{
		SoundManager.Instance?.PlaySound(clickSFX, 0f, 0f, randomPitch: false);
		SelectCategory();
		if (buttonType == ButtonType.GameObjectTransition)
		{
			GameObject[] array = gameObjectsToDisable;
			for (int i = 0; i < array.Length; i++)
			{
				array[i].SetActive(value: false);
			}
			if (gameObjectToEnable != null)
			{
				CanvasGroup component = gameObjectToEnable.GetComponent<CanvasGroup>();
				if ((bool)component)
				{
					if (component.alpha < 1f)
					{
						component.alpha = 0f;
					}
					MainMenuManager.Instance?.SetObjectToLerp(component);
				}
				gameObjectToEnable.SetActive(value: true);
			}
			else
			{
				Debug.LogWarning("gameObjectToEnable is not assigned for CowsinsButton on " + base.gameObject.name, this);
			}
		}
		else if (buttonType == ButtonType.SceneTransition)
		{
			if (!string.IsNullOrEmpty(sceneName))
			{
				SceneManager.LoadScene(sceneName);
			}
			else
			{
				CowsinsUtilities.LogWarning("Scene not assigned for CowsinsButton.", this);
			}
		}
	}

	public override void OnPointerEnter(PointerEventData eventData)
	{
		if (base.interactable)
		{
			SoundManager.Instance?.PlaySound(hoverSFX, 0f, 0f, randomPitch: false);
		}
		base.OnPointerEnter(eventData);
	}

	public void ToggleSelectionGraphics(bool toggle)
	{
		if (selectedGraphics != null)
		{
			selectedGraphics.SetActive(toggle);
		}
	}

	public void SelectCategory()
	{
		if (string.IsNullOrEmpty(selectionTag))
		{
			return;
		}
		foreach (CowsinsButton allButton in allButtons)
		{
			if (allButton != null && allButton.selectionTag == selectionTag && allButton.selectedGraphics != null)
			{
				allButton.selectedGraphics.SetActive(allButton == this);
			}
		}
	}
}
