using UnityEngine;

namespace CFBots;

public sealed class CFAsceticFxFollow : MonoBehaviour
{
	public CFNanoActor actor;

	private void LateUpdate()
	{
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.AsceticHero)
			{
				base.transform.position = actor.transform.position + Vector3.up * 1.05f;
				return;
			}
		}
		Object.Destroy(base.gameObject);
	}
}
