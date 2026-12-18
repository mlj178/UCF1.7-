using System;
using UnityEngine;

[Serializable]
public class CFFxKey
{
	public string kind;

	public string reference;

	public string linkNode;

	public int id;

	public int linkID;

	public int repeats;

	public bool linked;

	public float start;

	public float end;

	public CFFxProperty[] properties;

	public CFFxProperty Property(string name)
	{
		return Array.Find(properties, (CFFxProperty p) => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
	}

	public float Number(string name, float fallback = 0f)
	{
		CFFxProperty cFFxProperty = Property(name);
		if (cFFxProperty?.numbers == null || cFFxProperty.numbers.Length == 0)
		{
			return fallback;
		}
		return cFFxProperty.numbers[0];
	}

	public string Text(string name, string fallback = "")
	{
		return Property(name)?.text ?? fallback;
	}

	public int Combo(string name, int fallback = 0)
	{
		if (!int.TryParse(Text(name).Split(',')[0], out var result))
		{
			return fallback;
		}
		return result;
	}

	public Vector3 Vector(string name, Vector3 fallback)
	{
		float[] array = Property(name)?.numbers;
		if (array == null || array.Length < 3)
		{
			return fallback;
		}
		return new Vector3(array[0], array[1], array[2]);
	}
}
