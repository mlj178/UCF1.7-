using System.Linq;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1900)]
public sealed class CFMysticIcePrison : MonoBehaviour
{
	private CFNanoActor actor;

	private CFCharacterPlayer pose;

	private bool wasPlaying;

	private Transform frame;

	private CFHeroFxPlayback effect;

	private string effectName = "3rd_n_mystic_hero_ice_grenade_v2";

	private float originHeight = 1f;

	public CFHeroFxPlayback Effect => effect;

	public static void Apply(CFNanoActor target, float seconds, string name = "3rd_n_mystic_hero_ice_grenade_v2", float height = 1f)
	{
		target.FrozenUntil = Mathf.Max(target.FrozenUntil, Time.time + seconds);
		CFMysticIcePrison cFMysticIcePrison = target.GetComponent<CFMysticIcePrison>();
		if (!cFMysticIcePrison)
		{
			cFMysticIcePrison = target.gameObject.AddComponent<CFMysticIcePrison>();
			cFMysticIcePrison.actor = target;
		}
		if (cFMysticIcePrison.effectName != name && (bool)cFMysticIcePrison.effect)
		{
			cFMysticIcePrison.effect.gameObject.SetActive(value: false);
			Object.Destroy(cFMysticIcePrison.effect.gameObject);
			cFMysticIcePrison.effect = null;
		}
		cFMysticIcePrison.effectName = name;
		cFMysticIcePrison.originHeight = height;
		cFMysticIcePrison.EnsureEffect();
	}

	private void EnsureEffect()
	{
		if (!actor.Visual)
		{
			return;
		}
		CFCharacterPlayer component = actor.Visual.GetComponent<CFCharacterPlayer>();
		if (component != pose)
		{
			if ((bool)pose)
			{
				pose.playAutomatically = wasPlaying;
			}
			pose = component;
			if ((bool)pose)
			{
				wasPlaying = pose.playAutomatically;
			}
		}
		if ((bool)pose)
		{
			pose.playAutomatically = false;
		}
		if ((bool)effect)
		{
			return;
		}
		if (!frame)
		{
			frame = new GameObject("Mystic ice prison at victim").transform;
			frame.SetParent(actor.Mode.transform, worldPositionStays: false);
		}
		Position();
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(effectName);
		if (cFHeroFxTimeline != null)
		{
			CFHeroFxKey[] keys = cFHeroFxTimeline.keys.Select(delegate(CFHeroFxKey k)
			{
				CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
				cFHeroFxKey.follow = true;
				cFHeroFxKey.attach = "";
				cFHeroFxKey.positionMode = 2;
				cFHeroFxKey.sourceSocketOrientation = true;
				return cFHeroFxKey;
			}).ToArray();
			effect = CFHeroFxPlayback.Play(new CFHeroFxTimeline
			{
				name = cFHeroFxTimeline.name,
				source = cFHeroFxTimeline.source,
				duration = cFHeroFxTimeline.duration,
				keys = keys
			}, frame, loop: true);
		}
	}

	private void Position()
	{
		float y = actor.transform.position.y;
		CapsuleCollider component = actor.GetComponent<CapsuleCollider>();
		if ((bool)component)
		{
			y = component.bounds.min.y;
		}
		frame.SetPositionAndRotation(new Vector3(actor.transform.position.x, y + originHeight, actor.transform.position.z), Quaternion.identity);
	}

	private void LateUpdate()
	{
		if (!actor || !actor.Alive || !actor.Zombie || Time.time >= actor.FrozenUntil)
		{
			if ((bool)actor && (!actor.Alive || !actor.Zombie))
			{
				actor.FrozenUntil = 0f;
			}
			Object.Destroy(this);
		}
		else
		{
			EnsureEffect();
			if ((bool)frame)
			{
				Position();
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)pose)
		{
			pose.playAutomatically = wasPlaying;
		}
		if ((bool)frame)
		{
			frame.gameObject.SetActive(value: false);
			Object.Destroy(frame.gameObject);
		}
	}
}
