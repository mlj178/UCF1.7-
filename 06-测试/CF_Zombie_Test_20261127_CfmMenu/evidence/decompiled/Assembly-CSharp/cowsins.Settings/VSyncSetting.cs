using UnityEngine;

namespace cowsins.Settings;

public class VSyncSetting : BoolSetting
{
	public VSyncSetting(string key, bool defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Apply()
	{
		QualitySettings.vSyncCount = (base.Value ? 1 : 0);
	}
}
