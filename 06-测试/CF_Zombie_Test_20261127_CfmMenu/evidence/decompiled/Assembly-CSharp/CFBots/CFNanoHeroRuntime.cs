using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1200)]
public class CFNanoHeroRuntime : MonoBehaviour
{
	public CFNanoActor actor;

	private int ammo = 60;

	private float barrier;

	private int saviorRifleAmmo = 80;

	private int saviorBombAmmo = 3;

	public float MeleePower = 1f;

	public static float LocalMouseScale = 1f;

	private bool tubeReload;

	private int formSerial;

	private int reloadSerial;

	private float fireAt;

	private float secondaryAt;

	private float barrierUntil;

	private float powerUntil;

	private float lastDamageAt;

	private float normalFov = 67.51225f;

	private float nextAmmoTick;

	private GameObject sentry;

	private GameObject scopeUI;

	public int Ammo
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.SubtletyHero)
			{
				return ammo;
			}
			return GetComponent<CFSubtletyHeroSkills>()?.Ammo ?? ammo;
		}
		private set
		{
			ammo = value;
		}
	}

	public int MaxAmmo
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.SubtletyHero)
			{
				if (!SaviorLauncher)
				{
					if (Profile != null)
					{
						return Mathf.Max(1, Profile.capacity) * ((Profile.kind != CFNanoHeroKind.TopMasterHero || FormIndex <= 0) ? 1 : 2);
					}
					return 60;
				}
				return 3;
			}
			return GetComponent<CFSubtletyHeroSkills>()?.Capacity ?? 150;
		}
	}

	public int FormIndex { get; private set; }

	public float Barrier
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.AsceticHero)
			{
				return barrier;
			}
			return GetComponent<CFAsceticHeroSkills>()?.ShieldHP ?? 0f;
		}
		private set
		{
			barrier = value;
		}
	}

	public float ReloadUntil { get; private set; }

	public bool BattleForm { get; private set; }

	public bool SaviorLauncher
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile != null && profile.kind == CFNanoHeroKind.Savior)
			{
				return FormIndex == 1;
			}
			return false;
		}
	}

	public int VaccineDoses { get; private set; } = 3;

	public int ZoomLevel { get; private set; }

	public Weapon_SO ActiveWeapon
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.SubtletyHero)
			{
				if (FormIndex <= 0 || Profile == null || !Profile.alternateRanged)
				{
					return Profile?.weapon;
				}
				return Profile.alternateWeapon;
			}
			return GetComponent<CFSubtletyHeroSkills>()?.Weapon ?? Profile.weapon;
		}
	}

	public bool UsesGun
	{
		get
		{
			if (Profile != null)
			{
				if (!Profile.ranged)
				{
					if (Profile.alternateRanged)
					{
						return FormIndex > 0;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}

	public bool UsesRanged
	{
		get
		{
			if (!UsesGun)
			{
				if (Profile != null)
				{
					return Profile.magic;
				}
				return false;
			}
			return true;
		}
	}

	public GameObject ActiveHands
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile != null && profile.kind == CFNanoHeroKind.TopMasterHero)
			{
				CFTopMasterGrenadeSkills component = GetComponent<CFTopMasterGrenadeSkills>();
				if ((object)component != null && component.Held)
				{
					return Profile.utilityHands;
				}
			}
			CFNanoHeroProfile profile2 = Profile;
			if (profile2 != null && profile2.kind == CFNanoHeroKind.MysticHero)
			{
				CFMysticHeroSkills component2 = GetComponent<CFMysticHeroSkills>();
				if ((object)component2 != null && component2.HeldMode == 2)
				{
					return Profile.skillHands;
				}
			}
			if (FormIndex <= 0 || Profile?.alternateHands == null || FormIndex > Profile.alternateHands.Length)
			{
				return Profile?.hands;
			}
			return Profile.alternateHands[FormIndex - 1];
		}
	}

	public GameObject ActiveHeld
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile != null && profile.kind == CFNanoHeroKind.MysticHero)
			{
				CFMysticHeroSkills component = GetComponent<CFMysticHeroSkills>();
				if ((object)component != null && component.HeldMode == 1)
				{
					return Profile.utilityHeld;
				}
			}
			CFNanoHeroProfile profile2 = Profile;
			if (profile2 != null && profile2.kind == CFNanoHeroKind.MysticHero)
			{
				CFMysticHeroSkills component2 = GetComponent<CFMysticHeroSkills>();
				if ((object)component2 != null && component2.HeldMode == 2)
				{
					return Profile.skillHeld;
				}
			}
			if (FormIndex <= 0 || Profile?.alternateHeld == null || FormIndex > Profile.alternateHeld.Length)
			{
				return Profile?.held;
			}
			return Profile.alternateHeld[FormIndex - 1];
		}
	}

	public string ActivePose
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile != null && profile.kind == CFNanoHeroKind.MysticHero)
			{
				CFMysticHeroSkills component = GetComponent<CFMysticHeroSkills>();
				if ((object)component != null && component.HeldMode == 1)
				{
					return "MedicalGun";
				}
			}
			if (FormIndex <= 0 || string.IsNullOrEmpty(Profile?.alternatePose))
			{
				return Profile?.pose;
			}
			return Profile.alternatePose;
		}
	}

	public bool ChangingForm { get; private set; }

	public GameObject Sentry => sentry;

	private CFNanoHeroProfile Profile
	{
		get
		{
			if (!actor)
			{
				return null;
			}
			return actor.HeroProfile;
		}
	}

	private CFNanoHands Hands => GetComponent<CFNanoHands>();

	public float SecondaryCooldown
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.TopMasterHero)
			{
				CFNanoHeroProfile profile2 = Profile;
				if (profile2 == null || profile2.kind != CFNanoHeroKind.SubtletyHero)
				{
					CFNanoHeroProfile profile3 = Profile;
					if (profile3 == null || profile3.kind != CFNanoHeroKind.MechanicHero)
					{
						CFNanoHeroProfile profile4 = Profile;
						if (profile4 == null || profile4.kind != CFNanoHeroKind.MysticHero)
						{
							CFNanoHeroProfile profile5 = Profile;
							if (profile5 == null || profile5.kind != CFNanoHeroKind.BlazeHeroNezha)
							{
								return Mathf.Max(0f, secondaryAt - Time.time);
							}
							return GetComponent<CFNezhaSkills>()?.SecondaryCooldown ?? 0f;
						}
						return GetComponent<CFMysticHeroSkills>()?.GrenadeCooldown ?? 0f;
					}
					return GetComponent<CFMechanicHeroSkills>()?.ArcaneCooldown ?? 0f;
				}
				return GetComponent<CFSubtletyHeroSkills>()?.Cooldown ?? 0f;
			}
			return GetComponent<CFTopMasterGrenadeSkills>()?.Cooldown ?? 0f;
		}
	}

	public bool NezhaWeaponBusy
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile != null && profile.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				return GetComponent<CFNezhaSkills>()?.WeaponBusy ?? false;
			}
			return false;
		}
	}

	public bool NezhaActionLocked => NezhaWeaponBusy;

	public bool ActionLocked
	{
		get
		{
			CFSunWuKongSkill component = GetComponent<CFSunWuKongSkill>();
			if ((object)component == null || !component.Busy)
			{
				CFTopMasterGrenadeSkills component2 = GetComponent<CFTopMasterGrenadeSkills>();
				if (((object)component2 == null || !component2.Busy) && !NezhaActionLocked)
				{
					CFSubtletyHeroSkills component3 = GetComponent<CFSubtletyHeroSkills>();
					if ((object)component3 == null || !component3.Busy)
					{
						CFMechanicHeroSkills component4 = GetComponent<CFMechanicHeroSkills>();
						if ((object)component4 == null || !component4.Busy)
						{
							CFMasterHeroSkills component5 = GetComponent<CFMasterHeroSkills>();
							if ((object)component5 == null || !component5.Busy)
							{
								CFMysticHeroSkills component6 = GetComponent<CFMysticHeroSkills>();
								if ((object)component6 == null || !component6.Busy)
								{
									return GetComponent<CFGhostBladeSkills>()?.Busy ?? false;
								}
							}
						}
					}
				}
			}
			return true;
		}
	}

	public float NezhaMovementMultiplier
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.BlazeHeroNezha)
			{
				return 1f;
			}
			return GetComponent<CFNezhaSkills>()?.MovementMultiplier ?? 1f;
		}
	}

	public float NezhaAnimationMultiplier
	{
		get
		{
			CFNanoHeroProfile profile = Profile;
			if (profile == null || profile.kind != CFNanoHeroKind.BlazeHeroNezha)
			{
				return 1f;
			}
			return GetComponent<CFNezhaSkills>()?.AnimationMultiplier ?? 1f;
		}
	}

	private Vector3 FireEye
	{
		get
		{
			if (!actor.IsPlayer)
			{
				return actor.Eye;
			}
			return actor.Player.GetComponent<WeaponController>().MainCamera.transform.position;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ClearStatics()
	{
		LocalMouseScale = 1f;
	}

	public void SetGhostBladeForm(bool value)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.GhostBlade)
		{
			BattleForm = value;
		}
	}

	public bool TryFinalNezhaCombustion()
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.BlazeHeroNezha)
		{
			return Nezha().UseFinalCombustion();
		}
		return false;
	}

	private CFNezhaSkills Nezha()
	{
		CFNezhaSkills cFNezhaSkills = GetComponent<CFNezhaSkills>();
		if (!cFNezhaSkills)
		{
			cFNezhaSkills = base.gameObject.AddComponent<CFNezhaSkills>();
			cFNezhaSkills.Initialize(actor, this);
		}
		return cFNezhaSkills;
	}

	public void RefillForSupply()
	{
		Ammo = MaxAmmo;
	}

	public void Initialize(CFNanoActor a)
	{
		ResetRole();
		actor = a;
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.SunWuKong)
		{
			(GetComponent<CFSunWuKongPresentation>() ?? base.gameObject.AddComponent<CFSunWuKongPresentation>()).Initialize(a);
		}
		(GetComponent<CFHeroGunRecoil>() ?? base.gameObject.AddComponent<CFHeroGunRecoil>()).Initialize(a);
		CFNanoHeroProfile profile2 = Profile;
		if (profile2 != null && profile2.kind == CFNanoHeroKind.MasterHunter)
		{
			(GetComponent<CFMasterHunterUnitySkill>() ?? base.gameObject.AddComponent<CFMasterHunterUnitySkill>()).Initialize(a);
		}
		CFNanoHeroProfile profile3 = Profile;
		if (profile3 != null && profile3.kind == CFNanoHeroKind.AsceticHero)
		{
			(GetComponent<CFAsceticHeroSkills>() ?? base.gameObject.AddComponent<CFAsceticHeroSkills>()).Initialize(a);
		}
		CFNanoHeroProfile profile4 = Profile;
		if (profile4 != null && profile4.kind == CFNanoHeroKind.DevilHunter)
		{
			(GetComponent<CFDevilHunterSkills>() ?? base.gameObject.AddComponent<CFDevilHunterSkills>()).Initialize(a);
		}
		CFNanoHeroProfile profile5 = Profile;
		if (profile5 != null && profile5.kind == CFNanoHeroKind.GhostBlade)
		{
			(GetComponent<CFGhostBladeSkills>() ?? base.gameObject.AddComponent<CFGhostBladeSkills>()).Initialize(a, this);
		}
		CFNanoHeroProfile profile6 = Profile;
		if (profile6 != null && profile6.kind == CFNanoHeroKind.BlazeHeroNezha)
		{
			Nezha().Initialize(actor, this);
		}
		CFNanoHeroProfile profile7 = Profile;
		FormIndex = ((profile7 != null && profile7.kind == CFNanoHeroKind.MechanicHero) ? 1 : 0);
		CFNanoHeroProfile profile8 = Profile;
		if (profile8 == null || profile8.kind != CFNanoHeroKind.MechanicHero)
		{
			CFNanoHeroProfile profile9 = Profile;
			if (profile9 == null || profile9.kind != CFNanoHeroKind.MechanicWomanHero)
			{
				goto IL_01a4;
			}
		}
		Mechanic();
		goto IL_01a4;
		IL_01a4:
		saviorRifleAmmo = 80;
		saviorBombAmmo = 3;
		CFNanoHeroProfile profile10 = Profile;
		if (profile10 != null && profile10.kind == CFNanoHeroKind.TopMasterHero)
		{
			(GetComponent<CFTopMasterGrenadeSkills>() ?? base.gameObject.AddComponent<CFTopMasterGrenadeSkills>()).Initialize(a);
		}
		CFNanoHeroProfile profile11 = Profile;
		if (profile11 != null && profile11.kind == CFNanoHeroKind.SubtletyHero)
		{
			Subtlety().Initialize(actor, this);
		}
		Ammo = MaxAmmo;
		VaccineDoses = 3;
		float num = (ReloadUntil = 0f);
		fireAt = (secondaryAt = num);
		nextAmmoTick = Time.time + 1f;
		lastDamageAt = Time.time;
		if (actor.IsPlayer)
		{
			normalFov = actor.Player.GetComponent<PlayerDependencies>().PlayerMovementState.NormalFOV;
		}
	}

	private CFSubtletyHeroSkills Subtlety()
	{
		return GetComponent<CFSubtletyHeroSkills>() ?? base.gameObject.AddComponent<CFSubtletyHeroSkills>();
	}

	private CFMechanicHeroSkills Mechanic()
	{
		CFMechanicHeroSkills obj = GetComponent<CFMechanicHeroSkills>() ?? base.gameObject.AddComponent<CFMechanicHeroSkills>();
		obj.Initialize(actor);
		return obj;
	}

	private CFMasterHeroSkills Master()
	{
		CFMasterHeroSkills obj = GetComponent<CFMasterHeroSkills>() ?? base.gameObject.AddComponent<CFMasterHeroSkills>();
		obj.Initialize(actor);
		return obj;
	}

	private CFMysticHeroSkills Mystic()
	{
		CFMysticHeroSkills obj = GetComponent<CFMysticHeroSkills>() ?? base.gameObject.AddComponent<CFMysticHeroSkills>();
		obj.Initialize(actor);
		return obj;
	}

	public bool ToggleSavior()
	{
		if ((bool)actor && !actor.IsPlayer && Time.time < secondaryAt)
		{
			return false;
		}
		CFNanoHeroProfile profile = Profile;
		if (profile == null || profile.kind != CFNanoHeroKind.Savior || !actor.Alive || !actor.Mode.Fighting || PauseMenu.isPaused || ChangingForm || Time.time < ReloadUntil || ((bool)Hands && (Hands.Drawing || Hands.ExternalPoseLocked)))
		{
			return false;
		}
		if (SaviorLauncher)
		{
			saviorBombAmmo = Ammo;
		}
		else
		{
			saviorRifleAmmo = Ammo;
		}
		if (!actor.IsPlayer)
		{
			secondaryAt = Time.time + 5f;
		}
		FormIndex = 1 - FormIndex;
		Ammo = (SaviorLauncher ? saviorBombAmmo : saviorRifleAmmo);
		ChangingForm = true;
		Hands?.SetSaviorMode(SaviorLauncher);
		StartCoroutine(FinishSaviorToggle());
		Debug.Log("[CF Savior] mode=" + (SaviorLauncher ? "launcher" : "rifle"));
		return true;
	}

	private IEnumerator FinishSaviorToggle()
	{
		yield return new WaitForSeconds(0.733f);
		ChangingForm = false;
	}

	public void ResetRole()
	{
		GetComponent<CFSunWuKongPresentation>()?.Clear();
		GetComponent<CFSunWuKongSkill>()?.ResetState();
		GetComponent<CFMasterHunterUnitySkill>()?.ResetState();
		GetComponent<CFNanoUnityFov>()?.Restore();
		GetComponent<CFTopMasterGrenadeSkills>()?.ResetState();
		GetComponent<CFAsceticHeroSkills>()?.ResetState();
		GetComponent<CFSubtletyHeroSkills>()?.ResetState();
		GetComponent<CFMechanicHeroSkills>()?.ResetState();
		GetComponent<CFMasterHeroSkills>()?.ResetState();
		GetComponent<CFMysticHeroSkills>()?.ResetState();
		GetComponent<CFDevilHunterSkills>()?.ResetState();
		GetComponent<CFGhostBladeSkills>()?.ResetState();
		GetComponent<CFNezhaSkills>()?.ResetState();
		StopAllCoroutines();
		ChangingForm = false;
		formSerial++;
		if ((bool)Hands)
		{
			Hands.SkipNextDraw = false;
		}
		reloadSerial++;
		tubeReload = false;
		CloseScope();
		if ((bool)actor && actor.IsPlayer)
		{
			actor.Player.GetComponent<PlayerDependencies>().Crosshair.SetVisibility(visible: true);
		}
		ReloadUntil = 0f;
		Barrier = 0f;
		BattleForm = false;
		FormIndex = 0;
		MeleePower = 1f;
		powerUntil = 0f;
		if ((bool)sentry)
		{
			sentry.SetActive(value: false);
			UnityEngine.Object.Destroy(sentry);
		}
		sentry = null;
		CFNanoHeroProjectile[] array = UnityEngine.Object.FindObjectsByType<CFNanoHeroProjectile>();
		foreach (CFNanoHeroProjectile cFNanoHeroProjectile in array)
		{
			if (cFNanoHeroProjectile.owner == actor)
			{
				cFNanoHeroProjectile.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(cFNanoHeroProjectile.gameObject);
			}
		}
	}

	public float Absorb(float damage, CFNanoActor attacker = null)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.AsceticHero)
		{
			return GetComponent<CFAsceticHeroSkills>()?.Absorb(damage, attacker) ?? damage;
		}
		CFNanoHeroProfile profile2 = Profile;
		if (profile2 != null && profile2.kind == CFNanoHeroKind.GhostBlade && (bool)GetComponent<CFGhostBladeSkills>())
		{
			damage = GetComponent<CFGhostBladeSkills>().Defend(damage, attacker);
		}
		lastDamageAt = Time.time;
		if (Barrier <= 0f)
		{
			return damage;
		}
		float num = Mathf.Min(Barrier, damage);
		Barrier -= num;
		if (Barrier <= 0f)
		{
			Blast(CFNanoOriginalRules.ShieldBoomDamage(actor, 4000f), CFNanoOriginalRules.ShieldBoomRange(actor, 6f), slow: true);
		}
		return damage - num;
	}

	public bool UseSkill()
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.TopMasterHero)
		{
			CFTopMasterGrenadeSkills component = GetComponent<CFTopMasterGrenadeSkills>();
			if ((object)component != null && component.Held)
			{
				return false;
			}
		}
		if (!CFNanoBotControls.AttacksAllowed(actor))
		{
			return false;
		}
		CFNanoHeroProfile profile2 = Profile;
		if (profile2 == null)
		{
			return false;
		}
		if (profile2.kind == CFNanoHeroKind.SunWuKong)
		{
			return (GetComponent<CFSunWuKongSkill>() ?? base.gameObject.AddComponent<CFSunWuKongSkill>()).TryUse(actor);
		}
		if (profile2.kind == CFNanoHeroKind.HumanBoss || profile2.kind == CFNanoHeroKind.Savior || profile2.kind == CFNanoHeroKind.WomanHumanBoss || profile2.kind == CFNanoHeroKind.DevilHunter || profile2.kind == CFNanoHeroKind.SubtletyHero)
		{
			return false;
		}
		if (profile2.kind == CFNanoHeroKind.MasterHunter)
		{
			return GetComponent<CFMasterHunterUnitySkill>().Use();
		}
		if (profile2.kind == CFNanoHeroKind.AsceticHero)
		{
			return GetComponent<CFAsceticHeroSkills>().UseShield();
		}
		if (profile2.kind == CFNanoHeroKind.MechanicHero || profile2.kind == CFNanoHeroKind.MechanicWomanHero)
		{
			return Mechanic().UseSentry();
		}
		if (profile2.kind == CFNanoHeroKind.MasterHumanHero)
		{
			return Master().UseSkill();
		}
		if (profile2.kind == CFNanoHeroKind.MysticHero)
		{
			return Mystic().UseMedical();
		}
		if (profile2.kind == CFNanoHeroKind.GhostBlade)
		{
			return GetComponent<CFGhostBladeSkills>().ChangeStance();
		}
		if (profile2.kind == CFNanoHeroKind.DevilHunter)
		{
			return GetComponent<CFDevilHunterSkills>().UseSkill();
		}
		if (profile2.kind == CFNanoHeroKind.BlazeHeroNezha)
		{
			return Nezha().UseCombustion();
		}
		actor.SkillReadyAt = Time.time + CFNanoOriginalRules.Cooldown(actor, profile2.cooldown);
		actor.Visual?.PlayAction("skill");
		Hands?.PlayNamed("skill", "Skill_1", "Skill1_1", "changemode", "change_01", "bigshot");
		actor.PlaySound(actor.Mode.Native ? actor.Mode.Native.heroSkill : null, 0.7f);
		switch (profile2.kind)
		{
		case CFNanoHeroKind.HumanBoss:
		case CFNanoHeroKind.WomanHumanBoss:
			actor.ShieldUntil = Time.time + 3f;
			actor.SpeedUntil = Time.time + 3f;
			Dash();
			break;
		case CFNanoHeroKind.Savior:
			Ammo = MaxAmmo;
			ReloadUntil = 0f;
			actor.ShieldUntil = Time.time + 2f;
			break;
		case CFNanoHeroKind.MasterHumanHero:
			Blast(5000f, 8f, slow: true);
			break;
		case CFNanoHeroKind.MasterHunter:
			actor.HiddenUntil = Time.time + 4f;
			actor.SpeedUntil = Time.time + 7f;
			break;
		case CFNanoHeroKind.AsceticHeroSavageFist:
			Barrier = CFNanoOriginalRules.ShieldAmount(actor, 5000f);
			barrierUntil = Time.time + CFNanoOriginalRules.SkillDuration(actor, 6f);
			actor.ShieldUntil = 0f;
			break;
		case CFNanoHeroKind.MysticHero:
			StartCoroutine(UtilityLaunch(null, Hands ? Hands.TransientFire(profile2.skillHands) : 0.5f, 1000f, 6f, 20f, field: true, 1));
			break;
		case CFNanoHeroKind.MechanicHero:
			SpawnSentry();
			break;
		case CFNanoHeroKind.MasterHunterDragon:
			powerUntil = Time.time + 6f;
			actor.DamageBonusUntil = powerUntil;
			actor.ShieldUntil = Time.time + 2f;
			Ammo = MaxAmmo;
			break;
		case CFNanoHeroKind.TopMasterHero:
			ChangeForm((FormIndex + 1) % 2);
			Ammo = Mathf.Min(Ammo, MaxAmmo);
			break;
		case CFNanoHeroKind.MasterHunterPhantom:
			actor.HiddenUntil = Time.time + 4f;
			actor.SpeedUntil = Time.time + 6f;
			Dash();
			break;
		case CFNanoHeroKind.MechanicWomanHero:
			ChangeForm((FormIndex + 1) % 2);
			Ammo = MaxAmmo;
			break;
		case CFNanoHeroKind.MasterHeroAssassin:
			actor.HiddenUntil = Time.time + 2f;
			powerUntil = Time.time + 5f;
			MeleePower = 1.35f;
			Dash();
			break;
		case CFNanoHeroKind.MasterHeroTerracotta:
			Barrier = 3000f;
			barrierUntil = Time.time + 5f;
			Blast(3500f, 7f, slow: true);
			break;
		case CFNanoHeroKind.HeroVeteran:
			Ammo = MaxAmmo;
			actor.InfiniteAmmoUntil = Time.time + 7f;
			actor.ShieldUntil = Time.time + 3f;
			break;
		case CFNanoHeroKind.HumanHeroTerminator:
			Hands?.PlayNamed("Skill1_1");
			actor.ShieldUntil = Time.time + 3f;
			actor.SpeedUntil = Time.time + 3f;
			Dash();
			Heal(2000f);
			break;
		}
		if ((profile2.kind == CFNanoHeroKind.Savior || profile2.kind == CFNanoHeroKind.WomanHumanBoss) && !GetComponent<CFNanoNativeShield>())
		{
			base.gameObject.AddComponent<CFNanoNativeShield>();
		}
		if (actor.IsPlayer)
		{
			actor.Mode.Notify(profile2.label + " · " + profile2.skillHint);
		}
		return true;
	}

	private void Heal(float hp)
	{
		actor.HP = Mathf.Min(actor.MaxHP, actor.HP + hp);
		actor.SyncHealth();
	}

	private void ChangeForm(int form)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile == null || profile.kind != CFNanoHeroKind.MechanicHero)
		{
			CFNanoHeroProfile profile2 = Profile;
			if (profile2 == null || profile2.kind != CFNanoHeroKind.MechanicWomanHero)
			{
				goto IL_0041;
			}
		}
		GetComponent<CFMechanicHeroSkills>()?.StopFire();
		goto IL_0041;
		IL_0041:
		CloseScope();
		reloadSerial++;
		tubeReload = false;
		ReloadUntil = 0f;
		FormIndex = form;
		int serial = ++formSerial;
		if ((bool)Hands && (bool)Hands.Native)
		{
			CFSourceAnimation cFSourceAnimation = Hands.Native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name.Equals("changemode", StringComparison.OrdinalIgnoreCase) || a.name == "change_01");
			if (cFSourceAnimation != null)
			{
				ChangingForm = true;
				Hands.PlayNamed(cFSourceAnimation.name);
				StartCoroutine(FinishForm(serial, (float)cFSourceAnimation.times.Last() * 0.001f));
				return;
			}
		}
		ChangingForm = false;
		actor.RefreshModel();
	}

	private IEnumerator FinishForm(int serial, float seconds)
	{
		yield return new WaitForSeconds(seconds);
		if (serial == formSerial && (bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero)
		{
			ChangingForm = false;
			if ((bool)Hands)
			{
				Hands.SkipNextDraw = true;
			}
			actor.RefreshModel();
		}
	}

	public void ApplySubtletyForm(int form)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.SubtletyHero)
		{
			ChangeForm(form);
		}
	}

	public bool SelectWeaponForm(int form)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.TopMasterHero)
		{
			CFTopMasterGrenadeSkills component = GetComponent<CFTopMasterGrenadeSkills>();
			if ((object)component != null && component.Held)
			{
				CFTopMasterGrenadeSkills component2 = GetComponent<CFTopMasterGrenadeSkills>();
				if (component2.Busy)
				{
					return false;
				}
				component2.PutAway();
			}
		}
		CFNanoHeroProfile profile2 = Profile;
		if (profile2 != null && profile2.kind == CFNanoHeroKind.SubtletyHero)
		{
			return Subtlety().SelectForm(form);
		}
		CFNanoHeroProfile profile3 = Profile;
		if (profile3 != null && profile3.kind == CFNanoHeroKind.MysticHero && form == 0)
		{
			GetComponent<CFMysticHeroSkills>()?.EquipPrimary();
			return true;
		}
		if (Profile == null || !actor.Alive || !actor.Mode.Fighting || ChangingForm || ActionLocked || Time.time < ReloadUntil)
		{
			return false;
		}
		if (Profile.kind == CFNanoHeroKind.MechanicHero)
		{
			GetComponent<CFMechanicHeroSkills>()?.StopFire();
		}
		GameObject[] alternateHands = Profile.alternateHands;
		int num = ((alternateHands != null) ? alternateHands.Length : 0);
		if (form < 0 || form > num)
		{
			return false;
		}
		ChangeForm(form);
		Ammo = Mathf.Min(Ammo, MaxAmmo);
		return true;
	}

	public bool UseUtility(CFNanoActor target = null)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.TopMasterHero)
		{
			return GetComponent<CFTopMasterGrenadeSkills>().Equip();
		}
		CFNanoHeroProfile profile2 = Profile;
		if (profile2 != null && profile2.kind == CFNanoHeroKind.SubtletyHero)
		{
			return Subtlety().BeginRevenge(target);
		}
		CFNanoHeroProfile profile3 = Profile;
		if (profile3 == null || profile3.kind != CFNanoHeroKind.MechanicHero)
		{
			CFNanoHeroProfile profile4 = Profile;
			if (profile4 == null || profile4.kind != CFNanoHeroKind.MechanicWomanHero)
			{
				CFNanoHeroProfile profile5 = Profile;
				if (profile5 != null && profile5.kind == CFNanoHeroKind.MysticHero)
				{
					return Mystic().UseGrenade(target);
				}
				if (!CFNanoBotControls.AttacksAllowed(actor))
				{
					return false;
				}
				CFNanoHeroProfile profile6 = Profile;
				if (profile6 != null && profile6.kind == CFNanoHeroKind.MysticHero)
				{
					if (actor.Alive && actor.Mode.Fighting && Time.time >= actor.SkillReadyAt)
					{
						actor.UseSkill();
						return true;
					}
					return false;
				}
				if (ChangingForm)
				{
					return false;
				}
				if (Profile == null || !Profile.utilityHands || Profile.kind == CFNanoHeroKind.MysticHero || Time.time < secondaryAt || !actor.Alive || !actor.Mode.Fighting)
				{
					return false;
				}
				secondaryAt = Time.time + ((Profile.kind == CFNanoHeroKind.TopMasterHero) ? 15f : CFNanoOriginalRules.UtilityCooldown(actor, 8f));
				float delay = (Hands ? Hands.TransientFire(Profile.utilityHands) : 0.6f);
				int num = ((Profile.kind == CFNanoHeroKind.TopMasterHero) ? 2 : 0);
				StartCoroutine(UtilityLaunch(target, delay, (num == 2) ? 1200 : 3000, (num == 2) ? 7 : 5, 24f, num == 2, num));
				return true;
			}
		}
		return Mechanic().UseArcane(target);
	}

	private IEnumerator UtilityLaunch(CFNanoActor target, float delay, float damage, float radius, float speed, bool field, int element)
	{
		if (delay > 0f)
		{
			yield return new WaitForSeconds(delay);
		}
		if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero && actor.Mode.Fighting && CFNanoBotControls.AttacksAllowed(actor))
		{
			Launch(target, damage, radius, speed, field, element, utility: true);
			actor.PlaySound(Profile.utilitySound, 0.7f);
		}
	}

	private void Dash()
	{
		Vector3 dir = (actor.IsPlayer ? Vector3.ProjectOnPlane(actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward, Vector3.up).normalized : actor.transform.forward);
		StartCoroutine(MoveDash(dir));
	}

	private IEnumerator MoveDash(Vector3 dir)
	{
		GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.35f);
		float end = Time.time + 0.23f;
		while ((bool)actor && actor.Alive && Time.time < end)
		{
			if (!PauseMenu.isPaused && CFNanoBotControls.MovementAllowed(actor))
			{
				float num = 10f * Time.fixedDeltaTime;
				if (Physics.Raycast(actor.transform.position + Vector3.up, dir, num + 0.4f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					break;
				}
				if (actor.IsPlayer)
				{
					if (CFHeroDashMotion.Move(actor.GetComponent<Rigidbody>(), dir, num) < num - 0.001f)
					{
						break;
					}
				}
				else if ((bool)actor.Agent && actor.Agent.isOnNavMesh)
				{
					actor.Agent.Move(dir * num);
				}
			}
			yield return new WaitForFixedUpdate();
		}
	}

	public void Alternate()
	{
		CFNanoHeroProfile profile = Profile;
		if ((profile != null && profile.kind == CFNanoHeroKind.SubtletyHero) || (profile != null && profile.kind == CFNanoHeroKind.MechanicHero) || (profile != null && profile.kind == CFNanoHeroKind.MysticHero) || profile == null || !actor.Alive || !actor.Mode.Fighting)
		{
			return;
		}
		if (UsesGun)
		{
			if (Ammo >= MaxAmmo || !(Time.time >= ReloadUntil))
			{
				return;
			}
			Hands?.StopSaviorFire();
			CloseScope();
			if (profile.kind == CFNanoHeroKind.TopMasterHero && FormIndex == 0)
			{
				tubeReload = true;
				StartCoroutine(ReloadTube(++reloadSerial));
				return;
			}
			float b = (SaviorLauncher ? NativeDuration("reload_A") : NativeDuration("reload", "reload_0")) ?? 2.8f;
			ReloadUntil = Time.time + Mathf.Max(0.2f, b);
			if (SaviorLauncher)
			{
				Hands?.PlayNamed("reload_A");
			}
			else
			{
				Hands?.PlayNamed("reload", "reload_0");
			}
			actor.Visual?.PlayAction("reload");
			if (profile.kind != CFNanoHeroKind.Savior)
			{
				actor.PlaySound(profile.impactSound, 0.5f);
			}
		}
		else
		{
			if (Time.time < secondaryAt)
			{
				return;
			}
			switch (profile.kind)
			{
			case CFNanoHeroKind.MysticHero:
				if (VaccineDoses > 0)
				{
					CFNanoActor cFNanoActor = NearestZombie(6f, normalOnly: true);
					if ((bool)cFNanoActor)
					{
						VaccineDoses--;
						secondaryAt = Time.time + 15f;
						Hands?.Transient(profile.utilityHands, 1.6f, "combo_1");
						StartCoroutine(Cure(cFNanoActor));
					}
				}
				break;
			case CFNanoHeroKind.MechanicHero:
			case CFNanoHeroKind.MechanicWomanHero:
				UseUtility();
				break;
			case CFNanoHeroKind.BlazeHeroNezha:
				Nezha().BeginBlazeWave();
				break;
			case CFNanoHeroKind.MasterHeroAssassin:
			case CFNanoHeroKind.HumanHeroTerminator:
				secondaryAt = Time.time + 9f;
				Hands?.PlayNamed("skill2", "bigshot");
				Launch(null, 2800f, 3f, 30f, field: false, 0);
				break;
			case CFNanoHeroKind.MasterHeroTerracotta:
			case CFNanoHeroKind.AsceticHeroSavageFist:
				secondaryAt = Time.time + 12f;
				Hands?.PlayNamed("skill2", "bigshot");
				Blast(4000f, 7f, slow: true);
				break;
			case CFNanoHeroKind.MasterHunterDragon:
			case CFNanoHeroKind.TopMasterHero:
			case CFNanoHeroKind.SubtletyHero:
			case CFNanoHeroKind.MasterHunterPhantom:
			case CFNanoHeroKind.HeroVeteran:
				break;
			}
		}
	}

	private IEnumerator ReloadTube(int serial)
	{
		float num = NativeDuration("reload_0") ?? 0.5f;
		ReloadUntil = Time.time + num;
		Hands?.PlayNamed("reload_0");
		yield return new WaitForSeconds(num);
		while (serial == reloadSerial && (bool)actor && actor.Alive && UsesGun && Ammo < MaxAmmo)
		{
			float num2 = NativeDuration("reload_1") ?? 0.5f;
			ReloadUntil = Time.time + num2;
			Hands?.PlayNamed("reload_1");
			yield return new WaitForSeconds(num2);
			if (serial != reloadSerial)
			{
				yield break;
			}
			Ammo++;
		}
		if (serial == reloadSerial)
		{
			Hands?.PlayNamed("reload_2");
			ReloadUntil = 0f;
			tubeReload = false;
		}
	}

	private CFNanoActor NearestZombie(float range, bool normalOnly = false)
	{
		return (from a in actor.Mode.Actors
			where (bool)a && a.Alive && a.Zombie && (!normalOnly || a.Role == CFNanoRole.NanoGhost) && Vector3.Distance(a.AimPoint, FireEye) < range && CFNanoBrain.Visible(actor, a) && (!actor.IsPlayer || Vector3.Angle(Direction(null), a.AimPoint - FireEye) < 35f)
			orderby Vector3.Distance(a.AimPoint, FireEye)
			select a).FirstOrDefault();
	}

	private IEnumerator Cure(CFNanoActor target)
	{
		float seconds = 0.6f;
		CFSourceAnimation cFSourceAnimation = (Profile.utilityHands?.GetComponent<CFNativeWeaponPlayer>())?.motion.animations.FirstOrDefault((CFSourceAnimation c) => c.name == "combo_1");
		if (cFSourceAnimation != null)
		{
			CFNanoMelee.TimedEvent timedEvent = CFNanoMelee.Events(cFSourceAnimation, 1f).FirstOrDefault((CFNanoMelee.TimedEvent e) => e.key.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0);
			if (timedEvent.time > 0f)
			{
				seconds = timedEvent.time;
			}
		}
		yield return new WaitForSeconds(seconds);
		if (!actor || !actor.Alive)
		{
			yield break;
		}
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.MysticHero && (bool)target && target.Alive && target.Role == CFNanoRole.NanoGhost && !(Vector3.Distance(target.AimPoint, FireEye) > 6f) && CFNanoBrain.Visible(actor, target))
		{
			target.Soldier();
			target.InvulnerableUntil = Time.time + 2f;
			if (actor.IsPlayer)
			{
				actor.Mode.Notify("VACCINE · ĐỒNG ĐỘI ĐÃ ĐƯỢC CHỮA");
			}
		}
	}

	private float? NativeDuration(params string[] clips)
	{
		CFSourceAnimation cFSourceAnimation = ((!ActiveHands) ? null : ActiveHands.GetComponent<CFNativeWeaponPlayer>()?.motion)?.animations.FirstOrDefault((CFSourceAnimation a) => clips.Any((string c) => c.Equals(a.name, StringComparison.OrdinalIgnoreCase)));
		if (cFSourceAnimation != null)
		{
			return (float)cFSourceAnimation.times.Last() * 0.001f;
		}
		return null;
	}

	public bool Fire(CFNanoActor target, bool heavy)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.TopMasterHero)
		{
			CFTopMasterGrenadeSkills component = GetComponent<CFTopMasterGrenadeSkills>();
			if ((object)component != null && component.Held)
			{
				if (!heavy)
				{
					return GetComponent<CFTopMasterGrenadeSkills>().Throw(target);
				}
				return false;
			}
		}
		CFNanoHeroProfile profile2 = Profile;
		if (profile2 != null && profile2.kind == CFNanoHeroKind.Savior && heavy)
		{
			if (actor.IsPlayer)
			{
				Mouse current = Mouse.current;
				if (current == null || !current.rightButton.wasPressedThisFrame)
				{
					return false;
				}
			}
			return ToggleSavior();
		}
		CFNanoHeroProfile profile3 = Profile;
		if (profile3 != null && profile3.kind == CFNanoHeroKind.SubtletyHero)
		{
			if (!heavy)
			{
				return Subtlety().Throw(target);
			}
			return false;
		}
		if (!CFNanoBotControls.AttacksAllowed(actor))
		{
			return false;
		}
		CFNanoHeroProfile profile4 = Profile;
		if (tubeReload && Ammo > 0)
		{
			reloadSerial++;
			tubeReload = false;
			ReloadUntil = 0f;
		}
		if (profile4 == null || !actor.Alive || !actor.Mode.Fighting || PauseMenu.isPaused || ChangingForm || ((bool)Hands && (Hands.Drawing || Hands.TransientBusy)) || Time.time < fireAt || Time.time < ReloadUntil)
		{
			return false;
		}
		if (profile4.kind == CFNanoHeroKind.Savior)
		{
			if (heavy)
			{
				if (actor.IsPlayer)
				{
					Mouse current2 = Mouse.current;
					if (current2 == null || !current2.rightButton.wasPressedThisFrame)
					{
						return false;
					}
				}
				return ToggleSavior();
			}
			if ((bool)Hands && !Hands.PrepareSaviorFire(SaviorLauncher))
			{
				return false;
			}
			if (SaviorLauncher)
			{
				if (Ammo <= 0)
				{
					Alternate();
					return false;
				}
				Ammo--;
				fireAt = Time.time + 0.7f;
				Hands?.FireSaviorLauncher();
				if (actor.IsPlayer)
				{
					GetComponent<CFHeroGunRecoil>()?.Shot(launcher: true);
					actor.Player.GetComponent<PlayerDependencies>().Crosshair.NotifyHeroShot();
				}
				Launch(target, 2400f, 5f, 32f, field: false, 0);
				actor.PlaySound(CFClassicHeroFxAssets.Load()?.launcherShot, 0.8f);
				actor.Visual?.PlayAction("fire");
				return true;
			}
		}
		if (profile4.sniper && heavy)
		{
			if (actor.IsPlayer && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
			{
				CycleZoom();
			}
			return false;
		}
		if (profile4.magic)
		{
			fireAt = Time.time + (heavy ? 1.4f : Mathf.Max(0.1f, profile4.fireInterval));
			Hands?.Fire();
			actor.Visual?.PlayAction("attack");
			Launch(target, heavy ? 2400 : 1800, heavy ? 4f : 2.5f, 30f, FormIndex == 1, (FormIndex == 2) ? 1 : 0);
			actor.PlaySound(profile4.projectileSound, 0.65f);
			return true;
		}
		if (!UsesGun)
		{
			return false;
		}
		if (profile4.kind == CFNanoHeroKind.MechanicHero && heavy)
		{
			return false;
		}
		if (profile4.kind == CFNanoHeroKind.Savior && (bool)Hands && (bool)Hands.Native)
		{
			CFSaviorWeaponFx component2 = Hands.Native.GetComponent<CFSaviorWeaponFx>();
			if ((object)component2 != null && component2.SecondaryBusy)
			{
				return false;
			}
		}
		if (heavy && profile4.kind == CFNanoHeroKind.TopMasterHero && FormIndex > 0)
		{
			heavy = false;
		}
		if (heavy)
		{
			if ((bool)profile4.utilityHands)
			{
				return UseUtility(target);
			}
			if (Time.time < secondaryAt)
			{
				return false;
			}
			secondaryAt = Time.time + 5f;
			if (profile4.kind == CFNanoHeroKind.Savior && actor.IsPlayer && (bool)Hands && (bool)Hands.Native)
			{
				CFSaviorWeaponFx component3 = Hands.Native.GetComponent<CFSaviorWeaponFx>();
				if ((bool)component3 && component3.QueueSecondary(delegate
				{
					if ((bool)actor && actor.Alive)
					{
						CFNanoHeroProfile profile5 = Profile;
						if (profile5 != null && profile5.kind == CFNanoHeroKind.Savior && actor.Mode.Fighting)
						{
							Launch(target, 2400f, 5f, 32f, field: false, 0);
							actor.PlaySound(CFClassicHeroFxAssets.Load()?.launcherShot, 0.8f);
						}
					}
				}))
				{
					Hands.Fire(alternate: true);
					return true;
				}
			}
			Hands?.Fire(alternate: true);
			if (profile4.kind == CFNanoHeroKind.Savior)
			{
				CFSaviorWeaponFx.World(actor, launcher: true);
			}
			Launch(target, 2400f, 5f, 32f, field: false, 0);
			actor.PlaySound((profile4.kind != CFNanoHeroKind.Savior) ? (profile4.projectileSound ? profile4.projectileSound : actor.Mode.assets.launcherShot) : CFClassicHeroFxAssets.Load()?.launcherShot, 0.8f);
			return true;
		}
		if (Ammo <= 0)
		{
			Alternate();
			return false;
		}
		if ((profile4.kind == CFNanoHeroKind.MechanicHero || profile4.kind == CFNanoHeroKind.MechanicWomanHero) && !Mechanic().PrepareFire())
		{
			return false;
		}
		if (Time.time >= actor.InfiniteAmmoUntil)
		{
			Ammo--;
		}
		fireAt = Time.time + ((profile4.kind != CFNanoHeroKind.TopMasterHero) ? Mathf.Max(0.06f, profile4.fireInterval) : ((FormIndex > 0) ? 0.333f : 0.833f));
		if (profile4.kind == CFNanoHeroKind.MechanicHero || profile4.kind == CFNanoHeroKind.MechanicWomanHero)
		{
			Mechanic().Shot();
		}
		else
		{
			Hands?.Fire(profile4.kind == CFNanoHeroKind.TopMasterHero && FormIndex > 0 && (Mouse.current?.rightButton.isPressed ?? false));
		}
		actor.Visual?.PlayAction("fire");
		actor.PlaySound(profile4.projectileSound ? profile4.projectileSound : actor.Mode.assets.launcher.weaponObject.GetComponentInChildren<CFWeaponSoundPlayer>()?.soundSet?.Find("Fire"), 0.9f);
		if (actor.IsPlayer)
		{
			GetComponent<CFHeroGunRecoil>()?.Shot();
			if (!profile4.sniper)
			{
				actor.Player.GetComponent<PlayerDependencies>().Crosshair.NotifyHeroShot();
			}
		}
		Vector3 vector = Direction(target);
		HashSet<CFNanoActor> hashSet = new HashSet<CFNanoActor>();
		int num = Mathf.Max(1, profile4.pellets);
		for (int num2 = 0; num2 < num; num2++)
		{
			Vector3 end = FireEye + vector * 150f;
			Vector3 direction = ((num > 1) ? (vector + UnityEngine.Random.insideUnitSphere * 0.035f).normalized : vector);
			foreach (RaycastHit item in from h in Physics.RaycastAll(FireEye, direction, 150f, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoHitbox component4 = item.collider.GetComponent<CFNanoHitbox>();
				if (((bool)component4 && component4.actor == actor) || item.collider.transform.IsChildOf(actor.transform))
				{
					continue;
				}
				if ((bool)component4)
				{
					end = item.point;
					component4.actor.SetImpactContext(component4, item.point, direction);
					component4.actor.ReceiveHit(profile4.gunDamage, actor.CurrentWeapon, actor, component4.zone, item.distance);
					if (hashSet.Add(component4.actor))
					{
						Push(component4.actor, profile4.knockback, direction);
					}
					break;
				}
				if (((1 << item.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0)
				{
					end = item.point;
					break;
				}
			}
			if (actor.IsPlayer && (bool)Hands && (bool)Hands.Native)
			{
				CFShotVisuals.EmitHero(Hands.Native, ActiveWeapon, actor.Player.GetComponent<WeaponController>().MainCamera, direction, end, num2 == 0);
			}
		}
		if (profile4.sniper)
		{
			CloseScope();
		}
		return true;
	}

	public void OnMeleeContact(CFNanoActor target, bool heavy)
	{
		if (Profile == null || !target)
		{
			return;
		}
		if (Profile.kind == CFNanoHeroKind.MasterHunterPhantom)
		{
			Heal(actor.MaxHP * 0.02f);
			if (heavy)
			{
				target.SlowUntil = Time.time + 2f;
			}
		}
		if (Profile.kind == CFNanoHeroKind.BlazeHeroNezha)
		{
			Nezha().MeleeContact(target);
		}
	}

	private void Push(CFNanoActor target, float amount, Vector3 direction)
	{
		if (!(amount <= 0f) && (bool)target && target.Alive && CFNanoBotControls.MovementAllowed(target))
		{
			direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
			if (!Physics.Raycast(target.transform.position + Vector3.up, direction, amount + 0.4f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && (bool)target.Agent && target.Agent.isOnNavMesh)
			{
				target.Agent.Move(direction * amount);
			}
		}
	}

	private Vector3 Direction(CFNanoActor target)
	{
		if (!target)
		{
			if (!actor.IsPlayer)
			{
				return actor.transform.forward;
			}
			return actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward;
		}
		return (target.AimPoint - FireEye).normalized;
	}

	public void LaunchMysticGrenade(CFNanoActor target)
	{
		CFNanoHeroProfile profile = Profile;
		if (profile != null && profile.kind == CFNanoHeroKind.MysticHero)
		{
			CFMysticThrownGrenade.Throw(actor, FireEye, Direction(target));
		}
	}

	private void Launch(CFNanoActor target, float damage, float radius, float speed, bool field, int element, bool utility = false)
	{
		if (!target && !actor.IsPlayer)
		{
			target = NearestZombie(35f);
		}
		GameObject gameObject = new GameObject(Profile.label + " projectile");
		gameObject.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = FireEye + Direction(target) * 0.7f;
		CFNanoHeroProjectile cFNanoHeroProjectile = gameObject.AddComponent<CFNanoHeroProjectile>();
		cFNanoHeroProjectile.owner = actor;
		cFNanoHeroProjectile.damage = damage;
		cFNanoHeroProjectile.radius = radius;
		cFNanoHeroProjectile.velocity = Direction(target) * speed;
		if (Profile.kind == CFNanoHeroKind.Savior && actor.IsPlayer && (bool)Hands && (bool)Hands.Native)
		{
			Transform transform = Hands.Native.GetComponentsInChildren<Transform>().FirstOrDefault((Transform t) => t.name == "Socket_gunfire_A");
			if ((bool)transform && (bool)Hands.ViewCamera)
			{
				Camera mainCamera = actor.Player.GetComponent<WeaponController>().MainCamera;
				Vector3 vector = Hands.ViewCamera.WorldToViewportPoint(transform.position);
				if (vector.z > 0f)
				{
					Vector3 vector2 = mainCamera.ViewportToWorldPoint(new Vector3(vector.x, vector.y, 0.8f));
					if (!Physics.Linecast(FireEye, vector2, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
					{
						gameObject.transform.position = vector2;
						cFNanoHeroProjectile.velocity = (FireEye + Direction(target) * 100f - vector2).normalized * speed;
					}
				}
			}
		}
		cFNanoHeroProjectile.field = field;
		cFNanoHeroProjectile.element = element;
		cFNanoHeroProjectile.impactFx = ((Profile.kind == CFNanoHeroKind.TopMasterHero) ? "zforce_grenade_fx_grey_gravity" : ((Profile.kind == CFNanoHeroKind.MysticHero) ? "3rd_n_mystic_hero_ice_grenade_loop" : ((Profile.kind == CFNanoHeroKind.Savior) ? "zforce_grenade_fx_grey_nanostray" : ((Profile.kind == CFNanoHeroKind.SubtletyHero) ? "3rd_n_subtlyhero_dart_hit" : ((Profile.kind == CFNanoHeroKind.MechanicHero || Profile.kind == CFNanoHeroKind.MechanicWomanHero) ? "3rd_n_mechanic_hero_arcane_exp" : ((Profile.kind == CFNanoHeroKind.HumanHeroTerminator) ? "3rd_n_humanhero_terminator_fire_exp01" : null))))));
		string text = ((Profile.kind == CFNanoHeroKind.TopMasterHero) ? "pv_grenade_gravity_trail_fx" : ((Profile.kind == CFNanoHeroKind.SubtletyHero && FormIndex == 2) ? "3rd_n_subtlyhero_dart_ice_grenade_loop" : ((element == 1) ? "3rd_n_mystic_hero_ice_grenade_loop" : ((Profile.kind == CFNanoHeroKind.MechanicHero || Profile.kind == CFNanoHeroKind.MechanicWomanHero) ? "3rd_n_mechanic_hero_arcane_projectile" : ((Profile.kind == CFNanoHeroKind.HumanHeroTerminator) ? "3rd_n_humanhero_terminator_fire_proj" : null)))));
		CFHeroFxTimeline cFHeroFxTimeline = ((text == null) ? null : CFHeroFxLibrary.Load()?.Find(text));
		GameObject gameObject2 = ((Profile.kind == CFNanoHeroKind.Savior) ? actor.Mode.assets.grenadeRound : (utility ? Profile.projectileModel : ((Profile.kind == CFNanoHeroKind.SubtletyHero) ? ActiveHeld : null)));
		if ((bool)gameObject2)
		{
			GameObject gameObject3 = UnityEngine.Object.Instantiate(gameObject2, gameObject.transform, worldPositionStays: false);
			Renderer[] componentsInChildren = gameObject3.GetComponentsInChildren<Renderer>();
			if (componentsInChildren.Length != 0)
			{
				Bounds bounds = componentsInChildren[0].bounds;
				Renderer[] array = componentsInChildren;
				foreach (Renderer renderer in array)
				{
					bounds.Encapsulate(renderer.bounds);
				}
				float num2 = ((Profile.kind == CFNanoHeroKind.Savior) ? 0.13f : (utility ? 0.18f : 0.4f)) / Mathf.Max(0.001f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
				Vector3 vector3 = gameObject3.transform.InverseTransformPoint(bounds.center);
				gameObject3.transform.localScale = Vector3.one * num2;
				gameObject3.transform.localPosition = -vector3 * num2;
			}
			gameObject.transform.rotation = Quaternion.LookRotation(cFNanoHeroProjectile.velocity);
			if (cFHeroFxTimeline != null)
			{
				CFHeroFxPlayback.Play(cFHeroFxTimeline, gameObject.transform, loop: true);
			}
			if (Profile.kind == CFNanoHeroKind.Savior)
			{
				CFSaviorWeaponFx.AddProjectileTrail(gameObject);
			}
		}
		else if (cFHeroFxTimeline != null)
		{
			CFHeroFxPlayback.Play(cFHeroFxTimeline, gameObject.transform, loop: true);
		}
		else if (Profile.kind == CFNanoHeroKind.Savior)
		{
			CFSaviorWeaponFx.AddProjectileTrail(gameObject);
		}
		else
		{
			if (!actor.Mode.Native || !actor.Mode.Native.fireballFx)
			{
				return;
			}
			GameObject obj = UnityEngine.Object.Instantiate(actor.Mode.Native.fireballFx, gameObject.transform);
			obj.transform.localScale = Vector3.one * 0.5f;
			ParticleSystem[] componentsInChildren2 = obj.GetComponentsInChildren<ParticleSystem>();
			for (int num = 0; num < componentsInChildren2.Length; num++)
			{
				ParticleSystem.MainModule main = componentsInChildren2[num].main;
				if (element == 1)
				{
					main.startColor = new Color(0.4f, 0.8f, 1f, 1f);
				}
			}
		}
	}

	private void Blast(float damage, float range, bool slow)
	{
		if (!CFNanoBotControls.AttacksAllowed(actor))
		{
			return;
		}
		foreach (CFNanoActor item in actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.transform.position, actor.transform.position) < range && CFNanoBrain.Visible(actor, a)))
		{
			item.Hurt(damage, actor, knife: true, head: false, actor.CurrentWeapon);
			if (slow)
			{
				item.SlowUntil = Time.time + 4f;
			}
			Push(item, 0.6f, item.transform.position - actor.transform.position);
		}
		if ((bool)actor.Mode.Native?.fireballImpact)
		{
			CFNanoFX.NativeBurst(actor.Mode, actor.Mode.Native.fireballImpact, actor.transform.position + Vector3.up, 1.5f);
		}
	}

	private void SpawnSentry()
	{
		if ((bool)sentry)
		{
			UnityEngine.Object.Destroy(sentry);
		}
		sentry = new GameObject("Mechanic Hero sentry");
		sentry.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
		Vector3 vector = actor.transform.position + actor.transform.forward * 1.5f;
		if (Physics.Raycast(vector + Vector3.up * 3f, Vector3.down, out var hitInfo, 8f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			vector = hitInfo.point;
		}
		sentry.transform.position = vector;
		sentry.AddComponent<CFNanoHeroSentry>().owner = actor;
	}

	public void CycleZoom()
	{
		if (Profile == null || !Profile.sniper || !actor.IsPlayer || !actor.Alive)
		{
			return;
		}
		int num = (ZoomLevel + 1) % 3;
		if (num == 0)
		{
			CloseScope();
			return;
		}
		ZoomLevel = num;
		if (!scopeUI)
		{
			scopeUI = CFNanoHeroScope.Create();
		}
		scopeUI.SetActive(value: true);
		Hands?.Scope(show: true);
		ApplyScope();
	}

	private void ApplyScope()
	{
		if ((bool)actor && actor.IsPlayer && ZoomLevel != 0)
		{
			WeaponController component = actor.Player.GetComponent<WeaponController>();
			float num = 67.51225f / ((ZoomLevel == 1) ? 3.5f : 17f);
			component.MainCamera.GetComponent<CameraFOVManager>().SetImmediate(num);
			LocalMouseScale = Mathf.Tan(num * (MathF.PI / 180f) * 0.5f) / Mathf.Tan(normalFov * (MathF.PI / 180f) * 0.5f);
			actor.Player.GetComponent<PlayerDependencies>().Crosshair.SetVisibility(visible: false);
		}
	}

	public void CloseScope()
	{
		bool num = ZoomLevel > 0;
		ZoomLevel = 0;
		LocalMouseScale = 1f;
		if ((bool)scopeUI)
		{
			scopeUI.SetActive(value: false);
		}
		if (num && (bool)actor && actor.IsPlayer)
		{
			actor.Player.GetComponent<WeaponController>().MainCamera.GetComponent<CameraFOVManager>().SetImmediate(normalFov);
			Hands?.Scope(show: false);
		}
	}

	private void LateUpdate()
	{
		if ((bool)actor && Profile != null && actor.Alive && actor.Mode.Fighting && !PauseMenu.isPaused)
		{
			if (CFNanoOriginalRules.Enabled(actor) && (Profile.kind == CFNanoHeroKind.MechanicHero || Profile.kind == CFNanoHeroKind.MechanicWomanHero) && Time.time >= nextAmmoTick)
			{
				nextAmmoTick = Time.time + 1f;
				Ammo = Mathf.Min(MaxAmmo, Ammo + 3);
			}
			if (Profile.kind == CFNanoHeroKind.TopMasterHero && Time.time >= nextAmmoTick)
			{
				nextAmmoTick = Time.time + 3f;
				Ammo = Mathf.Min(MaxAmmo, Ammo + 2);
			}
			if (!tubeReload && ReloadUntil > 0f && Time.time >= ReloadUntil)
			{
				Ammo = MaxAmmo;
				ReloadUntil = 0f;
				Hands?.PlayNamed("reload_2");
			}
			if (Profile.kind != CFNanoHeroKind.AsceticHero && Barrier > 0f && Time.time >= barrierUntil)
			{
				Barrier = 0f;
				Blast(CFNanoOriginalRules.ShieldBoomDamage(actor, 4000f), CFNanoOriginalRules.ShieldBoomRange(actor, 6f), slow: true);
			}
			if (powerUntil > 0f && Time.time >= powerUntil)
			{
				MeleePower = 1f;
				powerUntil = 0f;
			}
			if (Profile.kind == CFNanoHeroKind.HumanHeroTerminator && Time.time - lastDamageAt > 5f && actor.HP < actor.MaxHP)
			{
				Heal(200f * Time.deltaTime);
			}
			if (actor.IsPlayer && Profile.sniper)
			{
				actor.Player.GetComponent<PlayerDependencies>().Crosshair.SetVisibility(visible: false);
				ApplyScope();
			}
		}
	}

	private void OnDestroy()
	{
		ResetRole();
		if ((bool)scopeUI)
		{
			UnityEngine.Object.Destroy(scopeUI);
		}
	}
}
