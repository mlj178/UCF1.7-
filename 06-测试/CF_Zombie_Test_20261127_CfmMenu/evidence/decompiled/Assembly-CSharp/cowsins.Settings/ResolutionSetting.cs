using UnityEngine;

namespace cowsins.Settings;

public class ResolutionSetting : IntSetting
{
	private Resolution[] availableResolutions;

	private BoolSetting fullscreenSetting;

	public ResolutionSetting(string key, int defaultValue, BoolSetting fullscreenSetting)
		: base(key, defaultValue)
	{
		this.fullscreenSetting = fullscreenSetting;
		availableResolutions = Screen.resolutions;
		if (defaultValue < 0 || defaultValue >= availableResolutions.Length)
		{
			base.Value = availableResolutions.Length - 1;
		}
	}

	public Resolution[] GetAvailableResolutions()
	{
		return availableResolutions;
	}

	public override void Save()
	{
		base.Save();
		if (base.Value >= 0 && base.Value < availableResolutions.Length)
		{
			Resolution resolution = availableResolutions[base.Value];
			PlayerPrefs.SetInt(base.Key + "_width", resolution.width);
			PlayerPrefs.SetInt(base.Key + "_height", resolution.height);
			PlayerPrefs.SetInt(base.Key + "_refreshNumerator", (int)resolution.refreshRateRatio.numerator);
			PlayerPrefs.SetInt(base.Key + "_refreshDenominator", (int)resolution.refreshRateRatio.denominator);
		}
	}

	public override void Load()
	{
		int num = PlayerPrefs.GetInt(base.Key + "_width", -1);
		int num2 = PlayerPrefs.GetInt(base.Key + "_height", -1);
		if (num != -1 && num2 != -1 && availableResolutions.Length != 0)
		{
			for (int i = 0; i < availableResolutions.Length; i++)
			{
				if (availableResolutions[i].width == num && availableResolutions[i].height == num2)
				{
					base.Value = i;
					return;
				}
			}
		}
		base.Load();
		if (availableResolutions.Length != 0)
		{
			base.Value = Mathf.Clamp(base.Value, 0, availableResolutions.Length - 1);
		}
		else
		{
			base.Value = -1;
		}
	}

	public override void Apply()
	{
		if (base.Value >= 0 && base.Value < availableResolutions.Length)
		{
			Resolution resolution = availableResolutions[base.Value];
			Screen.SetResolution(resolution.width, resolution.height, fullscreenSetting.Value);
		}
	}
}
