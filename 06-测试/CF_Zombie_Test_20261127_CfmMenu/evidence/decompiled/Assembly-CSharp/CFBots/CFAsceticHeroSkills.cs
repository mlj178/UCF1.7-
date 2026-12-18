using System;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1250)]
public sealed class CFAsceticHeroSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private CFAsceticHeroData data;

	private float expires;

	private GameObject shield;

	private int phase;

	public float ShieldHP { get; private set; }

	public bool Active => phase != 0;

	public bool Warning => phase == 2;

	public bool AdvancedShield { get; private set; }

	public int Explosions { get; private set; }

	public int Reflections { get; private set; }

	public int Phase => phase;

	public string ShieldEffect
	{
		get
		{
			if (!shield)
			{
				return "";
			}
			return shield.name;
		}
	}

	public CFAsceticHeroData Data => data;

	private bool Valid
	{
		get
		{
			if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.AsceticHero)
				{
					return actor.Mode.Fighting;
				}
			}
			return false;
		}
	}

	public void Initialize(CFNanoActor value)
	{
		actor = value;
		data = CFAsceticHeroData.Load();
		if (!data)
		{
			throw new InvalidOperationException("Missing Ascetic configuration");
		}
	}

	public void SetAdvancedShield(bool value)
	{
		AdvancedShield = value;
	}

	public bool UseShield()
	{
		if (!Valid || PauseMenu.isPaused || Active || Time.time < actor.SkillReadyAt || Time.time < actor.FrozenUntil || !CFNanoBotControls.AttacksAllowed(actor))
		{
			return false;
		}
		actor.SkillReadyAt = Time.time + data.cooldown;
		ShieldHP = 5000f;
		phase = 1;
		expires = Time.time + 2.5f;
		actor.ShieldUntil = 0f;
		CFNanoUnityPresentation.Play(actor, "AsceticHero_Shield_Start1", 1f);
		RefreshShield();
		CFNanoUnityPresentation.AsceticScreen(actor, blast: false);
		actor.PlaySound(data.startSound, 0.75f);
		Debug.Log("[Unity Nano4T] Ascetic phase1 shield=5000/2.5s");
		return true;
	}

	public float Absorb(float damage, CFNanoActor attacker)
	{
		if (!Valid || !Active)
		{
			return damage;
		}
		Advance();
		if (!Active)
		{
			return damage;
		}
		if (phase == 2)
		{
			return 0f;
		}
		ShieldHP = Mathf.Max(0f, ShieldHP - damage);
		if (AdvancedShield && (bool)attacker && attacker.Alive && attacker.Zombie && CFNanoBotControls.DamageAllowed(attacker, actor))
		{
			Reflections++;
			attacker.Hurt(damage * data.advancedReflect, actor, knife: false, head: false, actor.CurrentWeapon);
		}
		if (ShieldHP <= 0f)
		{
			Explode();
		}
		return 0f;
	}

	private void Advance()
	{
		if (!(Time.time < expires))
		{
			if (phase == 1)
			{
				phase = 2;
				ShieldHP = 0f;
				expires = Time.time + 2.5f;
				RefreshShield();
				CFNanoUnityPresentation.AsceticScreen(actor, blast: true);
				Debug.Log("[Unity Nano4T] Ascetic phase2 invincible=2.5s");
			}
			else if (phase == 2)
			{
				Explode();
			}
		}
	}

	private void Update()
	{
		if (!Valid)
		{
			if (Active || (bool)shield)
			{
				ResetState();
			}
		}
		else if (!PauseMenu.isPaused && Active)
		{
			Advance();
		}
	}

	private void RefreshShield()
	{
		if ((bool)shield)
		{
			shield.SetActive(value: false);
			UnityEngine.Object.Destroy(shield);
		}
		shield = (actor.IsPlayer ? null : CFNanoUnityPresentation.Play(actor, (phase == 1) ? "AsceticHero_Shield1" : "AsceticHero_Shield2", 2.5f));
	}

	public static CFHeroFxTimeline WorldTimeline(string name)
	{
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(name);
		if (cFHeroFxTimeline != null)
		{
			return new CFHeroFxTimeline
			{
				name = cFHeroFxTimeline.name,
				source = cFHeroFxTimeline.source,
				duration = cFHeroFxTimeline.duration,
				keys = cFHeroFxTimeline.keys.Select(delegate(CFHeroFxKey k)
				{
					CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
					cFHeroFxKey.attach = "";
					cFHeroFxKey.positionMode = 2;
					cFHeroFxKey.follow = true;
					cFHeroFxKey.sourceSocketOrientation = true;
					return cFHeroFxKey;
				}).ToArray()
			};
		}
		return null;
	}

	private void Explode()
	{
		if (phase == 0)
		{
			return;
		}
		phase = 0;
		ShieldHP = 0f;
		Explosions++;
		if ((bool)shield)
		{
			shield.SetActive(value: false);
			UnityEngine.Object.Destroy(shield);
		}
		shield = null;
		if (!Valid)
		{
			return;
		}
		GameObject gameObject = CFNanoUnityPresentation.Play(actor, "AsceticHero_Exp", 3f);
		if ((bool)gameObject)
		{
			gameObject.transform.localScale *= 2.5f;
			ParticleSystem[] componentsInChildren = gameObject.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				ParticleSystem.MainModule main = componentsInChildren[i].main;
				main.scalingMode = ParticleSystemScalingMode.Hierarchy;
			}
		}
		CFThrownDevice.PlaySoundAt(data.explosionSound, actor.transform.position + Vector3.up);
		CFNanoActor[] array = actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, actor.transform.position + Vector3.up) <= 15f && CFNanoBotControls.DamageAllowed(a, actor) && !Physics.Linecast(actor.transform.position + Vector3.up, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)).ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Hurt(4000f, actor, knife: false, head: false, actor.CurrentWeapon);
		}
		Debug.Log("[Unity Nano4T] Ascetic blast damage=4000 radius=15");
	}

	public void ResetState()
	{
		phase = 0;
		ShieldHP = 0f;
		if ((bool)shield)
		{
			shield.SetActive(value: false);
			UnityEngine.Object.Destroy(shield);
		}
		shield = null;
		AdvancedShield = false;
	}

	private void OnDisable()
	{
		ResetState();
	}
}
