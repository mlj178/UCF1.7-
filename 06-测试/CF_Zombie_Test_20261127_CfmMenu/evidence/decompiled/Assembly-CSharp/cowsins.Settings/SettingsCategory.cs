using System.Collections.Generic;
using UnityEngine;

namespace cowsins.Settings;

public abstract class SettingsCategory
{
	protected List<ISetting> settings = new List<ISetting>();

	public abstract string CategoryName { get; }

	public IReadOnlyList<ISetting> Settings => settings.AsReadOnly();

	public void SaveAll()
	{
		foreach (ISetting setting in settings)
		{
			setting.Save();
		}
		PlayerPrefs.Save();
	}

	public void LoadAll()
	{
		foreach (ISetting setting in settings)
		{
			setting.Load();
		}
	}

	public void ResetAll()
	{
		foreach (ISetting setting in settings)
		{
			setting.Reset();
		}
	}

	public void ApplyAll()
	{
		foreach (ISetting setting in settings)
		{
			setting.Apply();
		}
	}

	protected void RegisterSetting(ISetting setting)
	{
		settings.Add(setting);
	}
}
