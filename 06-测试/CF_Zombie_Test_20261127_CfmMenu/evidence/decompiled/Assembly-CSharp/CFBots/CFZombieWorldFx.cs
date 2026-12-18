using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFZombieWorldFx
{
	private static CFHeroFxLibrary library;

	private static ResourceRequest loading;

	public static IEnumerator Preload()
	{
		if (!library)
		{
			if (loading == null)
			{
				loading = Resources.LoadAsync<CFHeroFxLibrary>("CFZombieFX");
			}
			yield return loading;
			library = loading.asset as CFHeroFxLibrary;
			loading = null;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		library = null;
		loading = null;
	}

	public static Vector3 ProjectileOrigin(CFNanoActor owner, Vector3 forward)
	{
		Vector3 projectileEye = owner.ProjectileEye;
		if (Physics.Raycast(projectileEye, forward, out var hitInfo, 0.55f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return hitInfo.point - forward * 0.12f;
		}
		return projectileEye + forward * 0.4f;
	}

	public static CFHeroFxTimeline Find(string name)
	{
		if (!library)
		{
			library = Resources.Load<CFHeroFxLibrary>("CFZombieFX");
		}
		if (!library)
		{
			return null;
		}
		return library.Find(name);
	}

	public static GameObject Play(CFNanoActor owner, string name, Vector3 point, float lifetime = 0f, bool repeat = false, Transform follow = null, float playbackRate = 1f)
	{
		CFHeroFxTimeline cFHeroFxTimeline = Find(name);
		if (cFHeroFxTimeline == null)
		{
			return null;
		}
		GameObject gameObject = new GameObject("CF Zombie FX " + name);
		gameObject.transform.SetParent(follow ? follow : owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = point;
		if (follow == owner.transform && (bool)owner.Visual)
		{
			foreach (string socketName in (from k in cFHeroFxTimeline.keys
				where k.positionMode >= 3 && !string.IsNullOrWhiteSpace(k.attach)
				select k.attach.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				Transform transform = owner.Visual.GetComponentsInChildren<Transform>().FirstOrDefault((Transform t) => t.name.Equals(socketName, StringComparison.OrdinalIgnoreCase));
				if ((bool)transform)
				{
					GameObject gameObject2 = new GameObject(socketName);
					gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
					gameObject2.transform.SetPositionAndRotation(transform.position, transform.rotation);
					gameObject2.AddComponent<CFZombieFxSocket>().target = transform;
				}
			}
		}
		CFHeroFxPlayback.Play(cFHeroFxTimeline, gameObject.transform, repeat, playbackRate);
		UnityEngine.Object.Destroy(gameObject, (lifetime > 0f) ? lifetime : Mathf.Max(0.1f, cFHeroFxTimeline.duration + 1f));
		return gameObject;
	}
}
