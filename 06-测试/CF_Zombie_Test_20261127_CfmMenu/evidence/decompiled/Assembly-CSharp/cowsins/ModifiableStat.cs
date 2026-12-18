using System;
using System.Collections.Generic;

namespace cowsins;

public class ModifiableStat
{
	private float _baseValue;

	private float _lastCalculatedValue;

	private bool _isDirty = true;

	private readonly List<StatModifier> _statModifiers;

	public IReadOnlyList<StatModifier> StatModifiers => _statModifiers;

	public float BaseValue
	{
		get
		{
			return _baseValue;
		}
		set
		{
			_baseValue = value;
			_isDirty = true;
		}
	}

	public float Value
	{
		get
		{
			if (!_isDirty)
			{
				return _lastCalculatedValue;
			}
			_lastCalculatedValue = CalculateFinalValue();
			_isDirty = false;
			return _lastCalculatedValue;
		}
	}

	public ModifiableStat(float baseValue)
	{
		_baseValue = baseValue;
		_statModifiers = new List<StatModifier>();
	}

	public void AddModifier(StatModifier modifier)
	{
		_statModifiers.Add(modifier);
		_isDirty = true;
	}

	public bool RemoveModifierFromSource(object source)
	{
		bool num = _statModifiers.RemoveAll((StatModifier mod) => mod.Source == source) > 0;
		if (num)
		{
			_isDirty = true;
		}
		return num;
	}

	private float CalculateFinalValue()
	{
		float num = _baseValue;
		float num2 = 0f;
		foreach (StatModifier statModifier in _statModifiers)
		{
			switch (statModifier.Type)
			{
			case StatModifierType.Additive:
				num += statModifier.Value;
				break;
			case StatModifierType.Multiplicative:
				num2 += statModifier.Value;
				break;
			default:
				throw new ArgumentOutOfRangeException();
			}
		}
		return num * (1f + num2);
	}
}
