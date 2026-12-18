using System;
using UnityEngine;

namespace CFBots;

public class CFNezhaSkillAssets : ScriptableObject
{
	public AudioClip waveShot;

	public AudioClip waveImpact;

	public AudioClip selectNormal;

	public AudioClip selectBurning;

	public AudioClip combustionStart;

	public AudioClip[] normalSwings = Array.Empty<AudioClip>();

	public AudioClip[] burningSwings = Array.Empty<AudioClip>();

	private static CFNezhaSkillAssets cache;

	public static CFNezhaSkillAssets Load()
	{
		if (!cache)
		{
			return cache = Resources.Load<CFNezhaSkillAssets>("CFNezhaSkills");
		}
		return cache;
	}
}
