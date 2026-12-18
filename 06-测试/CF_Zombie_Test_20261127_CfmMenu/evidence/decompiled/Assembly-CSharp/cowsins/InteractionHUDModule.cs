using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class InteractionHUDModule : MonoBehaviour, IHUDModule
{
	[Title("UI Settings", true, 0f)]
	[Tooltip("Attach the UI you want to use as your interaction UI")]
	[SerializeField]
	private GameObject interactUI;

	[Tooltip("UI attached to the weapon, used for reloading or interaction background")]
	[SerializeField]
	private RectTransform interactUIBackground;

	[Title("Audio", true, 0f)]
	[SerializeField]
	private AudioClip allowedInteractionSFX;

	[Title("Progress & Forbidden UI", true, 0f)]
	[Tooltip("Attach the UI you want to use as your progress display. NOTE: MUST BE AN IMAGE")]
	[SerializeField]
	private Image interactUIProgressDisplay;

	[Tooltip("Attach the UI you want to use as your forbidden interaction UI")]
	[SerializeField]
	private GameObject forbiddenInteractionUI;

	[Tooltip("Text that displays the action")]
	[SerializeField]
	private TextMeshProUGUI interactText;

	private IInteractEventsProvider interactEvents;

	public void Initialize(PlayerDependencies dependencies)
	{
		interactEvents = dependencies.InteractEvents;
		if (interactUI != null)
		{
			interactUI.SetActive(value: false);
		}
		interactEvents.Events.OnAllowedInteraction.AddListener(AllowedInteraction);
		interactEvents.Events.OnForbiddenInteraction.AddListener(ForbiddenInteraction);
		interactEvents.Events.OnDisableInteraction.AddListener(DisableInteractionUI);
		interactEvents.Events.OnInteractionProgressChanged.AddListener(InteractionProgressUpdate);
		interactEvents.Events.OnFinishInteraction.AddListener(FinishInteraction);
		interactEvents.Events.OnFinishInteraction.AddListener(DisableInteractionUI);
	}

	private void OnDestroy()
	{
		if (interactEvents != null)
		{
			interactEvents.Events.OnAllowedInteraction.RemoveListener(AllowedInteraction);
			interactEvents.Events.OnForbiddenInteraction.RemoveListener(ForbiddenInteraction);
			interactEvents.Events.OnDisableInteraction.RemoveListener(DisableInteractionUI);
			interactEvents.Events.OnInteractionProgressChanged.RemoveListener(InteractionProgressUpdate);
			interactEvents.Events.OnFinishInteraction.RemoveListener(FinishInteraction);
			interactEvents.Events.OnFinishInteraction.RemoveListener(DisableInteractionUI);
		}
	}

	private void AllowedInteraction(string displayText)
	{
		if (forbiddenInteractionUI != null)
		{
			forbiddenInteractionUI.SetActive(value: false);
		}
		if (interactUI != null)
		{
			interactUI.gameObject.SetActive(value: true);
			if (interactText != null)
			{
				interactText.text = displayText;
			}
			interactUI.GetComponent<Animation>().Play();
			if (interactUIBackground != null)
			{
				float num = Regex.Replace(displayText, "<.*?>", string.Empty).Length;
				interactUIBackground.sizeDelta = new Vector2(100f + num * 10f, interactUIBackground.sizeDelta.y);
			}
		}
		if (allowedInteractionSFX != null && SoundManager.Instance != null)
		{
			SoundManager.Instance.PlaySound(allowedInteractionSFX, 0f, 0f, randomPitch: false);
		}
	}

	private void ForbiddenInteraction()
	{
		if (forbiddenInteractionUI != null)
		{
			forbiddenInteractionUI.SetActive(value: true);
		}
		if (interactUI != null)
		{
			interactUI.gameObject.SetActive(value: false);
		}
	}

	private void DisableInteractionUI()
	{
		if (forbiddenInteractionUI != null)
		{
			forbiddenInteractionUI.SetActive(value: false);
		}
		if (interactUI != null)
		{
			interactUI.gameObject.SetActive(value: false);
		}
	}

	private void InteractionProgressUpdate(float value)
	{
		if (interactUIProgressDisplay != null)
		{
			interactUIProgressDisplay.gameObject.SetActive(value: true);
			interactUIProgressDisplay.fillAmount = value;
		}
	}

	private void FinishInteraction()
	{
		if (interactUIProgressDisplay != null)
		{
			interactUIProgressDisplay.gameObject.SetActive(value: false);
		}
	}
}
