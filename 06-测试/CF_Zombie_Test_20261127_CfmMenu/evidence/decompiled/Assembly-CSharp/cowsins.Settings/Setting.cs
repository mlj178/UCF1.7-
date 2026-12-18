using System;
using System.Collections.Generic;

namespace cowsins.Settings;

public abstract class Setting<T> : ISetting<T>, ISetting
{
	private T _value;

	public string Key { get; private set; }

	public T DefaultValue { get; private set; }

	public T Value
	{
		get
		{
			return _value;
		}
		set
		{
			if (!EqualityComparer<T>.Default.Equals(_value, value))
			{
				_value = value;
				this.OnValueChanged?.Invoke(_value);
				Save();
				Apply();
			}
		}
	}

	public event Action<T> OnValueChanged;

	protected Setting(string key, T defaultValue)
	{
		Key = key;
		DefaultValue = defaultValue;
		_value = defaultValue;
	}

	public abstract void Save();

	public abstract void Load();

	public virtual void Apply()
	{
	}

	public virtual void Reset()
	{
		Value = DefaultValue;
	}
}
