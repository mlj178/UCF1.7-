using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class ProgressionHUDModule : MonoBehaviour, IHUDModule
{
	[Title("Experience", true, 0f)]
	[SerializeField]
	private Image xpImage;

	[SerializeField]
	private TextMeshProUGUI currentLevel;

	[SerializeField]
	private TextMeshProUGUI nextLevel;

	[SerializeField]
	private float lerpXpSpeed;

	[Tooltip("Color of screen flash effect when XP is collected")]
	[SerializeField]
	private Color xpCollectColor = new Color(0f, 0f, 1f, 0.2f);

	[Title("Coins", true, 0f)]
	[SerializeField]
	private GameObject coinsUI;

	[SerializeField]
	private TextMeshProUGUI coinsText;

	[Tooltip("Color of screen flash effect when coins are collected")]
	[SerializeField]
	private Color coinCollectColor = new Color(1f, 1f, 0f, 0.2f);

	private PlayerDependencies dependencies;

	[Title("Screen Flash", true, 0f)]
	[SerializeField]
	private ScreenFlashService flashService;

	public void Initialize(PlayerDependencies dependencies)
	{
		this.dependencies = dependencies;
		if (dependencies.ProgressionManager != null)
		{
			ProgressionEvents events = dependencies.ProgressionManager.Events;
			events.OnCoinsChange = (Action<int, bool>)Delegate.Combine(events.OnCoinsChange, new Action<int, bool>(UpdateCoins));
			ProgressionEvents events2 = dependencies.ProgressionManager.Events;
			events2.OnExperienceCollected = (Action<bool>)Delegate.Combine(events2.OnExperienceCollected, new Action<bool>(UpdateXP));
			UpdateXP(updatePanel: false);
		}
	}

	private void OnDestroy()
	{
		if (dependencies != null && dependencies.ProgressionManager != null)
		{
			ProgressionEvents events = dependencies.ProgressionManager.Events;
			events.OnCoinsChange = (Action<int, bool>)Delegate.Remove(events.OnCoinsChange, new Action<int, bool>(UpdateCoins));
			ProgressionEvents events2 = dependencies.ProgressionManager.Events;
			events2.OnExperienceCollected = (Action<bool>)Delegate.Remove(events2.OnExperienceCollected, new Action<bool>(UpdateXP));
		}
	}

	private void UpdateCoinsPanel()
	{
		flashService?.Flash(coinCollectColor);
	}

	private void UpdateXPPanel()
	{
		flashService?.Flash(xpCollectColor);
	}

	public void UpdateXP(bool updatePanel)
	{
		if (!(dependencies.ProgressionManager == null))
		{
			int playerLevel = dependencies.ProgressionManager.experienceService.playerLevel;
			if (currentLevel != null)
			{
				currentLevel.text = (playerLevel + 1).ToString();
			}
			if (nextLevel != null)
			{
				nextLevel.text = (playerLevel + 2).ToString();
			}
			StopAllCoroutines();
			if (base.gameObject.activeInHierarchy)
			{
				StartCoroutine(FillExperienceBar());
			}
			else if (xpImage != null)
			{
				xpImage.fillAmount = dependencies.ProgressionManager.experienceService.GetCurrentExperience() / (float)dependencies.ProgressionManager.ExperienceRequirements[dependencies.ProgressionManager.experienceService.playerLevel];
			}
			if (updatePanel)
			{
				UpdateXPPanel();
			}
		}
	}

	private void UpdateCoins(int amount, bool updateCoinsPanel)
	{
		if (!(dependencies.ProgressionManager == null))
		{
			if (coinsText != null)
			{
				coinsText.text = dependencies.ProgressionManager.coinService.coins.ToString();
			}
			if (updateCoinsPanel)
			{
				UpdateCoinsPanel();
			}
		}
	}

	private IEnumerator FillExperienceBar()
	{
		if (!(xpImage == null) && !(dependencies.ProgressionManager == null))
		{
			float targetXp = dependencies.ProgressionManager.experienceService.GetCurrentExperience() / (float)dependencies.ProgressionManager.ExperienceRequirements[dependencies.ProgressionManager.experienceService.playerLevel];
			xpImage.fillAmount = 0f;
			while (xpImage.fillAmount < targetXp)
			{
				xpImage.fillAmount = Mathf.Lerp(xpImage.fillAmount, targetXp, lerpXpSpeed * Time.deltaTime);
				yield return null;
			}
		}
	}
}
