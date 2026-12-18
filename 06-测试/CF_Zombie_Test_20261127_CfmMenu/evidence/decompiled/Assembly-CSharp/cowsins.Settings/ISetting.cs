using System;

namespace cowsins.Settings;

public interface ISetting
{
	string Key { get; }

	void Save();

	void Load();

	void Reset();

	void Apply();
}
public interface ISetting<T> : ISetting
{
	T Value { get; set; }

	T DefaultValue { get; }

	event Action<T> OnValueChanged;
}
