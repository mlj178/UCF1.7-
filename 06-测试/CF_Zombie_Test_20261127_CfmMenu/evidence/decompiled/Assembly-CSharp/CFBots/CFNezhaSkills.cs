using System;
using System.Collections.Generic;
using System.Linq;
using CFZombiePort;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

public class CFNezhaSkills : MonoBehaviour
{
	public const float CombustionDuration = 4f;

	public const float FinalDuration = 5f;

	public const float CooldownSeconds = 10f;

	public const float MinCharge = 0.3f;

	public const float MaxCharge = 2f;

	public const float WaveSpeed = 7f;

	public const float WaveDistance = 30f;

	public const float AuraRadius = 4.2f;

	public const float TickInterval = 0.1f;

	public CFNanoActor actor;

	private CFNanoHeroRuntime runtime;

	private CFNativeWeaponPlayer native;

	private CFHeroFxPlayback aura;

	private CFHeroFxPlayback roleBody;

	private GameObject auraRoot;

	internal bool DiagnosticsNoDamage;

	private float burnLeft;

	private float debuffLeft;

	private float burnCooldown;

	private float waveCooldown;

	private float auraTick;

	private float releaseLeft;

	private float releasePoseLeft;

	private bool hadBodyControl;

	private bool inputHeld;

	private bool releasePending;

	private bool loopStarted;

	public float CombustionRemaining => burnLeft;

	public bool Burning => burnLeft > 0f;

	public bool Charging { get; private set; }

	public float ChargeSeconds { get; private set; }

	public float SecondaryCooldown => waveCooldown;

	public float PrimaryCooldown => burnCooldown;

	public float MovementMultiplier
	{
		get
		{
			if (!Burning)
			{
				if (!(debuffLeft > 0f))
				{
					return 1f;
				}
				return 0.9f;
			}
			return 1.07f;
		}
	}

	public float AnimationMultiplier
	{
		get
		{
			if (!Burning)
			{
				if (!(debuffLeft > 0f))
				{
					return 1f;
				}
				return 0.9f;
			}
			return 1.3f;
		}
	}

	public AudioClip[] AttackSwings
	{
		get
		{
			CFNezhaSkillAssets cFNezhaSkillAssets = CFNezhaSkillAssets.Load();
			if (!cFNezhaSkillAssets)
			{
				return Array.Empty<AudioClip>();
			}
			if (!Burning)
			{
				return cFNezhaSkillAssets.normalSwings;
			}
			return cFNezhaSkillAssets.burningSwings;
		}
	}

	public bool FinalCombustion { get; private set; }

	public int WavesEmitted { get; private set; }

	public float LastWaveSourceTime { get; private set; }

	public string Phase { get; private set; } = "idle";

	public bool WeaponBusy
	{
		get
		{
			if (!Charging)
			{
				return releasePoseLeft > 0f;
			}
			return true;
		}
	}

	private CFNanoHands Hands => GetComponent<CFNanoHands>();

	private bool ValidOwner
	{
		get
		{
			if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha)
				{
					return actor.Mode.Fighting;
				}
			}
			return false;
		}
	}

	private bool Eligible
	{
		get
		{
			if (ValidOwner)
			{
				return CFNanoBotControls.AttacksAllowed(actor);
			}
			return false;
		}
	}

	public bool RoleBodyFxActive
	{
		get
		{
			if ((bool)roleBody)
			{
				return roleBody.gameObject.activeSelf;
			}
			return false;
		}
	}

	public float AttackReach(bool heavy)
	{
		if (!Burning)
		{
			if (!heavy)
			{
				return 4f;
			}
			return 4.3f;
		}
		if (!heavy)
		{
			return 4.5f;
		}
		return 4.8f;
	}

	public void Initialize(CFNanoActor owner, CFNanoHeroRuntime hero)
	{
		ResetState();
		actor = owner;
		runtime = hero;
	}

	public void ResetState()
	{
		if ((bool)roleBody)
		{
			roleBody.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(roleBody.gameObject);
		}
		roleBody = null;
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = false;
		}
		if ((bool)actor)
		{
			CFNezhaWave[] array = UnityEngine.Object.FindObjectsByType<CFNezhaWave>();
			foreach (CFNezhaWave cFNezhaWave in array)
			{
				if (cFNezhaWave.owner == actor)
				{
					cFNezhaWave.gameObject.SetActive(value: false);
					UnityEngine.Object.Destroy(cFNezhaWave.gameObject);
				}
			}
			CFNezhaBurn.CancelOwner(actor);
		}
		Unbind();
		if ((bool)auraRoot)
		{
			auraRoot.SetActive(value: false);
			UnityEngine.Object.Destroy(auraRoot);
		}
		auraRoot = null;
		aura = null;
		burnLeft = (debuffLeft = (burnCooldown = (waveCooldown = (releasePoseLeft = 0f))));
		if (hadBodyControl && (bool)actor && (bool)actor.Visual)
		{
			actor.Visual.ResumeTrainingAnimation();
		}
		hadBodyControl = false;
		Charging = (releasePending = (loopStarted = false));
		ChargeSeconds = 0f;
		WavesEmitted = 0;
		LastWaveSourceTime = 0f;
		Phase = "idle";
		FinalCombustion = false;
		if ((bool)runtime)
		{
			runtime.MeleePower = 1f;
		}
		SetBurningPresentation(value: false);
	}

	private void Unbind()
	{
		if ((bool)native)
		{
			native.SourceEvent -= SourceKey;
		}
		native = null;
	}

	private void Bind()
	{
		CFNativeWeaponPlayer cFNativeWeaponPlayer = (Hands ? Hands.Native : null);
		if (!(cFNativeWeaponPlayer == native))
		{
			Unbind();
			native = cFNativeWeaponPlayer;
			if ((bool)native)
			{
				native.SourceEvent += SourceKey;
			}
		}
	}

	public bool UseCombustion(bool final = false)
	{
		if (!Eligible || WeaponBusy || Burning || burnCooldown > 0f)
		{
			return false;
		}
		FinalCombustion = final;
		burnLeft = (final ? 5f : 4f);
		burnCooldown = 10f;
		auraTick = 0.1f;
		debuffLeft = 0f;
		actor.SkillReadyAt = Time.time + 10f;
		if ((bool)runtime)
		{
			runtime.MeleePower = 1.2f;
		}
		SetBurningPresentation(value: true);
		CFNezhaSkillAssets cFNezhaSkillAssets = CFNezhaSkillAssets.Load();
		if ((bool)cFNezhaSkillAssets)
		{
			actor.PlaySound(cFNezhaSkillAssets.combustionStart, 0.8f);
		}
		PlayBody("3rd_n_hero_nezha_combustion_start");
		if (!actor.Visual)
		{
			_ = actor.transform;
		}
		else
		{
			_ = actor.Visual.transform;
		}
		aura = PlayNativeWorldFx(actor, "3rd_n_hero_nezha_combustion_loop", loop: true);
		if ((bool)aura)
		{
			auraRoot = aura.gameObject;
		}
		Phase = "combustion";
		return true;
	}

	public bool UseFinalCombustion()
	{
		return UseCombustion(final: true);
	}

	public bool EnterRoleFx()
	{
		if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				CFHeroFxLibrary cFHeroFxLibrary = CFHeroFxLibrary.Load();
				if (cFHeroFxLibrary?.Find("n_change_hero_nezha_main") == null || cFHeroFxLibrary.Find("zforce_n_hero_nezha_body") == null)
				{
					return false;
				}
				if ((bool)roleBody)
				{
					roleBody.gameObject.SetActive(value: false);
					UnityEngine.Object.Destroy(roleBody.gameObject);
				}
				PlayNativeWorldFx(actor, "n_change_hero_nezha_main");
				roleBody = PlayNativeWorldFx(actor, "zforce_n_hero_nezha_body", loop: true);
				if ((bool)roleBody)
				{
					roleBody.GetComponent<CFNezhaFxTarget>().hideRenderers = actor.IsPlayer;
				}
				return true;
			}
		}
		return false;
	}

	public bool BeginBlazeWave()
	{
		if (!Eligible || Charging || releasePending || waveCooldown > 0f)
		{
			return false;
		}
		Bind();
		Charging = true;
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = true;
		}
		ChargeSeconds = 0f;
		loopStarted = false;
		inputHeld = actor.IsPlayer && Keyboard.current != null && Keyboard.current.rKey.isPressed;
		Phase = "wave_start";
		Hands?.PlayNamed("Skill_1");
		actor.Visual?.PlayAction("skill");
		return true;
	}

	public bool ReleaseBlazeWave()
	{
		if (!Charging || ChargeSeconds < 0.3f)
		{
			return false;
		}
		Charging = false;
		releasePending = true;
		releaseLeft = 0.033f;
		releasePoseLeft = NativeLength("Skill_3", 1.667f);
		waveCooldown = 10f;
		Phase = "wave_release";
		Bind();
		Hands?.PlayNamed("Skill_3");
		return true;
	}

	private void SourceKey(string payload)
	{
		if ((bool)native && !string.IsNullOrWhiteSpace(payload))
		{
			string[] array = payload.Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 1; i < array.Length; i++)
			{
				if (array[i].StartsWith("Extra", StringComparison.OrdinalIgnoreCase) && array[i].EndsWith("SoundName", StringComparison.OrdinalIgnoreCase))
				{
					native.GetComponent<CFWeaponSoundPlayer>()?.PlayRole(array[i]);
				}
			}
		}
		if (releasePending && payload.Split(' ').Any((string k) => k.Equals("skill_3", StringComparison.OrdinalIgnoreCase)))
		{
			LastWaveSourceTime = (native ? native.sourceTime : 0.033f);
			EmitWave();
		}
	}

	private void Update()
	{
		if ((bool)actor && actor.Role == CFNanoRole.Hero)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				if (actor.IsPlayer)
				{
					if (!PauseMenu.isPaused && !actor.Mode.Match.MenuOpen && !CFViewmodelTuner.IsAnyOpen)
					{
						CFNanoHeroTester component = actor.Mode.GetComponent<CFNanoHeroTester>();
						if ((object)component == null || !component.IsOpen)
						{
							goto IL_00b5;
						}
					}
					CancelCharge();
				}
				goto IL_00b5;
			}
		}
		if (Burning || Charging || (bool)roleBody)
		{
			ResetState();
		}
		return;
		IL_00b5:
		if (!PauseMenu.isPaused)
		{
			AdvanceSkills(Time.deltaTime);
		}
	}

	public void AdvanceSkills(float seconds)
	{
		if (seconds < 0f || !float.IsFinite(seconds))
		{
			throw new ArgumentOutOfRangeException("seconds");
		}
		if (!ValidOwner)
		{
			if (Burning || Charging || releasePending || (bool)roleBody)
			{
				ResetState();
			}
			return;
		}
		Bind();
		if (releasePoseLeft > 0f)
		{
			releasePoseLeft = Mathf.Max(0f, releasePoseLeft - seconds);
			if (releasePoseLeft == 0f)
			{
				Phase = "idle";
				if ((bool)Hands)
				{
					Hands.ExternalPoseLocked = false;
				}
			}
		}
		burnCooldown = Mathf.Max(0f, burnCooldown - seconds);
		waveCooldown = Mathf.Max(0f, waveCooldown - seconds);
		if (debuffLeft > 0f)
		{
			debuffLeft = Mathf.Max(0f, debuffLeft - seconds);
			if (debuffLeft == 0f && (bool)runtime)
			{
				runtime.MeleePower = 1f;
			}
		}
		if (Burning)
		{
			float num = Mathf.Min(seconds, burnLeft);
			burnLeft -= num;
			auraTick -= num;
			while (auraTick <= 1E-05f)
			{
				AuraDamage();
				auraTick += 0.1f;
			}
			if (burnLeft <= 0f)
			{
				debuffLeft = 1f;
				if ((bool)runtime)
				{
					runtime.MeleePower = 0.8f;
				}
				SetBurningPresentation(value: false);
				if ((bool)aura)
				{
					aura.Finish();
				}
				auraRoot = null;
				aura = null;
				PlayBody("3rd_n_hero_nezha_combustion_debuff");
				Phase = "combustion_end";
			}
		}
		if (Charging)
		{
			ChargeSeconds = Mathf.Min(2f, ChargeSeconds + seconds);
			float num2 = NativeLength("Skill_1", 1.066f);
			if (!loopStarted && ChargeSeconds >= num2)
			{
				loopStarted = true;
				Phase = "wave_charge";
				if ((bool)Hands && Hands.PlayNamed("Skill_2") && (bool)Hands.Native)
				{
					Hands.Native.loop = true;
				}
			}
			if (ChargeSeconds >= 2f || (ChargeSeconds >= 0.3f && (!inputHeld || Keyboard.current == null || !Keyboard.current.rKey.isPressed)))
			{
				ReleaseBlazeWave();
			}
		}
		if (releasePending)
		{
			releaseLeft -= seconds;
			if (!native && releaseLeft <= 0f)
			{
				LastWaveSourceTime = 0.033f;
				EmitWave();
			}
		}
	}

	public void CancelCharge()
	{
		if (Charging || releasePending || !(releasePoseLeft <= 0f))
		{
			if ((bool)Hands)
			{
				Hands.ExternalPoseLocked = false;
			}
			Charging = (releasePending = false);
			releasePoseLeft = 0f;
			ChargeSeconds = 0f;
			Phase = "idle";
			if ((bool)Hands)
			{
				Hands.PlayNamed("idle_0");
			}
		}
	}

	public float StartupEndSeconds()
	{
		CFSourceAnimation cFSourceAnimation = (((bool)Hands && (bool)Hands.Native) ? Hands.Native.motion : actor.HeroProfile?.hands?.GetComponent<CFNativeWeaponPlayer>()?.motion)?.animations.FirstOrDefault((CFSourceAnimation c) => c.name == "Skill_1");
		if (cFSourceAnimation != null)
		{
			for (int num = 0; num < cFSourceAnimation.events.Length; num++)
			{
				if (cFSourceAnimation.times[num] > 0 && cFSourceAnimation.events[num].Split(' ').Any((string t) => t.Equals("end", StringComparison.OrdinalIgnoreCase)))
				{
					return (float)cFSourceAnimation.times[num] * 0.001f;
				}
			}
		}
		return 0.7f;
	}

	private float NativeLength(string clip, float fallback)
	{
		CFSourceAnimation cFSourceAnimation = (((bool)Hands && (bool)Hands.Native) ? Hands.Native.motion : actor.HeroProfile?.hands?.GetComponent<CFNativeWeaponPlayer>()?.motion)?.animations.FirstOrDefault((CFSourceAnimation x) => x.name == clip);
		if (cFSourceAnimation == null || !(cFSourceAnimation.times?.Length > 0))
		{
			return fallback;
		}
		return (float)cFSourceAnimation.times[cFSourceAnimation.times.Length - 1] * 0.001f;
	}

	private void SetBurningPresentation(bool value)
	{
		if ((bool)Hands && (bool)Hands.Native)
		{
			Hands.Native.GetComponent<CFHeroWeaponEffects>()?.SetNezhaCombustion(value);
		}
	}

	private void PlayBody(string effect)
	{
		PlayNativeWorldFx(actor, effect);
	}

	public static CFHeroFxPlayback PlayNativeWorldFx(CFNanoActor subject, string effect, bool loop = false, float rate = 1f)
	{
		if (!subject)
		{
			return null;
		}
		Transform transform = (subject.Visual ? subject.Visual.transform : subject.transform);
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(effect);
		if (cFHeroFxTimeline == null)
		{
			return null;
		}
		GameObject gameObject = new GameObject("CF Nezha original " + effect);
		gameObject.transform.SetParent(subject.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = transform.position;
		gameObject.transform.rotation = transform.rotation;
		Transform transform2 = new GameObject("Source attachment frame").transform;
		transform2.SetParent(gameObject.transform, worldPositionStays: false);
		CFNezhaFxTarget cFNezhaFxTarget = gameObject.AddComponent<CFNezhaFxTarget>();
		cFNezhaFxTarget.target = transform;
		cFNezhaFxTarget.proxy = transform2;
		List<Transform> list = new List<Transform>();
		List<Transform> list2 = new List<Transform>();
		Transform[] componentsInChildren = transform.GetComponentsInChildren<Transform>(includeInactive: true);
		foreach (string attach in (from k in cFHeroFxTimeline.keys
			where k.positionMode >= 3 && !string.IsNullOrWhiteSpace(k.attach)
			select k.attach.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			Transform transform3 = componentsInChildren.FirstOrDefault((Transform t) => string.Equals(t.name.Trim(), attach, StringComparison.OrdinalIgnoreCase) || string.Equals(t.name.Trim(), "Socket_" + attach, StringComparison.OrdinalIgnoreCase));
			if ((bool)transform3)
			{
				Transform transform4 = new GameObject(attach).transform;
				transform4.SetParent(transform2, worldPositionStays: false);
				list.Add(transform3);
				list2.Add(transform4);
			}
		}
		cFNezhaFxTarget.originals = list.ToArray();
		cFNezhaFxTarget.frames = list2.ToArray();
		cFNezhaFxTarget.CopyFrames();
		CFHeroFxPlayback cFHeroFxPlayback = gameObject.AddComponent<CFHeroFxPlayback>();
		cFHeroFxPlayback.timeline = CFNezhaFxPresentation.Adapt(cFHeroFxTimeline);
		cFHeroFxPlayback.attachmentRoot = transform2;
		cFHeroFxPlayback.repeat = loop;
		cFHeroFxPlayback.playbackRate = rate;
		cFNezhaFxTarget.playback = cFHeroFxPlayback;
		cFHeroFxPlayback.Advance(0f);
		return cFHeroFxPlayback;
	}

	public static void WorldAttack(CFNanoActor actor, string action, int combo)
	{
		if ((bool)actor && !actor.IsPlayer && (bool)actor.Visual)
		{
			bool flag = actor.GetComponent<CFNezhaSkills>()?.Burning ?? false;
			string text = ((action == "heavy") ? "bigshot" : ((action == "attack") ? ("combo_" + Mathf.Clamp(combo, 1, 2)) : null));
			if (text != null)
			{
				PlayNativeWorldFx(actor, "3rd_n_hero_nezha_" + (flag ? "fire_" : "") + text, loop: false, CFNanoMelee.Rate(actor, action == "heavy"));
			}
		}
	}

	private void AuraDamage()
	{
		if (DiagnosticsNoDamage)
		{
			return;
		}
		foreach (CFNanoActor item in actor.Mode.Actors.Where((CFNanoActor t) => (bool)t && t.Alive && t.Zombie && Vector3.Distance(t.AimPoint, actor.AimPoint) <= 4.2f && CFNanoBrain.Visible(actor, t)))
		{
			float hP = item.HP;
			item.Hurt(FinalCombustion ? 200 : 150, actor, knife: false, head: false, actor.CurrentWeapon);
			if (FinalCombustion)
			{
				actor.HP = Mathf.Min(actor.MaxHP, actor.HP + Mathf.Max(0f, hP - item.HP) * 0.4f);
				actor.SyncHealth();
			}
			if (UnityEngine.Random.value < 0.3f)
			{
				CFNezhaBurn.Apply(item, actor);
			}
		}
	}

	public void MeleeContact(CFNanoActor target)
	{
		if (Burning && (bool)target && target.Alive && target.Zombie)
		{
			CFNezhaBurn.Apply(target, actor);
		}
	}

	private void EmitWave()
	{
		if (releasePending && Eligible)
		{
			releasePending = false;
			WavesEmitted += 3;
			Vector3 vector = (actor.IsPlayer ? Vector3.ProjectOnPlane(actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward, Vector3.up).normalized : Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.forward;
			}
			Vector3 vector2 = actor.transform.position;
			if (Physics.Raycast(vector2 + Vector3.up * 2f, Vector3.down, out var hitInfo, 5f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				vector2 = hitInfo.point;
			}
			for (int i = -1; i <= 1; i++)
			{
				GameObject gameObject = new GameObject("CF Nezha BlazeWave " + ((i == 0) ? 1000 : 1001));
				gameObject.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
				gameObject.transform.position = vector2 + Vector3.up * 0.5f + Vector3.Cross(Vector3.up, vector) * ((float)i * 1.4f);
				gameObject.transform.rotation = Quaternion.LookRotation(vector);
				CFNezhaWave cFNezhaWave = gameObject.AddComponent<CFNezhaWave>();
				cFNezhaWave.owner = actor;
				cFNezhaWave.DiagnosticsNoDamage = DiagnosticsNoDamage;
				cFNezhaWave.direction = vector;
				cFNezhaWave.width = ((i == 0) ? 1.5f : 1.3f);
				CFHeroFxPlayback.Play(CFHeroFxLibrary.Load()?.Find("3rd_n_hero_nezha_blazewave_projectile"), gameObject.transform, loop: true);
			}
			CFNezhaSkillAssets cFNezhaSkillAssets = CFNezhaSkillAssets.Load();
			if ((bool)cFNezhaSkillAssets)
			{
				actor.PlaySound(cFNezhaSkillAssets.waveShot, 0.8f);
			}
			PlayBody("3rd_n_hero_nezha_skill_attack");
		}
	}

	private void LateUpdate()
	{
		if (!actor || !actor.Visual)
		{
			return;
		}
		string wanted = ((!Charging) ? ((releasePoseLeft > 0f) ? "M-Skill3-FireTipped_Spear_Nezha" : null) : (loopStarted ? "M-Skill2-FireTipped_Spear_Nezha" : "M-Skill1-FireTipped_Spear_Nezha"));
		if (wanted == null)
		{
			if (hadBodyControl)
			{
				hadBodyControl = false;
				actor.Visual.ResumeTrainingAnimation();
			}
			return;
		}
		CFCharacterPlayer component = actor.Visual.GetComponent<CFCharacterPlayer>();
		if (!component)
		{
			return;
		}
		hadBodyControl = true;
		if (component.CurrentClip == wanted)
		{
			return;
		}
		for (int i = 0; i < component.libraries.Length; i++)
		{
			int num = Array.FindIndex(component.libraries[i].clipNames, (string n) => n == wanted);
			if (num >= 0)
			{
				component.loop = Charging && loopStarted;
				component.speed = 1f;
				component.Play(i, num);
				break;
			}
		}
	}

	private void OnDisable()
	{
		ResetState();
	}
}
