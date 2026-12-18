using System;
using UnityEngine;

[Serializable]
public class CFNativeField
{
	public string name;

	[TextArea]
	public string[] values;
}
