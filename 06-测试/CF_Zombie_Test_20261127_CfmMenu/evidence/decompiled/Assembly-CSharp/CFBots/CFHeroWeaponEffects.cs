using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public class CFHeroWeaponEffects : MonoBehaviour
{
	public CFNanoHeroKind hero;

	private CFHeroFxPlayback nezhaCharge;

	private bool nezhaBurning;

	private string pendingEffect;

	private string pendingClip;

	private CFNativeWeaponPlayer player;

	private CFHeroFxLibrary lib;

	private readonly List<CFHeroFxPlayback> running = new List<CFHeroFxPlayback>();

	public int EventEffectsStarted { get; private set; }

	public string LastEventEffect { get; private set; }

	public bool NezhaChargeLoopActive
	{
		get
		{
			if ((bool)nezhaCharge)
			{
				return nezhaCharge.repeat;
			}
			return false;
		}
	}

	private void OnEnable()
	{
		if (hero == CFNanoHeroKind.MasterHumanHero && !GetComponent<CFMasterBladeEnergy>())
		{
			base.gameObject.AddComponent<CFMasterBladeEnergy>();
		}
		if (hero == CFNanoHeroKind.MasterHumanHero && !GetComponent<CFMasterHeroPresentation>())
		{
			base.gameObject.AddComponent<CFMasterHeroPresentation>();
		}
		if (hero == CFNanoHeroKind.DevilHunter && !GetComponent<CFDevilHunterPresentation>())
		{
			base.gameObject.AddComponent<CFDevilHunterPresentation>();
		}
		if (hero == CFNanoHeroKind.GhostBlade && !GetComponent<CFGhostBladePresentation>())
		{
			base.gameObject.AddComponent<CFGhostBladePresentation>();
		}
		if (hero == CFNanoHeroKind.WomanHumanBoss && !GetComponent<CFClassicAxeTrail>())
		{
			base.gameObject.AddComponent<CFClassicAxeTrail>();
		}
		if (hero == CFNanoHeroKind.Savior && !GetComponent<CFSaviorWeaponFx>())
		{
			base.gameObject.AddComponent<CFSaviorWeaponFx>();
		}
		if (hero == CFNanoHeroKind.BlazeHeroNezha && !GetComponent<CFNezhaWeaponTipFire>())
		{
			base.gameObject.AddComponent<CFNezhaWeaponTipFire>();
		}
		if (hero == CFNanoHeroKind.BlazeHeroNezha && !GetComponent<CFNezhaSpearChargeFit>())
		{
			base.gameObject.AddComponent<CFNezhaSpearChargeFit>();
		}
		player = GetComponent<CFNativeWeaponPlayer>();
		lib = CFHeroFxLibrary.Load();
		if ((bool)player)
		{
			player.AnimationCycleStarted += Cycle;
			player.SourceEvent += SourceKey;
		}
	}

	private void OnDisable()
	{
		if ((bool)player)
		{
			player.AnimationCycleStarted -= Cycle;
			player.SourceEvent -= SourceKey;
		}
		pendingEffect = (pendingClip = null);
		StopNezhaCharge();
		foreach (CFHeroFxPlayback item in running)
		{
			if ((bool)item)
			{
				UnityEngine.Object.Destroy(item.gameObject);
			}
		}
		running.Clear();
	}

	public string Resolve(string clip)
	{
		if (string.IsNullOrEmpty(clip))
		{
			return null;
		}
		if (!player)
		{
			player = GetComponent<CFNativeWeaponPlayer>();
		}
		if (!player || !player.motion)
		{
			return null;
		}
		string text = clip.ToLowerInvariant();
		string text2 = "";
		string text3 = "";
		bool flag = text.Contains("idle");
		bool flag2 = text.Contains("bigshot");
		bool flag3 = text.Contains("combo");
		bool flag4 = text.Contains("skill");
		bool flag5 = text.Contains("fire");
		bool flag6 = text.Contains("2");
		switch (hero)
		{
		case CFNanoHeroKind.MasterHumanHero:
			return null;
		case CFNanoHeroKind.MasterHeroTerracotta:
			text2 = "pv_n_bualKukri_";
			text3 = (flag ? "idle_tera" : (flag2 ? "tera_bigshot" : ((!flag3) ? (flag4 ? "trail_tera_skill_02" : null) : (flag6 ? "trail_tera_02" : "trail_tera_01"))));
			break;
		case CFNanoHeroKind.GhostBlade:
			return null;
		case CFNanoHeroKind.DevilHunter:
			return null;
		case CFNanoHeroKind.MasterHunter:
		case CFNanoHeroKind.MasterHunterPhantom:
			text2 = "pv_n_devilhunter_blue_";
			text3 = (flag ? "idle" : (flag2 ? "bigshot" : ((!flag3) ? null : (flag6 ? "trail_02" : "trail_01"))));
			break;
		case CFNanoHeroKind.MasterHeroAssassin:
			text2 = "pv_n_bualKukri_";
			text3 = (flag ? "idle_de" : (flag2 ? "de_bigshot" : ((!flag3) ? (flag4 ? "trail_de_skill_02" : null) : (flag6 ? "trail_de_02" : "trail_de_01"))));
			break;
		case CFNanoHeroKind.AsceticHero:
			text2 = "pv_n_ascetic_hero_";
			text3 = (flag ? "idle" : (flag2 ? "bigshot" : (flag3 ? "combo_01" : null)));
			break;
		case CFNanoHeroKind.AsceticHeroSavageFist:
			text2 = "pv_n_ascetic_hero_savagefist_";
			text3 = (flag ? "idle" : (flag2 ? "bigshot" : (flag3 ? "combo_01" : null)));
			break;
		case CFNanoHeroKind.MysticHero:
			if (player.motion.sourceResource.IndexOf("MedicalGun", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return null;
			}
			text2 = "pv_n_mystic_hero_";
			text3 = ((player.motion.sourceResource.IndexOf("grenade", StringComparison.OrdinalIgnoreCase) < 0) ? (flag ? "idle" : (flag2 ? "bigshot" : ((!flag3) ? null : (flag6 ? "combo_02" : "combo_01")))) : (flag ? "grenade_idle" : ((text == "fire") ? "grenade_fire" : null)));
			break;
		case CFNanoHeroKind.MechanicHero:
			text2 = "pv_n_mechanic_hero_";
			if (player.motion.sourceResource.IndexOf("GatlingGun", StringComparison.OrdinalIgnoreCase) >= 0 || player.motion.sourceResource.IndexOf("MechanicXM214", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				if (!IsShotClip(text))
				{
					return null;
				}
				return "pv_n_mechanic_hero_fire";
			}
			text3 = ((player.motion.sourceResource.IndexOf("Arcane", StringComparison.OrdinalIgnoreCase) < 0) ? (flag ? "idle_01" : (flag2 ? "bigshot" : ((!flag3) ? (flag5 ? "fire" : null) : (flag6 ? "combo_02" : "combo_01")))) : ((text == "prefire") ? "arcane_cast" : null));
			break;
		case CFNanoHeroKind.MechanicWomanHero:
			text2 = "pv_n_mechanic_woman_hero_";
			if (player.motion.sourceResource.IndexOf("Arcane", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				if (text == "prefire")
				{
					return "pv_n_mechanic_hero_arcane_cast";
				}
				text3 = (flag ? "arcane_idle" : null);
			}
			else
			{
				text3 = ((player.motion.sourceResource.IndexOf("XM214", StringComparison.OrdinalIgnoreCase) < 0) ? (flag ? "idle_01" : (flag2 ? "bigshot" : ((!flag3) ? null : (flag6 ? "combo_02" : "combo_01")))) : (flag ? "xm214_idle" : (text.Contains("prefire") ? "xm214_prefire" : (flag5 ? "xm214_fire" : null))));
			}
			break;
		case CFNanoHeroKind.BlazeHeroNezha:
		{
			text2 = "pv_n_hero_nezha_spear_";
			string text5 = (nezhaBurning ? "fire_" : "");
			text3 = (flag ? (text5 + "idle") : (flag2 ? (text5 + "bigshot") : (flag3 ? (text5 + (flag6 ? "combo2" : "combo1")) : (flag4 ? text : null))));
			break;
		}
		case CFNanoHeroKind.HumanHeroTerminator:
			text2 = "pv_n_humanhero_terminator_";
			text3 = (flag ? "idle" : ((text == "skill1_1") ? "fire_cast" : ((text == "skill1_3") ? "fire_muz" : (flag2 ? "bigshot" : ((!flag3) ? null : (flag6 ? "combo02" : "combo01"))))));
			break;
		case CFNanoHeroKind.SubtletyHero:
		{
			string text4 = player.motion.sourceResource ?? "";
			if (text4.IndexOf("avenge", StringComparison.OrdinalIgnoreCase) >= 0 && (text == "skill_1" || text == "skill_2"))
			{
				return "pv_n_subtlyhero_dart_revenge_idle";
			}
			if (flag)
			{
				if (text4.IndexOf("avenge", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return "pv_n_subtlyhero_dart_revenge_idle";
				}
				if (text4.IndexOf("ice", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return "pv_n_subtlyhero_dart_ice_idle";
				}
				if (text4.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return "pv_n_subtlyhero_dart_fire_idle";
				}
			}
			break;
		}
		case CFNanoHeroKind.TopMasterHero:
			if (player.motion.sourceResource.IndexOf("Grenade", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return null;
			}
			if (IsShotClip(text))
			{
				return "pv_gunfire_m37_topmasterhero";
			}
			break;
		case CFNanoHeroKind.HeroVeteran:
			if (text.Contains("reload") || text.Contains("jump"))
			{
				return "pv_hero_veteran_kacchainsaw_" + (text.Contains("reload") ? "reload" : "jump");
			}
			break;
		}
		if (text3 != null)
		{
			return text2 + text3;
		}
		return null;
	}

	public static void World(CFNanoActor actor, string action, int combo = 1)
	{
		if ((bool)actor && CFNanoUnityRules.Enabled(actor) && (action == "attack" || action == "heavy"))
		{
			CFNanoHeroKind? cFNanoHeroKind = actor.HeroProfile?.kind;
			if (cFNanoHeroKind == CFNanoHeroKind.AsceticHero || cFNanoHeroKind == CFNanoHeroKind.MechanicHero || cFNanoHeroKind == CFNanoHeroKind.MasterHunter || (cFNanoHeroKind == CFNanoHeroKind.GhostBlade && (bool)actor.HeroRuntime && !actor.HeroRuntime.BattleForm))
			{
				return;
			}
		}
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.DevilHunter)
			{
				CFDevilHunterPresentation.World(actor, action, combo);
				return;
			}
		}
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
			if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.GhostBlade)
			{
				CFGhostBladePresentation.World(actor, action);
				return;
			}
		}
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile3 = actor.HeroProfile;
			if (heroProfile3 != null && heroProfile3.kind == CFNanoHeroKind.WomanHumanBoss)
			{
				if (!actor.IsPlayer && (bool)actor.Visual)
				{
					(actor.Visual.GetComponent<CFClassicAxeTrail>() ?? actor.Visual.gameObject.AddComponent<CFClassicAxeTrail>()).InitializeWorld(actor);
				}
				return;
			}
		}
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile4 = actor.HeroProfile;
			if (heroProfile4 != null && heroProfile4.kind == CFNanoHeroKind.Savior)
			{
				if (action == "fire")
				{
					CFSaviorWeaponFx.World(actor, launcher: false);
				}
				return;
			}
		}
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile5 = actor.HeroProfile;
			if (heroProfile5 != null && heroProfile5.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				CFNezhaSkills.WorldAttack(actor, action, combo);
				return;
			}
		}
		if (!actor || actor.IsPlayer || actor.HeroProfile == null || !actor.Visual || ((bool)Camera.main && Vector3.Distance(actor.transform.position, Camera.main.transform.position) > 35f) || actor.Visual.GetComponentsInChildren<CFHeroFxPlayback>().Length >= 3)
		{
			return;
		}
		CFHeroFxLibrary cFHeroFxLibrary = CFHeroFxLibrary.Load();
		if (!cFHeroFxLibrary)
		{
			return;
		}
		string text = actor.HeroProfile.kind switch
		{
			CFNanoHeroKind.GhostBlade => "ghostblade", 
			CFNanoHeroKind.DevilHunter => "devilhunter", 
			CFNanoHeroKind.MasterHunter => "devilhunter", 
			CFNanoHeroKind.MasterHunterPhantom => "devilhunter", 
			CFNanoHeroKind.AsceticHero => "ascetic_hero", 
			CFNanoHeroKind.AsceticHeroSavageFist => "ascetic_hero", 
			CFNanoHeroKind.MysticHero => "mystic_hero", 
			CFNanoHeroKind.MechanicHero => "mechanic_hero", 
			CFNanoHeroKind.MechanicWomanHero => "mechanic_hero", 
			_ => null, 
		};
		if (text == null)
		{
			return;
		}
		string text2 = action switch
		{
			"skill" => "shield_start", 
			"fire" => "fire", 
			"attack" => "combo_0" + combo, 
			"heavy" => "bigshot", 
			_ => null, 
		};
		if (text2 != null)
		{
			string text3 = "3rd_n_" + text + "_" + text2;
			CFHeroFxTimeline cFHeroFxTimeline = cFHeroFxLibrary.Find(text3) ?? cFHeroFxLibrary.Find(text3 + "_01");
			if (cFHeroFxTimeline != null)
			{
				CFHeroFxPlayback.Play(cFHeroFxTimeline, actor.Visual.transform);
			}
		}
	}

	public void SetNezhaCombustion(bool value)
	{
		if (hero == CFNanoHeroKind.BlazeHeroNezha)
		{
			nezhaBurning = value;
			if ((bool)player && player.currentAnimation.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				Cycle(player.currentAnimation);
			}
		}
	}

	public bool Shot(bool left = false)
	{
		if (hero == CFNanoHeroKind.Savior)
		{
			return GetComponent<CFSaviorWeaponFx>()?.PrimaryShot() ?? false;
		}
		if (!lib)
		{
			return false;
		}
		string text = Resolve("fire");
		CFHeroFxTimeline cFHeroFxTimeline = ((text == null) ? null : lib.Find(text));
		if (cFHeroFxTimeline == null)
		{
			return false;
		}
		running.RemoveAll((CFHeroFxPlayback p) => !p);
		if (running.Count >= 8)
		{
			return true;
		}
		if (hero == CFNanoHeroKind.TopMasterHero && left)
		{
			cFHeroFxTimeline = new CFHeroFxTimeline
			{
				name = cFHeroFxTimeline.name + " left",
				duration = cFHeroFxTimeline.duration,
				presentationAdapted = true,
				keys = cFHeroFxTimeline.keys.Select(delegate(CFHeroFxKey k)
				{
					CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
					cFHeroFxKey.attach = "gunfire_L";
					return cFHeroFxKey;
				}).ToArray()
			};
		}
		CFHeroFxPlayback cFHeroFxPlayback = CFHeroFxPlayback.Play(cFHeroFxTimeline, base.transform);
		if ((bool)cFHeroFxPlayback)
		{
			if (hero == CFNanoHeroKind.MechanicHero || hero == CFNanoHeroKind.MechanicWomanHero)
			{
				cFHeroFxPlayback.transform.localScale *= 2f;
			}
			running.Add(cFHeroFxPlayback);
		}
		return true;
	}

	private static bool IsShotClip(string clip)
	{
		string text = clip.ToLowerInvariant();
		if (text.StartsWith("c_"))
		{
			text = text.Substring(2);
		}
		if (!(text == "fire") && !text.StartsWith("fire_") && !(text == "fire1"))
		{
			return text == "fire2";
		}
		return true;
	}

	private bool EventMatches(string payload, string effect)
	{
		if (string.IsNullOrEmpty(payload) || effect == null)
		{
			return false;
		}
		string[] array = payload.Split(new char[5] { ' ', '\t', ';', '|', ',' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim('"', '\'');
			string text2 = text.ToLowerInvariant();
			string text3 = null;
			if (text2.StartsWith("combo") || text2.StartsWith("bigshot") || text2.StartsWith("skill") || text2 == "fire")
			{
				text3 = Resolve(text);
			}
			else if (hero == CFNanoHeroKind.HumanHeroTerminator)
			{
				if (text2 == "cast")
				{
					text3 = Resolve("Skill1_1");
				}
				else if (text2 == "muz")
				{
					text3 = Resolve("Skill1_3");
				}
			}
			if (text3 != null && string.Equals(text3.Trim(), effect.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	public float FirstMarkerSeconds(string clip)
	{
		if (!player)
		{
			player = GetComponent<CFNativeWeaponPlayer>();
		}
		CFSourceAnimation cFSourceAnimation = player?.motion?.animations.FirstOrDefault((CFSourceAnimation a) => a.name == clip);
		string text = Resolve(clip);
		if (cFSourceAnimation == null || text == null)
		{
			return -1f;
		}
		for (int num = 0; num < cFSourceAnimation.events.Length && num < cFSourceAnimation.times.Length; num++)
		{
			if (EventMatches(cFSourceAnimation.events[num], text))
			{
				return (float)cFSourceAnimation.times[num] * 0.001f;
			}
		}
		return -1f;
	}

	private void SourceKey(string payload)
	{
		if ((bool)player && player.currentAnimation == "skill" && (hero == CFNanoHeroKind.MasterHeroAssassin || hero == CFNanoHeroKind.MasterHeroTerracotta) && !string.IsNullOrEmpty(payload) && payload.StartsWith("slashskill", StringComparison.OrdinalIgnoreCase) && payload.Length > 10 && char.IsDigit(payload[10]))
		{
			int num = payload[10] - 48;
			if (num >= 1 && num <= 4)
			{
				string text = ((hero == CFNanoHeroKind.MasterHeroAssassin) ? "pv_n_bualKukri_trail_de_skill_" : "pv_n_bualKukri_trail_tera_skill_");
				CFHeroFxTimeline cFHeroFxTimeline = lib?.Find(text + (num + 1).ToString("D2"));
				if (cFHeroFxTimeline != null)
				{
					StartEffect(cFHeroFxTimeline, loop: false);
					EventEffectsStarted++;
					LastEventEffect = cFHeroFxTimeline.name;
					Debug.Log("[CF Hero FX] " + hero.ToString() + " stage=" + num + " effect=" + cFHeroFxTimeline.name);
				}
			}
			return;
		}
		if (hero == CFNanoHeroKind.BlazeHeroNezha && (bool)player && !string.IsNullOrWhiteSpace(payload))
		{
			string[] source = payload.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			bool flag = source.Any((string k) => k.Equals("begin", StringComparison.OrdinalIgnoreCase));
			bool flag2 = source.Any((string k) => k.Equals("end", StringComparison.OrdinalIgnoreCase));
			if (player.currentAnimation == "Skill_1")
			{
				if (flag)
				{
					StopNezhaCharge();
				}
				if (flag2)
				{
					StartNezhaCharge();
				}
			}
			else if (player.currentAnimation == "Skill_2")
			{
				if (flag || flag2)
				{
					StartNezhaCharge();
				}
			}
			else if (player.currentAnimation == "Skill_3" && flag)
			{
				StopNezhaCharge();
			}
		}
		if (pendingEffect != null && (bool)player && !(player.currentAnimation != pendingClip) && EventMatches(payload, pendingEffect))
		{
			CFHeroFxTimeline cFHeroFxTimeline2 = lib?.Find(pendingEffect);
			if (cFHeroFxTimeline2 != null)
			{
				StartEffect(cFHeroFxTimeline2, loop: false);
				EventEffectsStarted++;
				LastEventEffect = cFHeroFxTimeline2.name;
			}
		}
	}

	private void LateUpdate()
	{
		if (hero == CFNanoHeroKind.BlazeHeroNezha && (bool)player && ((player.currentAnimation == "Skill_1" && player.sourceTime >= 0.197f) || player.currentAnimation == "Skill_2"))
		{
			StartNezhaCharge();
		}
	}

	private void StartNezhaCharge()
	{
		if (!nezhaCharge)
		{
			CFHeroFxTimeline cFHeroFxTimeline = lib?.Find("pv_n_hero_nezha_spear_skill_2");
			if (cFHeroFxTimeline != null)
			{
				nezhaCharge = CFHeroFxPlayback.Play(cFHeroFxTimeline, base.transform, loop: true, player ? player.speed : 1f);
			}
		}
	}

	private void StopNezhaCharge()
	{
		if ((bool)nezhaCharge)
		{
			nezhaCharge.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(nezhaCharge.gameObject);
			nezhaCharge = null;
		}
	}

	private void StartEffect(CFHeroFxTimeline timeline, bool loop)
	{
		running.RemoveAll((CFHeroFxPlayback p) => !p);
		if (running.Count < 8)
		{
			CFHeroFxPlayback cFHeroFxPlayback = ((hero == CFNanoHeroKind.MysticHero || hero == CFNanoHeroKind.AsceticHero) ? CFBladeHeroFx.Play(timeline.name, base.transform) : CFHeroFxPlayback.Play(timeline, base.transform, loop, player ? player.speed : 1f));
			if ((bool)cFHeroFxPlayback)
			{
				cFHeroFxPlayback.repeat = loop;
				cFHeroFxPlayback.playbackRate = (player ? player.speed : 1f);
				running.Add(cFHeroFxPlayback);
			}
		}
	}

	private void Cycle(string clip)
	{
		pendingEffect = (pendingClip = null);
		if (!lib)
		{
			return;
		}
		if (hero == CFNanoHeroKind.BlazeHeroNezha && clip != "Skill_1" && clip != "Skill_2")
		{
			StopNezhaCharge();
		}
		string text = Resolve(clip);
		if ((clip == "skill" && (hero == CFNanoHeroKind.MasterHeroAssassin || hero == CFNanoHeroKind.MasterHeroTerracotta)) || (IsShotClip(clip) && text == Resolve("fire") && (player.motion.sourceResource ?? "").IndexOf("Grenade", StringComparison.OrdinalIgnoreCase) < 0))
		{
			return;
		}
		bool flag = clip.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
		CFHeroFxTimeline timeline = ((text == null) ? null : lib.Find(text));
		if (flag && running.Any((CFHeroFxPlayback p) => (bool)p && p.repeat && p.timeline == timeline))
		{
			return;
		}
		CFHeroFxPlayback[] array = running.Where((CFHeroFxPlayback p) => (bool)p && p.repeat).ToArray();
		foreach (CFHeroFxPlayback cFHeroFxPlayback in array)
		{
			UnityEngine.Object.Destroy(cFHeroFxPlayback.gameObject);
			running.Remove(cFHeroFxPlayback);
		}
		if (timeline != null && (hero != CFNanoHeroKind.BlazeHeroNezha || !(clip == "Skill_2")))
		{
			if (!flag && FirstMarkerSeconds(clip) >= 0f)
			{
				pendingEffect = text;
				pendingClip = clip;
			}
			else
			{
				StartEffect(timeline, flag);
			}
		}
	}
}
