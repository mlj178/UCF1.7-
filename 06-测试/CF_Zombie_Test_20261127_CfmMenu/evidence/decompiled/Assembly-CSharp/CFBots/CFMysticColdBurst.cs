using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFMysticColdBurst
{
	public static CFHeroFxPlayback Play(CFNanoActor owner, Vector3 point)
	{
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find("3rd_n_mystic_hero_ice_grenade_v2");
		if (cFHeroFxTimeline == null || !owner)
		{
			return null;
		}
		GameObject gameObject = new GameObject("Mystic cold detonation");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = point;
		CFHeroFxKey[] keys = cFHeroFxTimeline.keys.Where((CFHeroFxKey k) => k.kind == "ParticleSystem" || k.kind == "Sprite" || ((bool)k.model && k.model.name.Contains("STONE_07"))).Select(delegate(CFHeroFxKey k)
		{
			CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
			cFHeroFxKey.attach = "";
			cFHeroFxKey.positionMode = 0;
			cFHeroFxKey.offset = Vector3.zero;
			cFHeroFxKey.start = 0f;
			cFHeroFxKey.end = 0.45f;
			cFHeroFxKey.follow = false;
			cFHeroFxKey.lifeMin = Mathf.Min(cFHeroFxKey.lifeMin, 0.5f);
			cFHeroFxKey.lifeMax = Mathf.Min(cFHeroFxKey.lifeMax, 0.8f);
			return cFHeroFxKey;
		}).ToArray();
		CFHeroFxPlayback result = CFHeroFxPlayback.Play(new CFHeroFxTimeline
		{
			name = "Mystic source cold blast",
			duration = 0.6f,
			presentationAdapted = true,
			keys = keys
		}, gameObject.transform);
		Object.Destroy(gameObject, 2f);
		return result;
	}
}
