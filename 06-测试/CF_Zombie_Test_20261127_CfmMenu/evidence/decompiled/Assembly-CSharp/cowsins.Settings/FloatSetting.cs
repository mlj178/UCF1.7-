using UnityEngine;

namespace cowsins.Settings;

public class FloatSetting : Setting<float>
{
	public FloatSetting(string key, float defaultValue)
		: base(key, defaultValue)
	{
	}

	public override void Save()
	{
		PlayerPrefs.SetFloat(base.Key, base.Value);
	}

	public override void Load()
	{
		base.Value = PlayerPrefs.GetFloat(base.Key, base.DefaultValue);
	}
}
