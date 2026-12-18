using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFGhostBladePresentation : MonoBehaviour
{
	private CFNativeWeaponPlayer native;

	private readonly List<CFHeroFxPlayback> active = new List<CFHeroFxPlayback>();

	public int Started { get; private set; }

	public string LastEffect { get; private set; }

	private void OnEnable()
	{
		native = GetComponent<CFNativeWeaponPlayer>();
		if ((bool)native)
		{
			native.AnimationCycleStarted += Cycle;
			native.SourceEvent += Cue;
		}
	}

	public void Emit(string name)
	{
		CFNanoUnityRigEffects component = GetComponent<CFNanoUnityRigEffects>();
		if ((bool)component && component.OwnsSourceEvents && (bool)native && CFNanoUnityHeroEvents.Load().events.Any((CFNanoUnityHeroEvents.Event e) => e.model == "GhostBlade" && string.Equals(e.clip, native.currentAnimation, StringComparison.OrdinalIgnoreCase)))
		{
			return;
		}
		CFHeroFxPlayback cFHeroFxPlayback = CFBladeHeroFx.Play(name, base.transform);
		if ((bool)cFHeroFxPlayback)
		{
			active.RemoveAll((CFHeroFxPlayback x) => !x);
			active.Add(cFHeroFxPlayback);
			Started++;
			LastEffect = name;
		}
	}

	private void Cue(string payload)
	{
		if ((bool)native)
		{
			string text = native.currentAnimation switch
			{
				"btlbigshot_2" => "GhostCounterEnd", 
				"btlbigshot_0" => "GhostCounterStart", 
				"btldefense_hit" => "GhostDefenseHit", 
				"btldefense_0" => "GhostDefenseEnter", 
				"change_02" => "GhostFormOut", 
				"change_01" => "GhostFormIn", 
				_ => null, 
			};
			if ((text != null && !string.IsNullOrEmpty(payload) && payload.StartsWith("Weapon", StringComparison.OrdinalIgnoreCase)) || (text == "GhostDefenseEnter" && payload.StartsWith("Grenade", StringComparison.OrdinalIgnoreCase)))
			{
				GetComponent<CFWeaponSoundPlayer>()?.PlayRole(text);
			}
		}
	}

	private void Cycle(string clip)
	{
		if (clip.StartsWith("btldash", StringComparison.OrdinalIgnoreCase))
		{
			GetComponent<CFWeaponSoundPlayer>()?.PlayRole("GhostDash");
		}
		switch (clip.ToLowerInvariant())
		{
		case "combo_1":
		case "combo_2":
			Emit("pv_n_ghostblade_attack_01");
			return;
		case "combo_1_a":
			Emit("pv_n_ghostblade_combo_01");
			return;
		case "bigshot":
			Emit("pv_n_ghostblade_bigshot_01");
			return;
		case "btlbigshot_0":
			Emit("pv_n_ghostblade_oneshine_start");
			Emit("pv_n_ghostblade_bigshot_01");
			return;
		case "btldefense_0":
			Emit("pv_n_ghostblade_defense_01");
			return;
		case "btldefense_hit":
			Emit("pv_n_ghostblade_shield_01");
			return;
		case "select":
			return;
		}
		if (clip.StartsWith("btldash", StringComparison.OrdinalIgnoreCase))
		{
			Emit("pv_n_ghostblade_dash_01");
		}
	}

	public static void World(CFNanoActor actor, string action)
	{
		if ((bool)actor && !actor.IsPlayer && (bool)actor.Visual)
		{
			string text = ((!(action == "attack")) ? ((action == "heavy") ? "bigshot_01" : null) : (actor.HeroRuntime.BattleForm ? "combo_01" : "attack_01"));
			if (text != null)
			{
				CFBladeHeroFx.Play("3rd_n_ghostblade_" + text, actor.Visual.transform, actor);
			}
		}
	}

	private void OnDisable()
	{
		if ((bool)native)
		{
			native.AnimationCycleStarted -= Cycle;
			native.SourceEvent -= Cue;
		}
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
