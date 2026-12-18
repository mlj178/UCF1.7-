using UnityEngine;

namespace CFBots;

public class CFNanoNativeAssets : ScriptableObject
{
	public GameObject humanSupply;

	public GameObject zombieSupply;

	public GameObject termShield;

	public GameObject masterShield;

	public GameObject supplyShield;

	public GameObject fireballFx;

	public GameObject humanGauge;

	public GameObject finalBattle;

	public GameObject supplyTimer;

	public GameObject transformationFx;

	public GameObject debuffFx;

	public GameObject fireballImpact;

	public AudioClip maleDeath;

	public AudioClip femaleDeath;

	public AudioClip[] hulkSwings;

	public AudioClip[] hulkUpSwings;

	public AudioClip[] nurseSwings;

	public AudioClip[] nurseUpSwings;

	public AudioClip[] termSwings;

	public AudioClip[] masterSwings;

	public AudioClip speedSkill;

	public AudioClip masterDeath;

	public AudioClip masterImpact;

	public AudioClip termJump;

	public AudioClip maleBreath;

	public AudioClip femaleBreath;

	public Sprite humanSign;

	public Sprite zombieSign;

	public Sprite[] radar;

	public Texture2D slotOn;

	public Texture2D slotOff;

	public AudioClip[] countdown;

	public AudioClip[] appearMale;

	public AudioClip[] appearFemale;

	public AudioClip countdownFinish;

	public AudioClip drop;

	public AudioClip helicopter;

	public AudioClip pickup;

	public AudioClip heal;

	public AudioClip evolve2;

	public AudioClip evolve3;

	public AudioClip humanWin;

	public AudioClip zombieWin;

	public AudioClip termSkill;

	public AudioClip masterSkill;

	public AudioClip heroSkill;

	public AudioClip nurseSkill;

	private static CFNanoNativeAssets cached;

	public static CFNanoNativeAssets Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFNanoNativeAssets>("CFNanoNativeAssets");
		}
		return cached;
	}
}
