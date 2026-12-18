using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityScreen : MonoBehaviour
{
	private CFNanoActor actor;

	private RawImage image;

	private float clock;

	private float halfDuration;

	public void Initialize(CFNanoActor a, RawImage target, float rate)
	{
		actor = a;
		image = target;
		halfDuration = rate;
		image.color = new Color(1f, 1f, 1f, 0f);
	}

	private void Update()
	{
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.AsceticHero && actor.Mode.Fighting)
			{
				if (!PauseMenu.isPaused)
				{
					clock += Time.deltaTime;
					if (clock >= halfDuration * 2f)
					{
						Object.Destroy(base.gameObject);
						return;
					}
					image.uvRect = new Rect(0f, 0f, 1f, 1f);
					image.color = new Color(1f, 1f, 1f, (clock < halfDuration) ? (clock / halfDuration) : (2f - clock / halfDuration));
				}
				return;
			}
		}
		Object.Destroy(base.gameObject);
	}
}
