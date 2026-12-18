using System;
using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public sealed class CFMasterHeroPresentation : MonoBehaviour
{
	private CFNativeWeaponPlayer native;

	private CFHeroFxPlayback idle;

	private readonly List<CFHeroFxPlayback> active = new List<CFHeroFxPlayback>();

	public int SkillsEmitted { get; private set; }

	private void OnEnable()
	{
		native = GetComponent<CFNativeWeaponPlayer>();
		native.AnimationCycleStarted += Cycle;
		native.SourceEvent += Key;
	}

	private void StopIdle()
	{
		if ((bool)idle)
		{
			idle.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(idle.gameObject);
		}
		idle = null;
	}

	private void Play(string name, bool loop = false)
	{
		CFHeroFxPlayback cFHeroFxPlayback = CFBladeHeroFx.Play(name, base.transform);
		if ((bool)cFHeroFxPlayback)
		{
			cFHeroFxPlayback.repeat = loop;
			if (loop)
			{
				idle = cFHeroFxPlayback;
				cFHeroFxPlayback.gameObject.AddComponent<CFMasterSwordAuraFit>();
			}
			else
			{
				cFHeroFxPlayback.gameObject.AddComponent<CFMasterTrailClarity>();
			}
			active.RemoveAll((CFHeroFxPlayback f) => !f);
			active.Add(cFHeroFxPlayback);
		}
	}

	private void Cycle(string name)
	{
		CFNanoUnityRigEffects component = GetComponent<CFNanoUnityRigEffects>();
		if ((object)component != null && component.OwnsMasterEffects)
		{
			StopIdle();
			return;
		}
		if (!idle)
		{
			Play("pv_n_bualKukri_idle", loop: true);
		}
		switch (name.ToLowerInvariant())
		{
		case "combo_1":
			Play("pv_n_bualKukri_trail_01");
			break;
		case "combo_2":
			Play("pv_n_bualKukri_trail_02");
			break;
		case "bigshot":
			Play("pv_n_bualKukri_bigshot");
			break;
		case "run":
			break;
		}
	}

	private void Key(string key)
	{
		if (key != null && key.StartsWith("slashskill", StringComparison.OrdinalIgnoreCase))
		{
			if (key.Length > 10 && char.IsDigit(key[10]))
			{
				_ = key[10];
			}
			SkillsEmitted++;
		}
	}

	private void OnDisable()
	{
		if ((bool)native)
		{
			native.AnimationCycleStarted -= Cycle;
			native.SourceEvent -= Key;
		}
		StopIdle();
		foreach (CFHeroFxPlayback item in active)
		{
			if ((bool)item)
			{
				item.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(item.gameObject);
			}
		}
		active.Clear();
	}
}
