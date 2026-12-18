using UnityEngine;

namespace cowsins.Settings;

public class BoolSetting : Setting<bool>
{
	public BoolSetting(string key, bool defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Save()
	{
		PlayerPrefs.SetInt(base.Key, base.Value ? 1 : 0);
	}

	public override void Load()
	{
		base.Value = PlayerPrefs.GetInt(base.Key, base.DefaultValue ? 1 : 0) == 1;
	}
}
