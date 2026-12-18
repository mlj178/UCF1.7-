using System;
using UnityEngine;

[Serializable]
public class CFSourceAnimation
{
	public string name;

	public int interpolationMs;

	public int[] times;

	public string[] events;

	public Vector3 translation;

	public CFSourceChannel[] channels;
}
