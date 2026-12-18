using UnityEngine;

namespace cowsins.Settings;

public class IntSetting : Setting<int>
{
	public IntSetting(string key, int defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Save()
	{
		PlayerPrefs.SetInt(base.Key, base.Value);
	}

	public override void Load()
	{
		base.Value = PlayerPrefs.GetInt(base.Key, base.DefaultValue);
	}
}
