using UnityEngine;

namespace CFBots;

public sealed class CFAsceticHeroData : ScriptableObject
{
	public float capacity = 7000f;

	public float duration = 5f;

	public float cooldown = 12f;

	public float warningTime = 1.5f;

	public float warningAmount = 3000f;

	public float blastDamage = 2500f;

	public float blastRadius = 13f;

	public float advancedReflect = 0.7f;

	public AudioClip startSound;

	public AudioClip explosionSound;

	public AudioClip selectSound;

	public AudioClip deathSound;

	public AudioClip lightSound;

	public AudioClip heavySound;

	public static CFAsceticHeroData Load()
	{
		return Resources.Load<CFAsceticHeroData>("CFAsceticHeroData");
	}
}
