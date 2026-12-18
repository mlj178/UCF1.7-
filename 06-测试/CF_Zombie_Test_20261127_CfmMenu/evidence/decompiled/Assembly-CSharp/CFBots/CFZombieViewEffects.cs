using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1910)]
public sealed class CFZombieViewEffects : MonoBehaviour
{
	public CFNanoActor Actor;

	private CFNativeWeaponPlayer native;

	private GameObject source;

	private CFZombieFxProfile profile;

	private CFZombieClawRibbon ribbon;

	private int lastType = -1;

	private readonly Dictionary<CFZombieFxBinding, CFHeroFxPlayback> loops = new Dictionary<CFZombieFxBinding, CFHeroFxPlayback>();

	private readonly List<CFHeroFxPlayback> transients = new List<CFHeroFxPlayback>();

	private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();

	private readonly List<Material> ghostMaterials = new List<Material>();

	private bool faded;

	private Transform electricOrigin;

	private CFHeroFxPlayback chargeFx;

	private bool wasCharging;

	private CFHeroFxPlayback voidPreviewLoopFx;

	private bool wasVoidPreview;

	private GameObject disguiseFrame;

	private CFHeroFxPlayback armoredShieldFx;

	public bool ChargeFxActive => chargeFx;

	public string ChargeFxName
	{
		get
		{
			if (!chargeFx)
			{
				return "";
			}
			return chargeFx.timeline.name;
		}
	}

	public int SpawnedEffects { get; private set; }

	public string LastEffect { get; private set; }

	public int MissingEffects { get; private set; }

	public bool FadedHands => CFNanoUnityRules.ViewAlpha(Actor, firstPerson: true) < 1f;

	public bool HasClawRibbon => ribbon;

	private bool AttackClip
	{
		get
		{
			if (!string.IsNullOrEmpty(native?.currentAnimation))
			{
				if (!native.currentAnimation.StartsWith("combo", StringComparison.OrdinalIgnoreCase))
				{
					return native.currentAnimation.StartsWith("bigshot", StringComparison.OrdinalIgnoreCase);
				}
				return true;
			}
			return false;
		}
	}

	private void Bind()
	{
		CFNanoHands cFNanoHands = (Actor ? Actor.GetComponent<CFNanoHands>() : null);
		if (!Actor || !Actor.Zombie || !Actor.Alive || !(cFNanoHands?.Native))
		{
			Clear();
			return;
		}
		CFZombieRuntime zombieRuntime = Actor.ZombieRuntime;
		int num = (((object)zombieRuntime != null && zombieRuntime.Viper?.DaggerActive == true) ? (-6752) : Actor.NanoType);
		if (native == cFNanoHands.Native && source == cFNanoHands.EquippedSource && lastType == num)
		{
			return;
		}
		Clear();
		native = cFNanoHands.Native;
		source = cFNanoHands.EquippedSource;
		lastType = num;
		bool flag = source != Actor.ZombieStage.hands && num != -6752;
		profile = (flag ? null : CFZombieFxCatalog.Load()?.Get(num));
		native.SourceEvent += Event;
		native.AnimationCycleStarted += Cycle;
		if (profile == null)
		{
			return;
		}
		Cycle(native.currentAnimation);
		CFZombieFxBinding[] bindings = profile.bindings;
		foreach (CFZombieFxBinding cFZombieFxBinding in bindings)
		{
			if (string.IsNullOrEmpty(cFZombieFxBinding.trigger))
			{
				Play(cFZombieFxBinding, cFZombieFxBinding.mode > 0);
			}
		}
		if (profile.clawRibbon)
		{
			ribbon = native.gameObject.AddComponent<CFZombieClawRibbon>();
		}
		CFSourceAnimation cFSourceAnimation = native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == native.currentAnimation);
		if (cFSourceAnimation == null)
		{
			return;
		}
		for (int num2 = 0; num2 < cFSourceAnimation.times.Length; num2++)
		{
			if ((float)cFSourceAnimation.times[num2] * 0.001f <= native.sourceTime + 0.0001f && !string.IsNullOrWhiteSpace(cFSourceAnimation.events[num2]))
			{
				Event(cFSourceAnimation.events[num2]);
			}
		}
	}

	private void Cycle(string clip)
	{
		if ((bool)ribbon)
		{
			ribbon.StopEmission();
		}
		if (profile == null)
		{
			return;
		}
		CFZombieFxBinding[] bindings = profile.bindings;
		foreach (CFZombieFxBinding cFZombieFxBinding in bindings)
		{
			if (cFZombieFxBinding.trigger.Equals("@cycle:" + clip, StringComparison.OrdinalIgnoreCase))
			{
				Play(cFZombieFxBinding, loop: false);
			}
		}
	}

	private void Event(string text)
	{
		if (profile == null || !Actor.Alive || !Actor.Zombie)
		{
			return;
		}
		string text2 = text.Trim().TrimStart('-', ' ');
		string text3 = ((text2.StartsWith("KnifeAttack", StringComparison.OrdinalIgnoreCase) && text2.Contains(" ")) ? text2.Substring(text2.IndexOf(' ') + 1).Trim() : text2);
		CFZombieFxBinding[] bindings = profile.bindings;
		foreach (CFZombieFxBinding cFZombieFxBinding in bindings)
		{
			if (string.IsNullOrEmpty(cFZombieFxBinding.trigger))
			{
				continue;
			}
			if (cFZombieFxBinding.trigger == "@heavySecondary")
			{
				if (text2.StartsWith("KnifeAttack2", StringComparison.OrdinalIgnoreCase) && native.currentAnimation.StartsWith("bigshot", StringComparison.OrdinalIgnoreCase))
				{
					Play(cFZombieFxBinding, loop: false);
				}
				continue;
			}
			if (cFZombieFxBinding.trigger.StartsWith("@attack", StringComparison.Ordinal))
			{
				bool num = text2.StartsWith("KnifeAttack", StringComparison.OrdinalIgnoreCase) && !text2.StartsWith("KnifeAttack2", StringComparison.OrdinalIgnoreCase);
				int num2 = (native.currentAnimation.StartsWith("bigshot", StringComparison.OrdinalIgnoreCase) ? 3 : ((!native.currentAnimation.EndsWith("2", StringComparison.OrdinalIgnoreCase)) ? 1 : 2));
				if (num && AttackClip && cFZombieFxBinding.trigger == "@attack" + num2)
				{
					Play(cFZombieFxBinding, loop: false);
				}
				continue;
			}
			string[] array = cFZombieFxBinding.trigger.Split('/');
			if (text2.Equals(array[0], StringComparison.OrdinalIgnoreCase) || text3.Equals(array[0], StringComparison.OrdinalIgnoreCase))
			{
				Play(cFZombieFxBinding, cFZombieFxBinding.mode > 0);
			}
			if (array.Length > 1 && (text2.Equals(array[1], StringComparison.OrdinalIgnoreCase) || text3.Equals(array[1], StringComparison.OrdinalIgnoreCase)) && loops.TryGetValue(cFZombieFxBinding, out var value))
			{
				if ((bool)value)
				{
					value.Finish();
				}
				loops.Remove(cFZombieFxBinding);
			}
		}
		if ((bool)ribbon && AttackClip && (text2.IndexOf("ShotSoundStart", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			ribbon.Strike(native.currentAnimation.EndsWith("2", StringComparison.OrdinalIgnoreCase), native.currentAnimation.StartsWith("bigshot", StringComparison.OrdinalIgnoreCase));
		}
	}

	private void Play(CFZombieFxBinding binding, bool loop)
	{
		if (loop && loops.TryGetValue(binding, out var value) && (bool)value)
		{
			return;
		}
		CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find(binding.effect);
		if (cFHeroFxTimeline == null)
		{
			MissingEffects++;
			return;
		}
		Transform root = native.transform;
		if (!string.IsNullOrEmpty(binding.socket))
		{
			root = CFZombieNativeSockets.Resolve(native.transform, Actor.ZombieStage.resource, binding.socket);
			cFHeroFxTimeline = CFZombieFxPresentation.Adapt(cFHeroFxTimeline);
		}
		bool flag = cFHeroFxTimeline.name.StartsWith("pv_n_armornano_", StringComparison.OrdinalIgnoreCase);
		if (string.IsNullOrEmpty(binding.socket) && (CFZombieFxPresentation.LegacyElectric(cFHeroFxTimeline.name) || flag || CFZombieFxPresentation.LegacyGrand(cFHeroFxTimeline.name)))
		{
			if (!electricOrigin)
			{
				electricOrigin = new GameObject("CF legacy PV effect origin").transform;
				electricOrigin.SetParent(native.transform, worldPositionStays: false);
				electricOrigin.gameObject.layer = native.gameObject.layer;
				electricOrigin.localPosition = new Vector3(0f, -0.05f, flag ? 0.35f : 0.5f);
			}
			root = electricOrigin;
			cFHeroFxTimeline = CFZombieFxPresentation.Adapt(cFHeroFxTimeline);
		}
		CFHeroFxPlayback cFHeroFxPlayback = CFHeroFxPlayback.Play(cFHeroFxTimeline, root, loop, Mathf.Max(0.01f, native.speed));
		if ((bool)cFHeroFxPlayback)
		{
			SpawnedEffects++;
			LastEffect = cFHeroFxTimeline.name;
			if (loop)
			{
				loops[binding] = cFHeroFxPlayback;
			}
			else
			{
				transients.Add(cFHeroFxPlayback);
			}
		}
	}

	public void StopDisguise()
	{
		if ((bool)disguiseFrame)
		{
			UnityEngine.Object.Destroy(disguiseFrame);
		}
		disguiseFrame = null;
	}

	public void Disguise()
	{
		Bind();
		StopDisguise();
		if (!native)
		{
			return;
		}
		Camera camera = Actor.GetComponent<CFNanoHands>()?.ViewCamera;
		if ((bool)camera)
		{
			disguiseFrame = new GameObject("CF FakeNano camera effect");
			disguiseFrame.layer = 6;
			disguiseFrame.transform.SetParent(camera.transform, worldPositionStays: false);
			CFHeroFxPlayback cFHeroFxPlayback = CFHeroFxPlayback.Play(CFZombieWorldFx.Find("pv_n_change_fake_nano_ui_fx"), disguiseFrame.transform);
			if ((bool)cFHeroFxPlayback)
			{
				transients.Add(cFHeroFxPlayback);
				SpawnedEffects++;
				LastEffect = cFHeroFxPlayback.timeline.name;
			}
			UnityEngine.Object.Destroy(disguiseFrame, 1.1f);
		}
	}

	public void Attack(bool heavy, int index)
	{
		Bind();
	}

	public void Skill(int slot)
	{
		Bind();
		if ((bool)native && Actor.ZombieStage?.resource == "ArmoredTerminator" && slot == 0)
		{
			Play(new CFZombieFxBinding
			{
				effect = "pv_n_armornano_howl"
			}, loop: false);
		}
	}

	public void Sweep(int level)
	{
		Bind();
		CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find("pv_n_dreadterminator_bigshot_v" + level);
		if (cFHeroFxTimeline != null && (bool)native)
		{
			CFHeroFxPlayback item = CFHeroFxPlayback.Play(cFHeroFxTimeline, native.transform, loop: false, Mathf.Max(0.01f, native.speed));
			transients.Add(item);
			SpawnedEffects++;
			LastEffect = cFHeroFxTimeline.name;
		}
	}

	private static string WorldPrefix(CFNanoActor a)
	{
		string text = a.ZombieStage?.resource ?? "";
		if (!text.StartsWith("VoidTerminator"))
		{
			if (!text.StartsWith("QueenTerminator"))
			{
				if (!text.StartsWith("OutlawTerminator"))
				{
					if (!text.StartsWith("DarknessTerminator"))
					{
						if (!text.StartsWith("DemonTerminator"))
						{
							if (!text.StartsWith("ViperTerminator"))
							{
								if (!text.StartsWith("DreadTerminator"))
								{
									if (!(text == "ArmoredTerminator"))
									{
										if (!(text == "GrandTerminator"))
										{
											if (!text.StartsWith("EvilTerminator"))
											{
												return null;
											}
											return "evil_master_terminator";
										}
										return "grand_terminator";
									}
									return "armornano";
								}
								return "dread_terminator";
							}
							return "viper_terminator";
						}
						return "demon_terminator";
					}
					return "darkness_terminator";
				}
				return "outlaw_terminator";
			}
			return "queen_terminator";
		}
		return "void_terminator";
	}

	public static void WorldAttack(CFNanoActor actor, bool heavy, int index)
	{
		if (actor.IsPlayer && !CFZombieThirdPerson.IsViewing(actor))
		{
			return;
		}
		string text = ((actor.NanoType == 108) ? "lubu" : WorldPrefix(actor));
		if (text != null)
		{
			CFSourceAnimation cFSourceAnimation = CFNanoMelee.Clip(actor, heavy, index);
			float rate = CFNanoMelee.Rate(actor, heavy);
			float delay = ((cFSourceAnimation == null) ? 0f : (from e in CFNanoMelee.Events(cFSourceAnimation, rate)
				where e.key.Contains("KnifeAttack")
				select e.time).DefaultIfEmpty(0f).First());
			actor.StartCoroutine(WorldAtStrike(actor, text, heavy, index, delay, actor.NanoType, actor.MeleeSequence));
		}
	}

	private static IEnumerator WorldAtStrike(CFNanoActor a, string prefix, bool heavy, int index, float delay, int type, int serial)
	{
		if (delay > 0f)
		{
			yield return new WaitForSeconds(delay);
		}
		if (!a || !a.Alive || a.MeleeSequence != serial || a.NanoType != type || !a.Mode.Fighting || a.Hidden)
		{
			yield break;
		}
		if (type == 108)
		{
			a.Visual?.GetComponent<CFLuBuRigPlayback>()?.Signal(heavy ? "bigshot" : ("combo" + index));
			yield break;
		}
		string[] array = ((!(prefix == "armornano")) ? ((!heavy) ? new string[4]
		{
			"_combo_0" + index,
			"_combo0" + index,
			"_combo" + index,
			"_combo"
		} : new string[1] { "_bigshot" }) : ((!heavy) ? new string[1] { "_attack" + index + "_trail" } : new string[1] { "_bigshot_trail" }));
		foreach (string text in array)
		{
			string text2 = "3rd_n_" + prefix + text;
			if (CFZombieWorldFx.Find(text2) != null)
			{
				CFZombieWorldFx.Play(a, text2, a.transform.position, 0f, repeat: false, a.transform);
				break;
			}
		}
	}

	private void UpdateCharge()
	{
		int num = Actor.ZombieStage?.BehaviorSkill ?? (-1);
		CFZombieRuntime zombieRuntime = Actor.ZombieRuntime;
		bool flag = (object)zombieRuntime != null && zombieRuntime.Special?.ChargeVisible == true && (num == 80 || num == 93);
		if (flag && !wasCharging)
		{
			string lastEffect = ((num == 93) ? "pv_n_outlaw_terminator_axe_swing" : ((Actor.ZombieStage.resource == "EvilTerminator_Daji") ? "pv_n_evil_terminator_daji_sphere_loop" : "pv_n_evil_master_terminator_skill_cast"));
			CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find(lastEffect);
			if (cFHeroFxTimeline != null)
			{
				chargeFx = CFHeroFxPlayback.Play(cFHeroFxTimeline, native.transform, loop: true);
				SpawnedEffects++;
				LastEffect = lastEffect;
			}
			else
			{
				MissingEffects++;
			}
		}
		if (!flag && wasCharging)
		{
			StopCharge();
		}
		wasCharging = flag;
		bool flag2 = Actor.ZombieRuntime?.VoidPreviewing ?? false;
		if (flag2 && !wasVoidPreview)
		{
			Play(new CFZombieFxBinding
			{
				effect = "pv_n_void_terminator_portal_cast"
			}, loop: false);
			string lastEffect2 = ((Actor.ZombieStage?.resource == "VoidTerminator_Anubis") ? "pv_n_void_terminator_portal_red_cast_loop" : "pv_n_void_terminator_portal_cast_loop");
			CFHeroFxTimeline cFHeroFxTimeline2 = CFZombieWorldFx.Find(lastEffect2);
			if (cFHeroFxTimeline2 != null)
			{
				voidPreviewLoopFx = CFHeroFxPlayback.Play(cFHeroFxTimeline2, native.transform, loop: true);
				SpawnedEffects++;
				LastEffect = lastEffect2;
			}
		}
		if (!flag2 && wasVoidPreview)
		{
			if ((bool)voidPreviewLoopFx)
			{
				voidPreviewLoopFx.Finish();
			}
			voidPreviewLoopFx = null;
		}
		wasVoidPreview = flag2;
	}

	private void StopCharge()
	{
		if ((bool)chargeFx)
		{
			chargeFx.Finish();
		}
		chargeFx = null;
		wasCharging = false;
	}

	public void ChargeReleased(bool fired)
	{
		StopCharge();
		if (fired && (bool)native)
		{
			CFZombieStage zombieStage = Actor.ZombieStage;
			if (zombieStage != null && zombieStage.BehaviorSkill == 80)
			{
				string effect = ((Actor.ZombieStage.resource == "EvilTerminator_Daji") ? "pv_n_evil_terminator_daji_sphere_fire" : "pv_n_evil_master_terminator_skill_fire");
				Play(new CFZombieFxBinding
				{
					effect = effect
				}, loop: false);
			}
		}
	}

	private void SetFade(bool value)
	{
		if (faded == value || !native)
		{
			return;
		}
		faded = value;
		if (value)
		{
			foreach (SkinnedMeshRenderer item in from r in native.GetComponentsInChildren<SkinnedMeshRenderer>()
				where !r.GetComponentInParent<CFHeroFxPlayback>()
				select r)
			{
				originalMaterials[item] = item.sharedMaterials;
				Material[] sharedMaterials = item.sharedMaterials.Select(delegate(Material m)
				{
					Material material = new Material(m);
					material.SetFloat("_Surface", 1f);
					material.SetFloat("_SrcBlend", 5f);
					material.SetFloat("_DstBlend", 10f);
					material.SetFloat("_ZWrite", 0f);
					material.SetOverrideTag("RenderType", "Transparent");
					material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
					material.renderQueue = 3000;
					Color value2 = (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white);
					value2.a = 0.22f;
					material.SetColor("_BaseColor", value2);
					ghostMaterials.Add(material);
					return material;
				}).ToArray();
				item.sharedMaterials = sharedMaterials;
			}
			return;
		}
		RestoreMaterials();
	}

	private void RestoreMaterials()
	{
		foreach (KeyValuePair<Renderer, Material[]> originalMaterial in originalMaterials)
		{
			if ((bool)originalMaterial.Key)
			{
				originalMaterial.Key.sharedMaterials = originalMaterial.Value;
			}
		}
		originalMaterials.Clear();
		foreach (Material ghostMaterial in ghostMaterials)
		{
			if ((bool)ghostMaterial)
			{
				UnityEngine.Object.Destroy(ghostMaterial);
			}
		}
		ghostMaterials.Clear();
		faded = false;
	}

	private void LateUpdate()
	{
		Bind();
		if (!native)
		{
			return;
		}
		UpdateArmoredShield();
		UpdateCharge();
		int num;
		if (Actor.Hidden)
		{
			CFZombieRuntime zombieRuntime = Actor.ZombieRuntime;
			if ((object)zombieRuntime == null || zombieRuntime.Viper?.Burrowing != true)
			{
				CFZombieRuntime zombieRuntime2 = Actor.ZombieRuntime;
				num = (((object)zombieRuntime2 == null || zombieRuntime2.Viper?.DaggerActive != true) ? 1 : 0);
				goto IL_00a8;
			}
		}
		num = 0;
		goto IL_00a8;
		IL_00a8:
		transients.RemoveAll((CFHeroFxPlayback p) => !p);
	}

	private void StopArmoredShield()
	{
		if ((bool)armoredShieldFx)
		{
			armoredShieldFx.Finish();
		}
		armoredShieldFx = null;
	}

	private void UpdateArmoredShield()
	{
		if (!Actor || !Actor.Alive || !Actor.Shielded || !(Actor.ZombieStage?.resource == "ArmoredTerminator") || CFZombieThirdPerson.IsViewing(Actor))
		{
			StopArmoredShield();
		}
		else if (!armoredShieldFx)
		{
			CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find("pv_vvip_hawks_shield_hud");
			if (cFHeroFxTimeline != null)
			{
				armoredShieldFx = CFHeroFxPlayback.Play(cFHeroFxTimeline, native.transform, loop: true);
				SpawnedEffects++;
				LastEffect = cFHeroFxTimeline.name;
			}
			else
			{
				MissingEffects++;
			}
		}
	}

	private void Clear()
	{
		StopDisguise();
		StopArmoredShield();
		StopCharge();
		if ((bool)voidPreviewLoopFx)
		{
			voidPreviewLoopFx.Finish();
		}
		voidPreviewLoopFx = null;
		wasVoidPreview = false;
		RestoreMaterials();
		if ((bool)native)
		{
			native.SourceEvent -= Event;
			native.AnimationCycleStarted -= Cycle;
		}
		if ((bool)ribbon)
		{
			UnityEngine.Object.Destroy(ribbon);
		}
		ribbon = null;
		foreach (CFHeroFxPlayback value in loops.Values)
		{
			if ((bool)value)
			{
				UnityEngine.Object.Destroy(value.gameObject);
			}
		}
		foreach (CFHeroFxPlayback transient in transients)
		{
			if ((bool)transient)
			{
				UnityEngine.Object.Destroy(transient.gameObject);
			}
		}
		loops.Clear();
		transients.Clear();
		if ((bool)electricOrigin)
		{
			UnityEngine.Object.Destroy(electricOrigin.gameObject);
		}
		electricOrigin = null;
		native = null;
		source = null;
		profile = null;
		lastType = -1;
	}

	private void OnDisable()
	{
		Clear();
	}
}
