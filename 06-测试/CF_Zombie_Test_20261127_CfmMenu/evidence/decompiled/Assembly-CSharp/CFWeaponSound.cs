using System;
using UnityEngine;

[Serializable]
public class CFWeaponSound
{
	public string field;

	public string symbol;

	public string resolution;

	public AudioClip[] clips;

	public AudioClip[] fmodClips;

	public string[] fmodEventPaths;

	public float innerRadius;

	public float outerRadius;

	public float myVolume = 1f;

	public float otherVolume = 1f;
}
