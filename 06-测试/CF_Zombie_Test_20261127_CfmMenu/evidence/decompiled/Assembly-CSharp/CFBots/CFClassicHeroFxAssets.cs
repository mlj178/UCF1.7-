using UnityEngine;

namespace CFBots;

public class CFClassicHeroFxAssets : ScriptableObject
{
	public Material smoke;

	public Material axeTrail;

	public AudioClip launcherShot;

	public AudioClip axeSelect;

	public AudioClip axeHit;

	public static CFClassicHeroFxAssets Load()
	{
		return Resources.Load<CFClassicHeroFxAssets>("CFClassicHeroFX");
	}
}
