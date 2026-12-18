using UnityEngine;

namespace cowsins.Settings;

public class StringSetting : Setting<string>
{
	public StringSetting(string key, string defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Save()
	{
		PlayerPrefs.SetString(base.Key, base.Value);
	}

	public override void Load()
	{
		base.Value = PlayerPrefs.GetString(base.Key, base.DefaultValue);
	}
}
