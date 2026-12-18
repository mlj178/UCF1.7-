using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class HealthHUDModule : MonoBehaviour, IHUDModule
{
	[Title("Display Mode", true, 0f)]
	[Tooltip("Use image bars to display player statistics.")]
	[SerializeField]
	private bool barHealthDisplay;

	[Tooltip("Use text to display player statistics.")]
	[SerializeField]
	private bool numericHealthDisplay;

	[Tooltip("If true, displays total health (health + shield) and hides shield UI elements")]
	[SerializeField]
	private bool displayTotalHealth;

	[Title("Bar Display", true, 0f)]
	[Tooltip("Slider that will display the health on screen")]
	[SerializeField]
	private Slider healthSlider;

	[Tooltip("Slider that will display the shield on screen")]
	[SerializeField]
	private Slider shieldSlider;

	[Title("Numeric Display", true, 0f)]
	[SerializeField]
	[Tooltip("UI Element ( TMPro text ) that displays current health.")]
	private TextMeshProUGUI healthTextDisplay;

	[SerializeField]
	[Tooltip("UI Element ( TMPro text ) that displays current shield.")]
	private TextMeshProUGUI shieldTextDisplay;

	[SerializeField]
	[Tooltip("UI Element ( TMPro text ) that displays maximum health.")]
	private TextMeshProUGUI maxHealthDisplay;

	[SerializeField]
	[Tooltip("UI Element ( TMPro text ) that displays maximum shield.")]
	private TextMeshProUGUI maxShieldDisplay;

	[Title("Screen Flash", true, 0f)]
	[SerializeField]
	private ScreenFlashService screenFlash;

	[Tooltip("Color of screen flash when taking damage")]
	[SerializeField]
	private Color damageColor;

	[Tooltip("Color of screen flash when healing")]
	[SerializeField]
	private Color healColor;

	private IPlayerStatsEventsProvider playerStatsEvents;

	private Action<float, float> healthDisplayMethod;

	public void Initialize(PlayerDependencies dependencies)
	{
		playerStatsEvents = dependencies.PlayerStatsEvents;
		if (barHealthDisplay)
		{
			healthDisplayMethod = (Action<float, float>)Delegate.Combine(healthDisplayMethod, new Action<float, float>(BarHealthDisplayMethod));
		}
		if (numericHealthDisplay)
		{
			healthDisplayMethod = (Action<float, float>)Delegate.Combine(healthDisplayMethod, new Action<float, float>(NumericHealthDisplayMethod));
		}
		playerStatsEvents.Events.OnHealthChanged.AddListener(UpdateHealthUI);
		playerStatsEvents.Events.OnInitializeHealth.AddListener(InitializeHealthUI);
		IPlayerStatsProvider playerStats = dependencies.PlayerStats;
		if (playerStats != null && playerStats.MaxHealth > 0f)
		{
			InitializeHealthUI(playerStats);
		}
	}

	private void OnDestroy()
	{
		if (playerStatsEvents?.Events != null)
		{
			playerStatsEvents.Events.OnHealthChanged.RemoveListener(UpdateHealthUI);
			playerStatsEvents.Events.OnInitializeHealth.RemoveListener(InitializeHealthUI);
		}
	}

	private void UpdateHealthUI(float health, float shield, bool damaged)
	{
		if (base.gameObject.activeInHierarchy)
		{
			healthDisplayMethod?.Invoke(health, shield);
			Color color = (damaged ? damageColor : healColor);
			if (screenFlash != null)
			{
				screenFlash.Flash(color);
			}
		}
	}

	private void InitializeHealthUI(IPlayerStatsProvider playerStats)
	{
		if (healthSlider != null)
		{
			healthSlider.maxValue = playerStats.MaxHealth;
		}
		if (shieldSlider != null)
		{
			shieldSlider.maxValue = playerStats.MaxShield;
		}
		if (displayTotalHealth && numericHealthDisplay)
		{
			if (shieldTextDisplay != null)
			{
				shieldTextDisplay.gameObject.SetActive(value: false);
			}
			if (maxShieldDisplay != null)
			{
				maxShieldDisplay.gameObject.SetActive(value: false);
			}
		}
		if (maxHealthDisplay != null)
		{
			maxHealthDisplay.text = (displayTotalHealth ? (playerStats.MaxHealth + playerStats.MaxShield).ToString("F0") : playerStats.MaxHealth.ToString("F0"));
		}
		if (maxShieldDisplay != null && !displayTotalHealth)
		{
			maxShieldDisplay.text = playerStats.MaxShield.ToString("F0");
		}
		healthDisplayMethod?.Invoke(playerStats.Health, playerStats.Shield);
		if (playerStats.MaxShield == 0f && shieldSlider != null)
		{
			shieldSlider.gameObject.SetActive(value: false);
		}
	}

	private void BarHealthDisplayMethod(float health, float shield)
	{
		if (healthSlider != null)
		{
			healthSlider.value = health;
		}
		if (shieldSlider != null)
		{
			shieldSlider.value = shield;
		}
	}

	private void NumericHealthDisplayMethod(float health, float shield)
	{
		if (displayTotalHealth)
		{
			float num = health + shield;
			if (healthTextDisplay != null)
			{
				healthTextDisplay.text = ((num > 0f && num <= 1f) ? 1.ToString("F0") : num.ToString("F0"));
			}
			return;
		}
		if (healthTextDisplay != null)
		{
			healthTextDisplay.text = ((health > 0f && health <= 1f) ? 1.ToString("F0") : health.ToString("F0"));
		}
		if (shieldTextDisplay != null)
		{
			shieldTextDisplay.text = shield.ToString("F0");
		}
	}
}
