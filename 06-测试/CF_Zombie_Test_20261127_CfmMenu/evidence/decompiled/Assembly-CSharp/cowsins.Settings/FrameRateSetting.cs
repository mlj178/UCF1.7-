using UnityEngine;

namespace cowsins.Settings;

public class FrameRateSetting : IntSetting
{
	private static readonly int[] FrameRateOptions = new int[4] { 60, 120, 230, 300 };

	public FrameRateSetting(string key, int defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Apply()
	{
		if (base.Value >= 0 && base.Value < FrameRateOptions.Length)
		{
			Application.targetFrameRate = FrameRateOptions[base.Value];
		}
	}

	public override void Reset()
	{
		base.Value = FrameRateOptions.Length - 1;
	}

	public int GetCurrentFrameRate()
	{
		if (base.Value < 0 || base.Value >= FrameRateOptions.Length)
		{
			return 60;
		}
		return FrameRateOptions[base.Value];
	}
}
