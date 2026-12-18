using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins.Settings.UI;

public class SettingsMenuController : MonoBehaviour
{
	[Header("Graphics")]
	[SerializeField]
	private ToggleSettingUI fullscreenToggle;

	[SerializeField]
	private TMP_Dropdown resolutionDropdown;

	[SerializeField]
	private DropdownSettingUI frameRateDropdown;

	[SerializeField]
	private ToggleSettingUI vsyncToggle;

	[SerializeField]
	private DropdownSettingUI qualityDropdown;

	[Header("Audio")]
	[SerializeField]
	private SliderSettingUI masterVolumeSlider;

	[Header("Controls")]
	[SerializeField]
	private SliderSettingUI mouseSensXSlider;

	[SerializeField]
	private SliderSettingUI mouseSensYSlider;

	[SerializeField]
	private SliderSettingUI controllerSensXSlider;

	[SerializeField]
	private SliderSettingUI controllerSensYSlider;

	[SerializeField]
	private ToggleSettingUI invertYToggle;

	[SerializeField]
	private ToggleSettingUI invertYControllerToggle;

	[Header("Buttons")]
	[SerializeField]
	private Button resetButton;

	private GameSettingsManager settingsManager;

	private void Start()
	{
		settingsManager = GameSettingsManager.Instance;
		if (settingsManager == null)
		{
			Debug.LogError("GameSettingsManager instance not found!");
			return;
		}
		InitializeUI();
		BindSettings();
		SetupButtons();
	}

	private void InitializeUI()
	{
		PopulateResolutionDropdown();
	}

	private void BindSettings()
	{
		fullscreenToggle?.Bind(settingsManager.Graphics.Fullscreen);
		frameRateDropdown?.Bind(settingsManager.Graphics.FrameRate);
		vsyncToggle?.Bind(settingsManager.Graphics.VSync);
		qualityDropdown?.Bind(settingsManager.Graphics.Quality);
		if (resolutionDropdown != null)
		{
			resolutionDropdown.value = settingsManager.Graphics.Resolution.Value;
			resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
		}
		masterVolumeSlider?.Bind(settingsManager.Audio.MasterVolume);
		mouseSensXSlider?.Bind(settingsManager.Controls.MouseSensitivityX);
		mouseSensYSlider?.Bind(settingsManager.Controls.MouseSensitivityY);
		controllerSensXSlider?.Bind(settingsManager.Controls.ControllerSensitivityX);
		controllerSensYSlider?.Bind(settingsManager.Controls.ControllerSensitivityY);
		invertYToggle?.Bind(settingsManager.Controls.InvertY);
		invertYControllerToggle?.Bind(settingsManager.Controls.InvertYController);
	}

	private void PopulateResolutionDropdown()
	{
		if (!(resolutionDropdown == null))
		{
			resolutionDropdown.ClearOptions();
			Resolution[] availableResolutions = settingsManager.Graphics.Resolution.GetAvailableResolutions();
			List<string> list = new List<string>();
			Resolution[] array = availableResolutions;
			for (int i = 0; i < array.Length; i++)
			{
				Resolution resolution = array[i];
				float num = (float)resolution.refreshRateRatio.numerator / (float)resolution.refreshRateRatio.denominator;
				list.Add($"{resolution.width} x {resolution.height} @ {num:F2}Hz");
			}
			resolutionDropdown.AddOptions(list);
			resolutionDropdown.value = settingsManager.Graphics.Resolution.Value;
			resolutionDropdown.RefreshShownValue();
		}
	}

	private void OnResolutionChanged(int value)
	{
		settingsManager.Graphics.Resolution.Value = value;
	}

	private void SetupButtons()
	{
		if (resetButton != null)
		{
			resetButton.onClick.AddListener(OnResetClicked);
		}
	}

	private void OnResetClicked()
	{
		settingsManager.ResetAllSettings();
		InputRebindingService.ResetAllBindings();
	}

	private void OnDestroy()
	{
		if (resolutionDropdown != null)
		{
			resolutionDropdown.onValueChanged.RemoveListener(OnResolutionChanged);
		}
		if (resetButton != null)
		{
			resetButton.onClick.RemoveListener(OnResetClicked);
		}
	}
}
