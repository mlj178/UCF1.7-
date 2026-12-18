using System;
using UnityEngine;

namespace cowsins;

public class Identifiable : MonoBehaviour
{
	[SerializeField]
	[HideInInspector]
	protected string uniqueID;

	public string UniqueIDValue
	{
		get
		{
			if (string.IsNullOrEmpty(uniqueID))
			{
				GenerateUniqueID();
			}
			return uniqueID;
		}
	}

	public void GenerateUniqueID()
	{
		uniqueID = Guid.NewGuid().ToString();
	}

	public void ReplaceUniqueID(string newUniqueID)
	{
		uniqueID = newUniqueID;
	}

	public static Identifiable FindByID(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		Identifiable[] array = UnityEngine.Object.FindObjectsOfType<Identifiable>();
		foreach (Identifiable identifiable in array)
		{
			if (identifiable.UniqueIDValue == id)
			{
				return identifiable;
			}
		}
		return null;
	}
}
