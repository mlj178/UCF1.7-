using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFBladeHeroFx
{
	public static CFHeroFxPlayback Play(string name, Transform root, CFNanoActor world = null)
	{
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(name);
		if (cFHeroFxTimeline == null || !root)
		{
			return null;
		}
		Transform transform = root;
		if ((bool)world && (bool)Camera.main && Vector3.Distance(root.position, Camera.main.transform.position) > 35f)
		{
			return null;
		}
		if ((bool)world)
		{
			GameObject gameObject = new GameObject("CF blade world FX frame");
			gameObject.transform.SetParent(world.Mode.transform, worldPositionStays: false);
			gameObject.AddComponent<CFBladeFxFollow>().target = root;
			gameObject.transform.SetPositionAndRotation(root.position, root.rotation);
			transform = gameObject.transform;
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			var array = new[]
			{
				new
				{
					alias = "M-bone",
					bone = "M-bone"
				},
				new
				{
					alias = "righthand-weapo",
					bone = "M-bone R Hand"
				},
				new
				{
					alias = "lefthand-weapo",
					bone = "M-bone L Hand"
				},
				new
				{
					alias = "effect01",
					bone = "M-bone R Hand"
				}
			};
			foreach (var spec in array)
			{
				Transform transform2 = componentsInChildren.FirstOrDefault((Transform t) => string.Equals(t.name, spec.alias, StringComparison.OrdinalIgnoreCase) || string.Equals(t.name, "Socket_" + spec.alias, StringComparison.OrdinalIgnoreCase)) ?? componentsInChildren.FirstOrDefault((Transform t) => t.name == spec.bone) ?? root;
				Transform transform3 = new GameObject(spec.alias).transform;
				transform3.SetParent(transform, worldPositionStays: false);
				transform3.SetPositionAndRotation(transform2.position, transform2.rotation);
				transform3.gameObject.AddComponent<CFBladeFxFollow>().target = transform2;
			}
			UnityEngine.Object.Destroy(gameObject, cFHeroFxTimeline.duration + 4f);
		}
		CFHeroFxKey[] array2 = cFHeroFxTimeline.keys.Where((CFHeroFxKey k) => k.end > k.start && (!(name == "pv_n_ghostblade_attack_01") || !k.model || k.model.name.IndexOf("GUNSHOT3", StringComparison.OrdinalIgnoreCase) < 0)).Select(delegate(CFHeroFxKey k)
		{
			CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
			cFHeroFxKey.sourceSocketOrientation = true;
			if (!world && (cFHeroFxKey.attach == "Scene" || cFHeroFxKey.attach == "M-bone"))
			{
				cFHeroFxKey.attach = "";
				cFHeroFxKey.positionMode = 2;
			}
			return cFHeroFxKey;
		}).ToArray();
		CFHeroFxPlayback cFHeroFxPlayback = CFHeroFxPlayback.Play(new CFHeroFxTimeline
		{
			name = cFHeroFxTimeline.name,
			source = cFHeroFxTimeline.source,
			duration = ((name == "pv_n_ghostblade_attack_01") ? array2.Max((CFHeroFxKey k) => k.end) : cFHeroFxTimeline.duration),
			keys = array2
		}, transform);
		if (!world && (bool)cFHeroFxPlayback)
		{
			CFNativeWeaponPlayer component = root.GetComponent<CFNativeWeaponPlayer>();
			if ((bool)component)
			{
				cFHeroFxPlayback.playbackRate = Mathf.Max(0.01f, component.speed);
			}
		}
		if (!world && (bool)cFHeroFxPlayback && (name.Contains("trail") || name.Contains("combo") || name.Contains("attack") || name.Contains("bigshot") || name.Contains("dash")))
		{
			cFHeroFxPlayback.gameObject.AddComponent<CFBladeHeroPVFit>();
		}
		return cFHeroFxPlayback;
	}
}
