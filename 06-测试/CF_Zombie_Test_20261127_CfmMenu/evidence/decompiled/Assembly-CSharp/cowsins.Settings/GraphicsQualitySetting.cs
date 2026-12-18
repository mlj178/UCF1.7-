using UnityEngine;

namespace cowsins.Settings;

public class GraphicsQualitySetting : IntSetting
{
	public GraphicsQualitySetting(string key, int defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Apply()
	{
		QualitySettings.SetQualityLevel(base.Value);
	}
}
