using UnityEngine;

namespace CFBots;

public sealed class CFNanoCombatAudio : ScriptableObject
{
	public AudioClip[] terminator;

	public AudioClip[] grand;

	public AudioClip[] master;

	public AudioClip smokeSkill;

	public AudioClip cloakSkill;

	public AudioClip fakeRezen;

	public AudioClip masterCast;

	public AudioClip masterSkill;

	public AudioClip masterSkillHit;

	public AudioClip parasiteSelect;

	public AudioClip parasitePin;

	public AudioClip parasiteFire;

	public AudioClip parasiteExplosion;

	public AudioClip parasiteHeartbeat;

	private static CFNanoCombatAudio cached;

	public static CFNanoCombatAudio Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFNanoCombatAudio>("CFNanoCombatAudio");
		}
		return cached;
	}

	public AudioClip Swing(CFNanoActor actor, bool heavy, int combo)
	{
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		AudioClip[] array = ((heroProfile != null && heroProfile.kind == CFNanoHeroKind.MasterHumanHero) ? master : ((actor.ZombieStage?.resource == "Terminator") ? terminator : ((actor.ZombieStage?.resource == "GrandTerminator") ? grand : null)));
		if (array == null || array.Length < 3)
		{
			return null;
		}
		return array[heavy ? 2 : (Mathf.Abs(combo - 1) % 2)];
	}
}
