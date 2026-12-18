using System;
using System.Collections;
using System.Linq;
using CFHUD;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1150)]
public class CFNanoActor : MonoBehaviour
{
	private static readonly ProfilerMarker profileTransform = new ProfilerMarker("CF.Zombie.CFNanoActor.Transform");

	private static readonly ProfilerMarker profileRefreshModel = new ProfilerMarker("CF.Zombie.CFNanoActor.RefreshModel");

	public CFTeam AppearanceTeam;

	public int Index;

	public int Level = 1;

	public int InfectScore;

	public int Kills;

	public int Deaths;

	public int Species;

	public int InfectionCount;

	public int NanoType = -1;

	public int HeroIndex;

	public int BotReserve = 150;

	public float InfiniteAmmoUntil;

	public float DamageBonusUntil;

	public float DisorientedUntil;

	public float RoarReadyAt;

	private float chargeAt = -1f;

	public float FrozenUntil;

	public float DamageTotal;

	public float DamageRemainder;

	public int DamagePoints;

	public int NanoKillStreak;

	public float UnityFearUntil;

	public float GunHitSlowUntil;

	public float GunKnockUntil;

	private Coroutine gunPush;

	public float AP = 100f;

	public float HP;

	public float MaxHP;

	public float RespawnAt;

	public float InvulnerableUntil;

	public float ShieldUntil;

	public float SpeedUntil;

	public float HiddenUntil;

	public float SkillReadyAt;

	public float SlowUntil;

	public bool Dead;

	public bool Permanent;

	public bool NanoArmor;

	private AudioSource nanoAudio;

	private Rigidbody queryBody;

	private Weapon_SO initialWeapon;

	private Transform initialWorldModel;

	private Transform initialMuzzle;

	private CFWeaponSoundSet initialSounds;

	private bool initialSocket;

	private Vector3 initialSocketPosition;

	private Vector3 initialSocketEuler;

	private string initialPose;

	private int meleeSerial;

	private int comboIndex;

	private CFNanoVisual visual;

	private CFNanoHands hands;

	private Collider[] originalHitboxes;

	private LayerMask[] originalCollisionExclusions;

	private Renderer[] originalRenderers;

	private CFNanoWorldSkinBudget.State[] originalSkinStates;

	private bool[] rendererEnabled;

	private PlayerMovement nativeMovement;

	private float lastBloodAt = -100f;

	private float originalWalk;

	private float originalRun;

	private float originalCrouch;

	private float lastMoveScale = -1f;

	private float nextMelee;

	private float pressureAt;

	private CFNanoRole lastMoveRole = (CFNanoRole)(-1);

	private int pressure;

	private bool initialized;

	private CFNanoActor pendingTarget;

	private bool pendingHeavy;

	private CFNanoHitbox impactBox;

	private Vector3 impactPoint;

	private Vector3 impactDirection;

	private int impactFrame = -1;

	private CFHitZone impactZone = CFHitZone.Chest;

	public const float HumanMoveScale = 1.08f;

	public const float ZombieMoveScale = 1.6200001f;

	public CFNanoMode Mode { get; private set; }

	public CFTeamMember Member { get; private set; }

	public CFBotAgent Bot { get; private set; }

	public PlayerStats Player { get; private set; }

	public CFNanoRole Role { get; private set; }

	public CFZombieStage ZombieStage
	{
		get
		{
			if (!Zombie)
			{
				return null;
			}
			return CFZombieCatalog.Load()?.Get(NanoType);
		}
	}

	public CFZombieRuntime ZombieRuntime => GetComponent<CFZombieRuntime>();

	public CFNanoHeroProfile HeroProfile
	{
		get
		{
			if (Role != CFNanoRole.Hero)
			{
				return null;
			}
			return CFNanoHeroCatalog.Load()?.Get(HeroIndex);
		}
	}

	public CFNanoHeroRuntime HeroRuntime => GetComponent<CFNanoHeroRuntime>();

	public float FireballCharge
	{
		get
		{
			if (!(chargeAt < 0f))
			{
				return Mathf.Clamp01((Time.time - chargeAt) / 1.4f);
			}
			return 0f;
		}
	}

	public int NanoScore => Kills + DamagePoints + InfectScore;

	public float DisplayHP => HP + (CFNanoUnityRoundRules.Of(this)?.TemporaryHP(this) ?? 0f);

	public bool Zombie
	{
		get
		{
			if (Role != CFNanoRole.NanoGhost && Role != CFNanoRole.Terminator)
			{
				return Role == CFNanoRole.MasterTerminator;
			}
			return true;
		}
	}

	public bool Alive
	{
		get
		{
			if (!Dead && !Permanent)
			{
				return HP > 0f;
			}
			return false;
		}
	}

	public bool IsPlayer => Player;

	public bool WeaponsLocked
	{
		get
		{
			if (!Dead && Role == CFNanoRole.Soldier)
			{
				if ((bool)Mode)
				{
					if (Mode.Phase != CFNanoPhase.Resolution)
					{
						return Mode.Phase == CFNanoPhase.Finished;
					}
					return true;
				}
				return false;
			}
			return true;
		}
	}

	public bool Hidden => Time.time < HiddenUntil;

	public bool Shielded => Time.time < ShieldUntil;

	public float SkillCooldown => Mathf.Max(0f, SkillReadyAt - Time.time);

	public Vector3 Eye
	{
		get
		{
			if (!visual || !visual.Head)
			{
				if (!Player)
				{
					if (!Bot)
					{
						return base.transform.position + Vector3.up * 2f;
					}
					return Bot.EyePoint;
				}
				return Player.GetComponent<WeaponController>().MainCamera.transform.position;
			}
			return visual.Head.position;
		}
	}

	public Vector3 ProjectileEye
	{
		get
		{
			if (!Player)
			{
				return Eye;
			}
			return Player.GetComponent<WeaponController>().MainCamera.transform.position;
		}
	}

	public Vector3 AimPoint
	{
		get
		{
			if (!visual || !visual.Chest)
			{
				if (!Player)
				{
					if (!Bot)
					{
						return base.transform.position + Vector3.up;
					}
					return Bot.ChestPoint;
				}
				return base.transform.position + Vector3.up * 0.5f;
			}
			return visual.Chest.position;
		}
	}

	public Weapon_SO CurrentWeapon
	{
		get
		{
			object obj;
			if (!Zombie)
			{
				if (Role != CFNanoRole.Hero)
				{
					if (!IsPlayer)
					{
						if (!Bot)
						{
							return null;
						}
						return Bot.weapon;
					}
					return Player.GetComponent<WeaponController>().Weapon;
				}
				obj = HeroRuntime?.ActiveWeapon;
				if (obj == null)
				{
					obj = HeroProfile?.weapon;
					if (obj == null)
					{
						return Mode.assets.blades;
					}
				}
			}
			else
			{
				obj = Mode.assets.claws;
			}
			return (Weapon_SO)obj;
		}
	}

	public NavMeshAgent Agent
	{
		get
		{
			if (!Bot)
			{
				return null;
			}
			return Bot.Agent;
		}
	}

	public CFNanoBrain Brain { get; private set; }

	public CFNanoVisual Visual => visual;

	public bool ReusableRoundBot
	{
		get
		{
			if ((bool)Bot && (bool)initialWorldModel)
			{
				return initialWeapon;
			}
			return false;
		}
	}

	public float MeleeReadyAt => nextMelee;

	public int MeleeSequence => meleeSerial;

	public bool CanChooseHero
	{
		get
		{
			if (Role == CFNanoRole.Soldier && Alive && (bool)Mode && Mode.HeroReady && !Mode.Resetting)
			{
				if ((bool)Mode.GetComponent<CFNanoHeroSelection>())
				{
					return Mode.GetComponent<CFNanoHeroSelection>().WindowAvailable;
				}
				return true;
			}
			return false;
		}
	}

	public float HumanWalkSpeed => originalWalk;

	public float BotBaseSpeed
	{
		get
		{
			if (!Mode || !Mode.PlayerActor)
			{
				return 4.4f;
			}
			return Mode.PlayerActor.HumanWalkSpeed;
		}
	}

	public float HumanRunSpeed => originalRun;

	public float HumanCrouchSpeed => originalCrouch;

	public float MovementSpeedScale
	{
		get
		{
			float num = (Zombie ? 1.6200001f : 1.08f);
			num *= GetComponent<CFZombieRoarDebuff>()?.Multiplier ?? 1f;
			num *= GetComponent<CFDemonDiveSlowDebuff>()?.Multiplier ?? 1f;
			num *= GetComponent<CFZombieReaperDebuff>()?.Multiplier ?? 1f;
			num *= GetComponent<CFZombieQueenBuff>()?.MoveMultiplier ?? 1f;
			if (ZombieStage != null)
			{
				num *= (ZombieRuntime ? ZombieRuntime.MovementMultiplier : 1f);
			}
			if (Role == CFNanoRole.Hero && (bool)HeroRuntime)
			{
				num *= HeroRuntime.NezhaMovementMultiplier;
			}
			CFNanoHeroProfile heroProfile = HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MechanicHero && HeroRuntime.FormIndex > 0)
			{
				num *= 0.6f;
			}
			CFNanoHeroProfile heroProfile2 = HeroProfile;
			if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.SubtletyHero)
			{
				num *= GetComponent<CFSubtletyHeroSkills>()?.MovementMultiplier ?? 1f;
			}
			if (Time.time < SpeedUntil && ZombieStage == null)
			{
				num *= 1.3f;
			}
			if (Zombie && Time.time < GunHitSlowUntil)
			{
				num *= 0.78f;
			}
			if (Zombie && Time.time < SlowUntil)
			{
				num *= (CFNanoUnityRules.Enabled(this) ? 0.7f : 0.65f);
			}
			if (Time.time < DisorientedUntil)
			{
				num *= 0.45f;
			}
			if (Time.time < UnityFearUntil)
			{
				num *= 0.6f;
			}
			num *= CFNanoUnityRoundRules.Of(this)?.Move(this) ?? 1f;
			num *= CFAIZombieBoost.SpeedFor(this);
			if (Time.time < FrozenUntil)
			{
				num = 0f;
			}
			return num;
		}
	}

	private void RestoreRoundEquipment()
	{
		if ((bool)Bot && (bool)initialWeapon && (bool)initialWorldModel)
		{
			CFBotWeaponVisual weaponVisual = Bot.weaponVisual;
			if ((bool)weaponVisual.model && weaponVisual.model != initialWorldModel)
			{
				UnityEngine.Object.Destroy(weaponVisual.model.gameObject);
			}
			weaponVisual.model = initialWorldModel;
			weaponVisual.muzzle = initialMuzzle;
			weaponVisual.sounds = initialSounds;
			weaponVisual.useSourceSocket = initialSocket;
			weaponVisual.sourceSocketPosition = initialSocketPosition;
			weaponVisual.sourceSocketEuler = initialSocketEuler;
			Bot.animationPlayer.pose = initialPose;
			Bot.NanoEquip(initialWeapon);
		}
	}

	public void PlaySound(AudioClip clip, float volume = 1f)
	{
		if ((bool)clip)
		{
			if (!nanoAudio)
			{
				nanoAudio = base.gameObject.AddComponent<AudioSource>();
				nanoAudio.playOnAwake = false;
				nanoAudio.spatialBlend = ((!IsPlayer) ? 1 : 0);
				nanoAudio.minDistance = 2f;
				nanoAudio.maxDistance = 35f;
				nanoAudio.rolloffMode = AudioRolloffMode.Linear;
			}
			nanoAudio.PlayOneShot(clip, volume);
		}
	}

	public void GiveHeavyWeapon(Weapon_SO weapon)
	{
		if (!weapon || Role != CFNanoRole.Soldier || !Alive)
		{
			return;
		}
		if ((bool)Player)
		{
			Mode.CloseWeaponMenus();
			WeaponController component = Player.GetComponent<WeaponController>();
			component.reloadBehaviour.StopReload();
			component.aimBehaviour.Exit();
			component.weaponInventoryBehaviour.SwapWeapons(weapon, weapon.magazineSize, weapon.magazineSize * 6, null);
		}
		else
		{
			if (!Bot)
			{
				return;
			}
			Bot.NanoEquip(weapon);
			BotReserve = weapon.magazineSize * 6;
			Bot.ForceAmmo(weapon.magazineSize);
			CFBotWeaponVisual weaponVisual = Bot.weaponVisual;
			CFArsenalItem component2 = weapon.weaponObject.GetComponent<CFArsenalItem>();
			if ((bool)component2 && (bool)component2.worldModel)
			{
				if ((bool)weaponVisual.model)
				{
					weaponVisual.model.gameObject.SetActive(value: false);
					if (weaponVisual.model != initialWorldModel)
					{
						UnityEngine.Object.Destroy(weaponVisual.model.gameObject);
					}
				}
				weaponVisual.model = UnityEngine.Object.Instantiate(component2.worldModel, weaponVisual.RightHand).transform;
				weaponVisual.model.localPosition = Vector3.zero;
				weaponVisual.model.localRotation = Quaternion.identity;
				weaponVisual.useSourceSocket = false;
				weaponVisual.muzzle = weaponVisual.model.Find("Nano World Muzzle");
				weaponVisual.sounds = weapon.weaponObject.GetComponentInChildren<CFWeaponSoundPlayer>().soundSet;
			}
			Bot.animationPlayer.pose = ((weapon == Mode.assets.gatling) ? "M60" : "M4A1");
		}
	}

	public void BlockMelee(float duration, bool interrupt = false)
	{
		if (interrupt)
		{
			meleeSerial++;
		}
		nextMelee = Mathf.Max(nextMelee, Time.time + duration);
	}

	public bool Roar()
	{
		if (!CFNanoBotControls.AttacksAllowed(this))
		{
			return false;
		}
		if (Role != CFNanoRole.MasterTerminator || !Alive || !Mode.Fighting || Time.time < RoarReadyAt)
		{
			return false;
		}
		RoarReadyAt = Time.time + 18f;
		PlaySound(Mode.Native ? Mode.Native.masterSkill : Mode.assets.roar, 0.85f);
		CFNanoFX.Pulse(this, Color.cyan);
		foreach (CFNanoActor item in Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.transform.position, base.transform.position) < 12f && CFNanoBrain.Visible(this, a)))
		{
			item.DisorientedUntil = Time.time + 2.5f;
			if ((bool)Mode.Native && (bool)Mode.Native.debuffFx)
			{
				CFNanoFX.NativeBurst(Mode, Mode.Native.debuffFx, item.transform.position, 2.5f);
			}
			if (item.IsPlayer)
			{
				Mode.Notify("BỊ KHỐNG CHẾ · DI CHUYỂN CHẬM", 2.5f);
			}
		}
		return true;
	}

	public void Initialize(CFNanoMode mode, CFTeamMember member, int index)
	{
		Mode = mode;
		Member = member;
		Bot = member.GetComponent<CFBotAgent>();
		if ((bool)Bot)
		{
			member.bot = Bot;
			Bot.NanoInitializeBase();
		}
		Player = member.player;
		Index = index;
		AppearanceTeam = member.team;
		if (initialized)
		{
			return;
		}
		initialized = true;
		base.gameObject.AddComponent<CFNanoRoleAudio>();
		originalHitboxes = (Bot ? (from x in GetComponentsInChildren<CFBotHitbox>()
			select x.GetComponent<Collider>() into c
			where c
			select c).ToArray() : Array.Empty<Collider>());
		if ((bool)Bot)
		{
			initialWeapon = Bot.weapon;
			initialWorldModel = Bot.weaponVisual.model;
			initialMuzzle = Bot.weaponVisual.muzzle;
			initialSounds = Bot.weaponVisual.sounds;
			initialSocket = Bot.weaponVisual.useSourceSocket;
			initialSocketPosition = Bot.weaponVisual.sourceSocketPosition;
			initialSocketEuler = Bot.weaponVisual.sourceSocketEuler;
			initialPose = Bot.animationPlayer.pose;
			if (!GetComponent<Rigidbody>())
			{
				queryBody = base.gameObject.AddComponent<Rigidbody>();
				queryBody.isKinematic = true;
				queryBody.useGravity = false;
			}
			originalCollisionExclusions = originalHitboxes.Select((Collider c) => c.excludeLayers).ToArray();
			Collider[] array = originalHitboxes;
			for (int num = 0; num < array.Length; num++)
			{
				array[num].excludeLayers = -1;
			}
			originalRenderers = Bot.animationPlayer.native.GetComponentsInChildren<Renderer>(includeInactive: true).Concat(Bot.weaponVisual.model ? Bot.weaponVisual.model.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>()).ToArray();
			rendererEnabled = originalRenderers.Select((Renderer x) => x.enabled).ToArray();
			originalSkinStates = CFNanoWorldSkinBudget.Configure(originalRenderers, capture: true);
			Bot.enabled = false;
			Brain = base.gameObject.AddComponent<CFNanoBrain>();
			Brain.actor = this;
			CFNanoCrowdSafety.Register(Mode, Bot);
		}
		if ((bool)Player)
		{
			PlayerMovement playerMovement = (nativeMovement = Player.GetComponent<PlayerMovement>());
			originalWalk = playerMovement.playerSettings.walkSpeed;
			originalRun = playerMovement.playerSettings.runSpeed;
			originalCrouch = playerMovement.playerSettings.crouchSpeed;
			Player.SuspendAutoHealForMode();
			hands = base.gameObject.AddComponent<CFNanoHands>();
			hands.actor = this;
		}
	}

	public void Soldier()
	{
		if (IsPlayer)
		{
			Mode.AIBoost?.ResetRound();
		}
		if ((bool)Mode && Mode.Resetting)
		{
			RestoreRoundEquipment();
		}
		CFDajiBurn component = GetComponent<CFDajiBurn>();
		if ((bool)component)
		{
			UnityEngine.Object.Destroy(component);
		}
		GetComponent<CFZombieParasite>()?.Cure();
		GetComponent<CFZombieQueenBuff>()?.Expire();
		if ((bool)ZombieRuntime)
		{
			ZombieRuntime.ResetState();
		}
		NanoType = -1;
		if ((bool)HeroRuntime)
		{
			HeroRuntime.ResetRole();
		}
		StopAllCoroutines();
		CancelInvoke();
		pendingTarget = null;
		DestroyVisual();
		Role = CFNanoRole.Soldier;
		CFNanoUnityRoundRules.Of(this)?.RoleChanged(this);
		meleeSerial++;
		comboIndex = 0;
		nextMelee = 0f;
		Level = 1;
		InfectScore = 0;
		InfectionCount = 0;
		FrozenUntil = 0f;
		UnityFearUntil = 0f;
		DisorientedUntil = (RoarReadyAt = 0f);
		chargeAt = -1f;
		HP = (MaxHP = 100f);
		AP = 100f;
		NanoKillStreak = 0;
		DamageRemainder = 0f;
		Dead = (Permanent = false);
		BotReserve = (((bool)Bot && (bool)Bot.weapon) ? (Bot.weapon.magazineSize * 4) : 150);
		InfiniteAmmoUntil = (DamageBonusUntil = 0f);
		NanoArmor = Mode.config.nanoArmor;
		ShieldUntil = (SpeedUntil = (HiddenUntil = (SkillReadyAt = 0f)));
		InvulnerableUntil = Time.time + 1f;
		Member.team = CFTeam.GR;
		if ((bool)Bot)
		{
			Bot.enabled = false;
			Bot.animationPlayer.enabled = true;
			Bot.animationPlayer.native.gameObject.SetActive(value: true);
			Bot.weaponVisual.enabled = true;
			if ((bool)Bot.weaponVisual.model)
			{
				Bot.weaponVisual.model.gameObject.SetActive(value: true);
			}
			for (int i = 0; i < originalRenderers.Length; i++)
			{
				if ((bool)originalRenderers[i])
				{
					originalRenderers[i].enabled = rendererEnabled[i];
				}
			}
			Collider[] array = originalHitboxes;
			for (int j = 0; j < array.Length; j++)
			{
				array[j].enabled = true;
			}
			Bot.Agent.enabled = true;
			if (Bot.Agent.isOnNavMesh)
			{
				Bot.Agent.isStopped = false;
			}
			Bot.animationPlayer.Locomotion(Vector3.zero, run: false);
		}
		if ((bool)Player)
		{
			WeaponController component2 = Player.GetComponent<WeaponController>();
			component2.reloadBehaviour.StopReload();
			component2.WeaponHolder.gameObject.SetActive(value: true);
			Player.GetComponent<CFWeaponSlots>()?.EnsureDefaultKnife();
			if ((bool)component2.Id)
			{
				component2.Id.bulletsLeftInMagazine = component2.Id.weapon.magazineSize;
				component2.Id.totalBullets = component2.Id.weapon.magazineSize * 6;
				CFNanoGrenadeLauncher component3 = component2.Id.GetComponent<CFNanoGrenadeLauncher>();
				if ((bool)component3)
				{
					component3.rounds = 6;
				}
			}
			Player.OverrideHealth(100f, 100f, 100f, 100f);
			Player.GetComponent<PlayerMovement>().playerSettings.walkSpeed = originalWalk;
			Player.GetComponent<PlayerMovement>().playerSettings.runSpeed = originalRun;
			Player.GetComponent<PlayerControl>().GrantControl();
			Player.GetComponent<PlayerDependencies>().PlayerMultipliers.WeightMultiplier.BaseValue = (component2.Weapon ? component2.Weapon.weightMultiplier : 1f);
			Mode.Match.playerTeam = CFTeam.GR;
			CFTeamViewmodel.SetTeam(AppearanceTeam);
		}
		if ((bool)Player)
		{
			ApplyPlayerLocomotion(force: true);
		}
		CapsuleCollider component4 = GetComponent<CapsuleCollider>();
		if ((bool)component4)
		{
			component4.enabled = true;
		}
		GunHitSlowUntil = (GunKnockUntil = 0f);
		SyncHealth();
		if ((bool)hands)
		{
			hands.SetRole();
		}
	}

	public void Transform(CFNanoRole role, int species = 0, int heroIndex = -1, int nanoType = -1)
	{
		using (profileTransform.Auto())
		{
			if (!Zombie)
			{
				InfectionCount = 0;
			}
			GetComponent<CFZombieQueenBuff>()?.Expire();
			if (!Mode || !Mode.Fighting)
			{
				return;
			}
			if (IsPlayer)
			{
				Mode.AIBoost?.ResetRound();
			}
			if ((bool)HeroRuntime)
			{
				HeroRuntime.ResetRole();
			}
			chargeAt = -1f;
			meleeSerial++;
			NanoKillStreak = 0;
			AP = 0f;
			DamageRemainder = 0f;
			Role = role;
			CFNanoUnityRoundRules.Of(this)?.RoleChanged(this);
			Species = species;
			if (!Zombie)
			{
				if ((bool)ZombieRuntime)
				{
					ZombieRuntime.ResetState();
				}
				NanoType = -1;
			}
			else
			{
				CFZombieCatalog cFZombieCatalog = CFZombieCatalog.Load();
				if ((bool)cFZombieCatalog)
				{
					CFZombieStage cFZombieStage = cFZombieCatalog.Pick(Mode.config.zombieType, species, role != CFNanoRole.NanoGhost);
					NanoType = ((nanoType > 0 && cFZombieCatalog.IsSelectable(nanoType)) ? nanoType : ((role == CFNanoRole.MasterTerminator) ? cFZombieCatalog.MasterChoices[UnityEngine.Random.Range(0, cFZombieCatalog.MasterChoices.Length)] : cFZombieStage.nanoType));
					Species = ((ZombieStage.resource == "HulkNano") ? 1 : (ZombieStage.female ? 2 : 0));
					if (!ZombieRuntime)
					{
						base.gameObject.AddComponent<CFZombieRuntime>();
					}
					ZombieRuntime.Initialize(this);
				}
			}
			if (role == CFNanoRole.Hero)
			{
				HeroIndex = ((heroIndex >= 0) ? Mathf.Clamp(heroIndex, 0, CFNanoHeroCatalog.Load().Count - 1) : ((!IsPlayer) ? (Index % CFNanoHeroCatalog.Load().Count) : ((Mode.config.heroChoice < 0) ? UnityEngine.Random.Range(0, CFNanoHeroCatalog.Load().Count) : Mode.config.heroChoice)));
				if (!HeroRuntime)
				{
					base.gameObject.AddComponent<CFNanoHeroRuntime>();
				}
				HeroRuntime.Initialize(this);
			}
			Dead = (Permanent = false);
			Level = ((ZombieStage != null) ? CFZombieCatalog.Load().EvolutionRank(NanoType) : ((role != CFNanoRole.MasterTerminator) ? 1 : 3));
			if (Zombie)
			{
				InfectScore = Mathf.Max(InfectScore, (Level >= 3) ? 5 : ((Level == 2) ? 2 : 0));
			}
			HP = (MaxHP = role switch
			{
				CFNanoRole.Hero => CFNanoOriginalRules.HeroHP(this), 
				CFNanoRole.MasterTerminator => Mode.config.terminatorHP + 5000f, 
				CFNanoRole.Terminator => Mode.config.terminatorHP, 
				_ => Mode.config.zombieHP, 
			});
			if (ZombieStage != null)
			{
				HP = MaxHP + (float)ZombieStage.addHP;
			}
			MaxHP = HP;
			if (Zombie)
			{
				HP = (MaxHP = CFNanoUnityRules.ZombieHealth(this, MaxHP));
			}
			Member.team = (Zombie ? CFTeam.BL : CFTeam.GR);
			InvulnerableUntil = Time.time + 1f;
			SkillReadyAt = Time.time + 2f;
			ShieldUntil = (HiddenUntil = (SpeedUntil = 0f));
			if ((bool)Bot)
			{
				Bot.animationPlayer.enabled = false;
				Bot.weaponVisual.Silence();
				Bot.weaponVisual.enabled = false;
				if ((bool)Bot.weaponVisual.model)
				{
					Bot.weaponVisual.model.gameObject.SetActive(value: false);
				}
				Renderer[] array = originalRenderers;
				foreach (Renderer renderer in array)
				{
					if ((bool)renderer)
					{
						renderer.enabled = false;
					}
				}
				Collider[] array2 = originalHitboxes;
				foreach (Collider collider in array2)
				{
					if ((bool)collider)
					{
						collider.enabled = false;
					}
				}
				Bot.Agent.enabled = true;
				if (Bot.Agent.isOnNavMesh)
				{
					Bot.Agent.isStopped = false;
				}
			}
			if ((bool)Player)
			{
				Mode.CloseWeaponMenus();
				WeaponController component = Player.GetComponent<WeaponController>();
				component.reloadBehaviour.StopReload();
				component.aimBehaviour.Exit();
				component.GetComponent<PlayerDependencies>().InputManager.Shooting = false;
				component.WeaponHolder.gameObject.SetActive(value: false);
				Player.GetComponent<PlayerControl>().LoseShootingControl();
				Mode.Match.playerTeam = Member.team;
			}
			CapsuleCollider component2 = GetComponent<CapsuleCollider>();
			if ((bool)component2)
			{
				component2.enabled = true;
			}
			GunHitSlowUntil = (GunKnockUntil = 0f);
			RefreshModel(updateHands: false);
			if ((bool)Player)
			{
				ApplyPlayerLocomotion(force: true);
			}
			SyncHealth();
			if ((bool)hands)
			{
				hands.SetRole();
			}
			CFNanoNativeAssets native = Mode.Native;
			AudioClip[] array3 = ((!native) ? null : ((Species == 2) ? native.appearFemale : native.appearMale));
			object clip;
			if (role != CFNanoRole.Hero)
			{
				clip = ((array3 != null && array3.Length != 0) ? array3[UnityEngine.Random.Range(0, array3.Length)] : Mode.assets.nanoSelect);
			}
			else
			{
				CFNanoHeroProfile heroProfile = HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SubtletyHero)
				{
					clip = CFSubtletyHeroData.Load()?.heroSelect;
				}
				else
				{
					CFNanoHeroProfile heroProfile2 = HeroProfile;
					clip = ((heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.AsceticHero) ? CFAsceticHeroData.Load()?.selectSound : Mode.assets.heroSelect);
				}
			}
			PlaySound((AudioClip)clip, 0.65f);
			CFNanoHeroProfile heroProfile3 = HeroProfile;
			if (heroProfile3 != null && heroProfile3.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				CFNezhaSkills component3 = GetComponent<CFNezhaSkills>();
				if ((object)component3 != null && component3.EnterRoleFx())
				{
					goto IL_0758;
				}
			}
			if ((bool)Mode.Native && (bool)Mode.Native.transformationFx)
			{
				CFNanoFX.NativeBurst(Mode, Mode.Native.transformationFx, base.transform.position, 2f);
			}
			else
			{
				CFNanoFX.Pulse(this, Zombie ? new Color(1f, 0.1f, 0.1f) : Color.cyan);
			}
			goto IL_0758;
			IL_0758:
			if (IsPlayer)
			{
				Mode.Notify(role switch
				{
					CFNanoRole.Terminator => "BẠN LÀ KẺ HỦY DIỆT", 
					CFNanoRole.Hero => "BẠN ĐÃ TRỞ THÀNH ANH HÙNG", 
					_ => "BẠN ĐÃ BỊ LÂY NHIỄM", 
				}, 3f);
			}
		}
	}

	public void BecomeHero()
	{
		if (!CanChooseHero)
		{
			return;
		}
		if (IsPlayer)
		{
			CFNanoHeroSelection cFNanoHeroSelection = Mode.GetComponent<CFNanoHeroSelection>();
			if (!cFNanoHeroSelection)
			{
				cFNanoHeroSelection = Mode.gameObject.AddComponent<CFNanoHeroSelection>();
			}
			cFNanoHeroSelection.mode = Mode;
			cFNanoHeroSelection.Open(this);
		}
		else
		{
			Transform(CFNanoRole.Hero);
		}
	}

	public bool ChooseHero(int index)
	{
		if (!CanChooseHero || index < 0 || index >= CFNanoHeroCatalog.Load().Count)
		{
			return false;
		}
		Transform(CFNanoRole.Hero, 0, index);
		return true;
	}

	public void BecomeMaster(int nanoType = -1)
	{
		if (Role == CFNanoRole.Terminator && Alive && Mode.HeroReady && InfectScore >= 1)
		{
			if (IsPlayer && nanoType < 1 && (bool)CFZombieCatalog.Load())
			{
				Mode.GetComponent<CFZombieSelection>().OpenMasterChoice();
				return;
			}
			Transform(CFNanoRole.MasterTerminator, 0, -1, nanoType);
			Mode.Notify("ĐẠI KẺ HỦY DIỆT ĐÃ XUẤT HIỆN", 3f);
		}
	}

	public void RefreshModel(bool updateHands = true)
	{
		using (profileRefreshModel.Auto())
		{
			if (!WeaponsLocked || Dead)
			{
				return;
			}
			DestroyVisual();
			GameObject gameObject = GetComponent<CFZombieSpecialSkills>()?.AppearanceOverride ?? HeroProfile?.body ?? ZombieStage?.body ?? Mode.assets.Body(Role, Level, Species);
			if (!gameObject)
			{
				return;
			}
			GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, base.transform);
			gameObject2.name = "Nano role " + Role;
			if (Zombie)
			{
				gameObject2.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			}
			CFZombieDisguiseRig.Prepare(gameObject2);
			visual = gameObject2.AddComponent<CFNanoVisual>();
			visual.Initialize(this, gameObject);
			gameObject2.AddComponent<CFNanoUnityTransparency>().actor = this;
			gameObject2.AddComponent<CFNanoUnityWorldEffects>().actor = this;
			if (Zombie)
			{
				gameObject2.AddComponent<CFZombieLowHealthPulse>().actor = this;
			}
			if ((bool)Bot && Zombie)
			{
				CFBoneTextureSkinning.Attach(visual, gameObject);
			}
			if (updateHands && (bool)hands)
			{
				hands.SetRole();
			}
			if (IsPlayer)
			{
				Renderer[] componentsInChildren = gameObject2.GetComponentsInChildren<Renderer>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
				}
			}
		}
	}

	private void DestroyVisual()
	{
		if ((bool)visual)
		{
			visual.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(visual.gameObject);
			visual = null;
		}
	}

	public void SyncHealth()
	{
		HP = Mathf.Clamp(HP, 0f, MaxHP);
		if ((bool)Player)
		{
			Player.OverrideHealth(DisplayHP, MaxHP + (CFNanoUnityRoundRules.Of(this)?.TemporaryHP(this) ?? 0f), AP, (Role == CFNanoRole.Soldier) ? 100 : 0);
		}
	}

	public void SetImpactContext(CFNanoHitbox box, Vector3 point, Vector3 direction)
	{
		impactBox = box;
		impactPoint = point;
		impactDirection = direction;
		impactFrame = Time.frameCount;
	}

	public void ReceiveHit(float amount, Weapon_SO weapon, CFNanoActor attacker, CFHitZone zone, float distance)
	{
		if (!CFNanoBotControls.DamageAllowed(this, attacker))
		{
			return;
		}
		CFZombieParasite component = GetComponent<CFZombieParasite>();
		if ((bool)component && (bool)attacker && !attacker.Zombie && attacker != this)
		{
			component.Cure();
		}
		else
		{
			if (!CFNanoBotControls.DamageAllowed(this, attacker) || !Alive || !Mode.Fighting || !float.IsFinite(amount) || amount <= 0f || attacker == this || ((bool)attacker && attacker.Zombie == Zombie) || Time.time < InvulnerableUntil)
			{
				return;
			}
			float num = ((!weapon) ? ((float)((zone != CFHitZone.Head) ? 1 : 2)) : (CFDamageRules.Find(weapon)?.Zone(zone) ?? ((float)((zone != CFHitZone.Head) ? 1 : 2))));
			float num2 = ((!weapon) ? 1f : (CFDamageRules.Find(weapon)?.Range(distance) ?? 1f));
			impactZone = zone;
			bool knife = (bool)weapon && weapon.shootStyle == ShootStyle.Melee;
			float amount2 = amount * num * num2 * (((bool)attacker && !attacker.Zombie) ? (Mode.HumanMultiplier * ((Time.time < attacker.DamageBonusUntil) ? 1.5f : 1f)) : 1f);
			Hurt(amount2, attacker, knife, zone == CFHitZone.Head, weapon);
			impactFrame = -1;
			if (Zombie && Alive)
			{
				if (Time.time > pressureAt)
				{
					pressureAt = Time.time + 1f;
					pressure = 0;
				}
				if (++pressure >= 4 && (Role == CFNanoRole.Terminator || Role == CFNanoRole.MasterTerminator) && Time.time >= SkillReadyAt)
				{
					UseSkill();
				}
				if ((bool)visual)
				{
					visual.PlayAction("hit");
				}
			}
		}
	}

	private void GunImpact(CFNanoActor attacker)
	{
		GunHitSlowUntil = Mathf.Max(GunHitSlowUntil, Time.time + 0.35f);
		GunKnockUntil = Time.time + 0.12f;
		Vector3 normalized = Vector3.ProjectOnPlane(base.transform.position - attacker.transform.position, Vector3.up).normalized;
		if (!(normalized.sqrMagnitude < 0.01f))
		{
			if (gunPush != null)
			{
				StopCoroutine(gunPush);
			}
			gunPush = StartCoroutine(GunPush(normalized));
		}
	}

	private IEnumerator GunPush(Vector3 away)
	{
		GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.4f);
		float remaining = 0.5f;
		while (Alive && remaining > 0.001f)
		{
			if (PauseMenu.isPaused)
			{
				yield return null;
				continue;
			}
			float num = Mathf.Min(remaining, 0.5f * Mathf.Max(0.001f, Time.deltaTime) / 0.12f);
			CapsuleCollider component = GetComponent<CapsuleCollider>();
			float num2 = (component ? (component.radius * 0.92f) : 0.35f);
			float num3 = (Agent ? Agent.height : (component ? component.height : 2f));
			Vector3 vector = (((bool)Player && (bool)component) ? new Vector3(base.transform.position.x, component.bounds.min.y, base.transform.position.z) : base.transform.position);
			if (Physics.CapsuleCast(vector + Vector3.up * (num2 + 0.04f), vector + Vector3.up * Mathf.Max(num2 + 0.04f, num3 - num2), num2, away, out var hitInfo, num, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				num = Mathf.Max(0f, hitInfo.distance - 0.015f);
			}
			if (num <= 0.001f)
			{
				break;
			}
			if ((bool)Agent && Agent.enabled && Agent.isOnNavMesh && CFNanoBotControls.MovementAllowed(this))
			{
				CFBotLinkTraversal component2 = GetComponent<CFBotLinkTraversal>();
				if ((object)component2 == null || !component2.OwnsMovement)
				{
					Agent.isStopped = true;
					Agent.velocity = Vector3.zero;
					Agent.Move(away * num);
					goto IL_027a;
				}
			}
			if (!Player)
			{
				break;
			}
			Rigidbody component3 = GetComponent<Rigidbody>();
			if ((bool)component3)
			{
				component3.MovePosition(component3.position + away * num);
			}
			goto IL_027a;
			IL_027a:
			remaining -= num;
			yield return null;
		}
		gunPush = null;
	}

	public void ReceiveEnvironment(float amount)
	{
		CFBotMatch match = Mode.Match;
		CFNanoActor cFNanoActor = ((match.LastPlayerHitFrame == Time.frameCount && (bool)match.LastPlayerAttacker) ? match.LastPlayerAttacker.GetComponent<CFNanoActor>() : null);
		Weapon_SO weapon = (cFNanoActor ? match.LastPlayerWeapon : null);
		if ((bool)cFNanoActor)
		{
			ReceiveHit(amount, weapon, cFNanoActor, (!match.LastPlayerHeadshot) ? CFHitZone.Chest : CFHitZone.Head, Vector3.Distance(cFNanoActor.transform.position, base.transform.position));
		}
		else
		{
			Hurt(amount, null, knife: false, head: false);
		}
	}

	public void Hurt(float amount, CFNanoActor attacker, bool knife, bool head, Weapon_SO weapon = null, CFNanoDamageStyle numberStyle = CFNanoDamageStyle.Normal, bool infectSoldier = true)
	{
		if (!CFNanoBotControls.DamageAllowed(this, attacker) || !Alive || !Mode.Fighting || !float.IsFinite(amount) || amount <= 0f || Time.time < InvulnerableUntil)
		{
			return;
		}
		GetComponent<CFSubtletyFrozen>()?.ReceiveHit();
		GetComponent<CFZombieSpecialSkills>()?.BreakDisguise();
		amount *= CFAIZombieBoost.DamageFor(attacker);
		if ((bool)attacker && attacker.Role == CFNanoRole.Hero && Zombie)
		{
			amount *= 0.9f;
		}
		float num = 0f;
		CFNanoUnityRoundRules cFNanoUnityRoundRules = CFNanoUnityRoundRules.Of(this);
		if ((bool)cFNanoUnityRoundRules)
		{
			float value = amount;
			int grenade;
			if ((bool)weapon && (bool)weapon.weaponObject)
			{
				CFArsenalItem component = weapon.weaponObject.GetComponent<CFArsenalItem>();
				grenade = (((object)component != null && component.special == CFSpecialKind.Grenade) ? 1 : 0);
			}
			else
			{
				grenade = 0;
			}
			amount = cFNanoUnityRoundRules.Outgoing(attacker, value, (byte)grenade != 0, ref numberStyle);
			amount *= cFNanoUnityRoundRules.Incoming(this);
			float num2 = amount;
			amount = cFNanoUnityRoundRules.Absorb(this, amount);
			num = num2 - amount;
		}
		if ((bool)HeroRuntime)
		{
			amount = HeroRuntime.Absorb(amount, attacker);
		}
		amount *= CFQQZombieRules.ActiveIncoming(this);
		if (Shielded)
		{
			amount *= (ZombieRuntime ? ZombieRuntime.ShieldIncomingMultiplier : 0.15f);
		}
		if ((bool)ZombieRuntime?.Utility)
		{
			amount *= ZombieRuntime.Utility.IncomingMultiplier;
		}
		float num3 = Mathf.Min(HP, amount) + num;
		HP = Mathf.Max(0f, HP - amount);
		if (num3 > 0f && Zombie)
		{
			ZombieRuntime?.Utility?.ReceivedHit(num3);
		}
		if (Zombie && (bool)attacker && !attacker.Zombie && num3 > 0f && (HP <= 0f || Time.time - lastBloodAt >= 0.045f))
		{
			lastBloodAt = Time.time;
			Vector3 vector = ((impactFrame == Time.frameCount && impactDirection.sqrMagnitude > 0.001f) ? impactDirection : (AimPoint - attacker.Eye).normalized);
			CFBloodFeedback.EmitCharacterImpact((impactFrame == Time.frameCount) ? impactPoint : AimPoint, -vector, vector, 1.6f);
		}
		if (num3 > 0f && !knife && CFNanoUnityRoundRules.IsGun(weapon ? weapon : (attacker ? attacker.CurrentWeapon : null)))
		{
			Mode.HeadHealth?.Damage(this, attacker);
			Mode.AIBoost?.GunDamage(this, attacker, num3);
			if (Zombie && Alive && (bool)attacker && !attacker.Zombie)
			{
				GunImpact(attacker);
			}
		}
		Mode.DamageApplied(this, attacker, num3, knife, head, numberStyle);
		SyncHealth();
		if (num3 > 0f)
		{
			CFNanoHeroProfile heroProfile = HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SunWuKong)
			{
				GetComponent<CFSunWuKongPresentation>()?.Hurt(HP <= 0f);
			}
		}
		if (HP > 0f)
		{
			return;
		}
		if (Role == CFNanoRole.Soldier && infectSoldier)
		{
			HP = 1f;
			if ((bool)attacker && attacker.Zombie)
			{
				Mode.Infection(attacker, this);
			}
			else
			{
				Transform(CFNanoRole.NanoGhost, Mode.config.species);
			}
			return;
		}
		if ((bool)Mode.Native)
		{
			CFNanoHeroProfile heroProfile2 = HeroProfile;
			if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.SunWuKong)
			{
				CFNanoHeroProfile heroProfile3 = HeroProfile;
				PlaySound((heroProfile3 == null || heroProfile3.kind != CFNanoHeroKind.AsceticHero) ? ((Role == CFNanoRole.MasterTerminator) ? Mode.Native.masterDeath : ((Role == CFNanoRole.Terminator) ? Mode.assets.terminatorDeath : (((Species == 2 && Zombie) || (HeroProfile != null && HeroProfile.female)) ? Mode.Native.femaleDeath : Mode.Native.maleDeath))) : CFAsceticHeroData.Load()?.deathSound, 0.65f);
			}
		}
		chargeAt = -1f;
		meleeSerial++;
		Dead = true;
		Deaths++;
		if (Zombie)
		{
			CFZombieCorpse.Register(this);
		}
		Permanent = !Zombie || knife;
		RespawnAt = Time.time + CFNanoOriginalRules.Respawn(this);
		Stop();
		if ((bool)visual)
		{
			visual.PlayDeath(attacker ? attacker.transform.position : (base.transform.position + base.transform.forward), head);
		}
		if (Zombie && (bool)visual)
		{
			CFBloodSurfaces.BeginWound(visual.Chest ? visual.Chest : visual.transform, AimPoint, Vector3.down, 1.2f, impactDirection);
		}
		if ((bool)Bot)
		{
			Collider[] array = originalHitboxes;
			foreach (Collider collider in array)
			{
				if ((bool)collider)
				{
					collider.enabled = false;
				}
			}
		}
		if ((bool)Player)
		{
			Player.GetComponent<PlayerControl>().LoseControl();
			if ((bool)hands)
			{
				hands.Hide();
			}
		}
		Mode.Killed(this, attacker, weapon ? weapon : (attacker ? attacker.CurrentWeapon : null), head, Permanent);
	}

	public void Revive()
	{
		if (!Zombie || Permanent || !Mode.Fighting)
		{
			return;
		}
		ZombieRuntime?.ApplyQueuedOnRespawn();
		Dead = false;
		NanoKillStreak = 0;
		HP = MaxHP;
		InvulnerableUntil = Time.time + 1.2f;
		Teleport(CFNanoUnityRoundRules.Of(this)?.RespawnPoint(this) ?? Mode.SpawnPoint(zombie: true));
		if ((bool)Mode.Native && (bool)Mode.Native.transformationFx)
		{
			CFNanoFX.NativeBurst(Mode, Mode.Native.transformationFx, base.transform.position, 2f);
		}
		RefreshModel();
		SyncHealth();
		if ((bool)Player)
		{
			Player.GetComponent<PlayerControl>().GrantControl();
			Player.GetComponent<PlayerControl>().LoseShootingControl();
			if ((bool)hands)
			{
				hands.SetRole();
			}
		}
	}

	public void Teleport(Vector3 point)
	{
		if ((bool)Player)
		{
			Player.Respawn(point + Vector3.up * 1.05f);
			Player.GetComponent<PlayerDependencies>().PlayerMovementEvents.Events.OnRespawn.Invoke(point + Vector3.up * 1.05f, CFMapInfo.Facing(Mode.Match, Member.team, point), arg2: true, arg3: true);
		}
		else if ((bool)Agent)
		{
			Agent.enabled = true;
			if (Agent.isOnNavMesh)
			{
				Agent.ResetPath();
			}
			Agent.Warp(point);
			if (Agent.isOnNavMesh)
			{
				Agent.isStopped = false;
			}
		}
		SyncHealth();
	}

	public void UseSkill()
	{
		if (ZombieStage != null)
		{
			if (IsPlayer)
			{
				ZombieRuntime?.TryPrimary();
			}
			else
			{
				ZombieRuntime?.BotUse(Brain ? Brain.Target : null);
			}
		}
		else
		{
			if (Time.time < FrozenUntil || !CFNanoBotControls.AttacksAllowed(this) || !Alive || !Mode.Fighting || Time.time < SkillReadyAt)
			{
				return;
			}
			if (Role == CFNanoRole.Hero && (bool)HeroRuntime)
			{
				HeroRuntime.UseSkill();
				return;
			}
			if (Role == CFNanoRole.Hero)
			{
				ShieldUntil = Time.time + 3f;
				SkillReadyAt = Time.time + 15f;
				StartCoroutine(Dash());
			}
			else
			{
				if (!Zombie || !(HP > 1000f))
				{
					return;
				}
				HP -= 500f;
				SyncHealth();
				SpeedUntil = Time.time + 5f;
				SkillReadyAt = Time.time + 20f;
				if (Species == 2 && Role == CFNanoRole.NanoGhost)
				{
					HiddenUntil = Time.time + 3f;
				}
				if (Role == CFNanoRole.Terminator || Role == CFNanoRole.MasterTerminator)
				{
					ShieldUntil = Time.time + 3f;
				}
			}
			if ((bool)visual && Role == CFNanoRole.Hero)
			{
				visual.PlayAction("skill");
			}
			if ((bool)Mode.Native)
			{
				PlaySound((Role == CFNanoRole.Hero) ? Mode.Native.heroSkill : ((Species == 2 && Role == CFNanoRole.NanoGhost) ? Mode.Native.nurseSkill : ((Role == CFNanoRole.MasterTerminator) ? Mode.Native.masterSkill : ((Role == CFNanoRole.Terminator) ? Mode.Native.termSkill : Mode.Native.speedSkill))), 0.75f);
			}
			if (!GetComponent<CFNanoNativeShield>())
			{
				base.gameObject.AddComponent<CFNanoNativeShield>();
			}
			CFNanoFX.Pulse(this, Color.cyan);
			if (IsPlayer)
			{
				Mode.Mark("DefenseNano");
			}
		}
	}

	private IEnumerator Dash()
	{
		GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.35f);
		if (!Player)
		{
			yield break;
		}
		Rigidbody body = Player.GetComponent<Rigidbody>();
		Transform transform = Player.GetComponent<WeaponController>().MainCamera.transform;
		Vector3 direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
		float end = Time.time + 0.23f;
		while (Time.time < end && Alive && !PauseMenu.isPaused)
		{
			Vector3 position = body.position;
			float num = 12f * Time.fixedDeltaTime;
			if (!Physics.CapsuleCast(position + Vector3.up * 0.4f, position + Vector3.up * 1.5f, 0.35f, direction, num, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				body.MovePosition(position + direction * num);
				yield return new WaitForFixedUpdate();
				continue;
			}
			break;
		}
	}

	public bool Attack(CFNanoActor target, bool heavy = false)
	{
		if (Zombie && (bool)ZombieRuntime?.Demon)
		{
			int num = ZombieRuntime.Demon.Attack(heavy);
			if (num >= 0)
			{
				return num > 0;
			}
		}
		if (Zombie && (bool)ZombieRuntime?.Viper)
		{
			int num2 = ZombieRuntime.Viper.Attack(heavy);
			if (num2 >= 0)
			{
				return num2 > 0;
			}
		}
		if (Zombie && (bool)ZombieRuntime?.Utility)
		{
			int num3 = ZombieRuntime.Utility.Attack(heavy);
			if (num3 >= 0)
			{
				return num3 > 0;
			}
		}
		if (Zombie && (bool)hands && hands.TransientBusy)
		{
			return false;
		}
		CFZombieRuntime zombieRuntime = ZombieRuntime;
		if ((object)zombieRuntime != null && zombieRuntime.Special?.Charging == true)
		{
			return false;
		}
		GetComponent<CFZombieSpecialSkills>()?.BreakDisguise();
		if (Time.time < FrozenUntil)
		{
			return false;
		}
		if (Role == CFNanoRole.Hero && (bool)HeroRuntime && HeroRuntime.ActionLocked)
		{
			return false;
		}
		if (!CFNanoBotControls.AttacksAllowed(this))
		{
			return false;
		}
		if (Role == CFNanoRole.Hero && (((bool)HeroRuntime && HeroRuntime.ChangingForm) || ((bool)hands && (hands.Drawing || hands.TransientBusy))))
		{
			return false;
		}
		CFNanoHeroProfile heroProfile = HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MysticHero)
		{
			CFMysticHeroSkills component = GetComponent<CFMysticHeroSkills>();
			if ((object)component != null && component.HeldMode == 2)
			{
				if (!heavy)
				{
					return GetComponent<CFMysticHeroSkills>().ThrowGrenade(target);
				}
				return false;
			}
		}
		if (Role == CFNanoRole.Hero && (bool)HeroRuntime && HeroRuntime.UsesRanged)
		{
			return HeroRuntime.Fire(target, heavy);
		}
		if (Role == CFNanoRole.Hero)
		{
			CFNanoHeroProfile heroProfile2 = HeroProfile;
			if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.GhostBlade)
			{
				CFGhostBladeSkills component2 = GetComponent<CFGhostBladeSkills>();
				if ((bool)component2 && HeroRuntime.BattleForm && heavy)
				{
					return component2.BeginGuard();
				}
				if ((bool)component2 && component2.Guarding)
				{
					return false;
				}
				if (!heavy && (bool)component2 && component2.TryExecute(target))
				{
					return true;
				}
			}
		}
		if (!Alive || !Mode.Fighting || Time.time < nextMelee)
		{
			return false;
		}
		int num4 = ++comboIndex;
		CFSourceAnimation cFSourceAnimation = CFNanoMelee.Clip(this, heavy, num4);
		float num5 = CFNanoMelee.Rate(this, heavy);
		float b = ((cFSourceAnimation != null && cFSourceAnimation.times.Length != 0) ? ((float)cFSourceAnimation.times.Last() * 0.001f / num5) : 0.95f);
		nextMelee = Time.time + Mathf.Max(0.15f, b);
		int serial = ++meleeSerial;
		if ((bool)visual)
		{
			visual.PlayAction(heavy ? "heavy" : "attack", num4, num5);
		}
		if ((bool)hands)
		{
			hands.PlayAttack(heavy, num4, num5);
		}
		if (Zombie)
		{
			GetComponent<CFZombieViewEffects>()?.Attack(heavy, (num4 % 2 == 1) ? 1 : 2);
			CFZombieViewEffects.WorldAttack(this, heavy, (num4 % 2 == 1) ? 1 : 2);
		}
		CFNanoHeroProfile heroProfile3 = HeroProfile;
		if (heroProfile3 != null && heroProfile3.kind == CFNanoHeroKind.SunWuKong)
		{
			GetComponent<CFSunWuKongPresentation>()?.BeginAttack(heavy, num4);
		}
		StartCoroutine(ResolveNativeAttack(serial, target, heavy, cFSourceAnimation, num5));
		return true;
	}

	private IEnumerator ResolveNativeAttack(int serial, CFNanoActor target, bool heavy, CFSourceAnimation clip, float rate)
	{
		CFNanoMelee.TimedEvent[] array = ((clip != null) ? CFNanoMelee.Events(clip, rate) : new CFNanoMelee.TimedEvent[1]
		{
			new CFNanoMelee.TimedEvent
			{
				time = 0.16f,
				key = "KnifeAttack"
			}
		});
		bool sounded = false;
		float previous = 0f;
		CFNanoMelee.TimedEvent[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			CFNanoMelee.TimedEvent ev = array2[i];
			if (ev.time > previous)
			{
				yield return new WaitForSeconds(ev.time - previous);
			}
			previous = ev.time;
			if (!Alive || !Mode.Fighting || serial != meleeSerial || Time.time < FrozenUntil || !CFNanoBotControls.AttacksAllowed(this))
			{
				break;
			}
			while (PauseMenu.isPaused)
			{
				yield return null;
			}
			if (ev.key.IndexOf("Sound", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				if (!sounded)
				{
					CFNanoHeroProfile heroProfile = HeroProfile;
					AudioClip[] array3 = ((heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero) ? CFNanoMelee.Swings(this) : new AudioClip[1] { heavy ? CFAsceticHeroData.Load().heavySound : CFAsceticHeroData.Load().lightSound });
					AudioClip audioClip = CFNanoCombatAudio.Load()?.Swing(this, heavy, comboIndex);
					CFNanoHeroProfile heroProfile2 = HeroProfile;
					if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.SunWuKong)
					{
						if ((bool)audioClip)
						{
							PlaySound(audioClip, 0.7f);
						}
						else if (array3 != null && array3.Length != 0)
						{
							PlaySound(array3[UnityEngine.Random.Range(0, array3.Length)], 0.7f);
						}
					}
					sounded = true;
				}
				if (ev.key.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}
			}
			if (ev.key.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				CFNanoHeroProfile heroProfile3 = HeroProfile;
				if (heroProfile3 != null && heroProfile3.kind == CFNanoHeroKind.SunWuKong)
				{
					GetComponent<CFSunWuKongPresentation>()?.Strike(heavy, comboIndex);
				}
				ResolveContact(target, heavy);
			}
		}
	}

	private void ResolveContact(CFNanoActor target, bool heavy)
	{
		if ((Zombie && !target && CFMechanicTurret.HitNearby(this)) || !CFNanoBotControls.AttacksAllowed(this))
		{
			return;
		}
		if (IsPlayer)
		{
			Transform view = Player.GetComponent<WeaponController>().MainCamera.transform;
			target = (from a in Mode.Actors
				where (bool)a && a != this && a.Alive && a.Zombie != Zombie && Vector3.Distance(Eye, a.AimPoint) < CFNanoMelee.Reach(this, heavy, 3.2f) && Vector3.Angle(view.forward, a.AimPoint - view.position) < 65f
				orderby Vector3.Distance(Eye, a.AimPoint)
				select a).FirstOrDefault();
		}
		if (!target || !target.Alive || Vector3.Distance(base.transform.position, target.transform.position) > CFNanoMelee.Reach(this, heavy) || Physics.Linecast(Eye, target.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return;
		}
		CFNanoHeroProfile heroProfile = HeroProfile;
		object obj;
		if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero)
		{
			CFNanoHeroProfile heroProfile2 = HeroProfile;
			if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.WomanHumanBoss)
			{
				CFNanoHeroProfile heroProfile3 = HeroProfile;
				if (heroProfile3 == null || heroProfile3.kind != CFNanoHeroKind.GhostBlade)
				{
					CFNanoHeroProfile heroProfile4 = HeroProfile;
					obj = ((heroProfile4 != null && heroProfile4.kind == CFNanoHeroKind.DevilHunter) ? HeroProfile.hands.GetComponent<CFWeaponSoundPlayer>()?.soundSet?.Find("DevilHit") : null);
				}
				else
				{
					obj = HeroProfile.hands.GetComponent<CFWeaponSoundPlayer>()?.soundSet?.Find("GhostHit");
				}
			}
			else
			{
				obj = CFClassicHeroFxAssets.Load()?.axeHit;
			}
		}
		else
		{
			obj = Mode.assets.meleeHit;
		}
		AudioClip audioClip = (AudioClip)obj;
		target.PlaySound(audioClip ? audioClip : ((Role == CFNanoRole.MasterTerminator && (bool)Mode.Native) ? Mode.Native.masterImpact : Mode.assets.meleeHit), 0.55f);
		if (Zombie)
		{
			ZombieRuntime?.Viper?.OnContact(target);
			if (Time.time >= target.InvulnerableUntil)
			{
				if (target.Role == CFNanoRole.Hero)
				{
					float hP = target.HP;
					target.Hurt(CFNanoMelee.Damage(this, heavy), this, knife: false, head: false);
					ZombieRuntime?.OnDealtDamage(target, hP - target.HP);
				}
				else
				{
					ZombieRuntime?.Utility?.AddSweepEnergy(0.05f);
					Mode.Infection(this, target);
				}
			}
		}
		else
		{
			target.Hurt(CFNanoMelee.Damage(this, heavy), this, knife: true, head: false, CurrentWeapon);
			if ((bool)HeroRuntime)
			{
				HeroRuntime.OnMeleeContact(target, heavy);
			}
		}
	}

	public void Stop()
	{
		if ((bool)ZombieRuntime)
		{
			ZombieRuntime.ResetCombat(keepQueue: true);
		}
		if ((bool)HeroRuntime)
		{
			HeroRuntime.ResetRole();
		}
		pendingTarget = null;
		if ((bool)Agent && Agent.enabled && Agent.isOnNavMesh)
		{
			Agent.isStopped = true;
			Agent.ResetPath();
		}
		if ((bool)Bot)
		{
			Bot.weaponVisual.Silence();
		}
	}

	private void LateUpdate()
	{
		if (!Mode)
		{
			return;
		}
		if (PauseMenu.isPaused)
		{
			chargeAt = -1f;
		}
		if (!Player)
		{
			return;
		}
		WeaponController component = Player.GetComponent<WeaponController>();
		if (Role == CFNanoRole.Soldier)
		{
			Mode.PrepareGun(component);
		}
		if (!Zombie && Role == CFNanoRole.Soldier && Time.time < InfiniteAmmoUntil && (bool)component.Id && CFNanoUnityRoundRules.IsGun(component.Weapon))
		{
			component.Id.totalBullets = 200;
			component.Id.bulletsLeftInMagazine = component.Id.weapon.magazineSize;
		}
		PlayerControl component2 = Player.GetComponent<PlayerControl>();
		if (WeaponsLocked)
		{
			if (component.IsReloading)
			{
				component.reloadBehaviour.StopReload();
			}
			component2.LoseShootingControl();
			Player.GetComponent<WeaponController>().WeaponHolder.gameObject.SetActive(value: false);
			Player.GetComponent<PlayerDependencies>().PlayerMultipliers.WeightMultiplier.BaseValue = 1f;
		}
		if (Dead)
		{
			component2.LoseControl();
		}
		Keyboard current;
		Mouse current2;
		CFNanoHeroRuntime heroRuntime;
		int form;
		if (Alive && Time.time >= FrozenUntil && Mode.Fighting && !PauseMenu.isPaused && component2.CameraControllable && !Mode.Match.MenuOpen)
		{
			CFZombieSelection component3 = Mode.GetComponent<CFZombieSelection>();
			if ((object)component3 == null || !component3.SuppressGameplay)
			{
				CFNanoHeroSelection component4 = Mode.GetComponent<CFNanoHeroSelection>();
				if ((object)component4 == null || !component4.SuppressGameplay)
				{
					CFNanoHeroTester component5 = Mode.GetComponent<CFNanoHeroTester>();
					if ((object)component5 == null || !component5.SuppressGameplay)
					{
						current = Keyboard.current;
						current2 = Mouse.current;
						if (current != null && current.eKey.wasPressedThisFrame)
						{
							CFZombieStage zombieStage = ZombieStage;
							if (zombieStage != null && zombieStage.resource.StartsWith("QueenTerminator"))
							{
								ZombieRuntime?.TryAbsorb();
							}
							else if (Role == CFNanoRole.Soldier)
							{
								BecomeHero();
							}
							else if (Role == CFNanoRole.Terminator)
							{
								BecomeMaster();
							}
						}
						if (current != null && current.fKey.wasPressedThisFrame && ZombieStage == null)
						{
							CFNanoHeroProfile heroProfile = HeroProfile;
							if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero)
							{
								UseSkill();
							}
						}
						if (current != null && Role == CFNanoRole.Hero && (bool)HeroRuntime)
						{
							if (current.digit1Key.wasPressedThisFrame)
							{
								CFNanoHeroProfile heroProfile2 = HeroProfile;
								if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.SubtletyHero)
								{
									heroRuntime = HeroRuntime;
									CFNanoHeroProfile heroProfile3 = HeroProfile;
									if (heroProfile3 == null || heroProfile3.kind != CFNanoHeroKind.MechanicHero)
									{
										CFNanoHeroProfile heroProfile4 = HeroProfile;
										if (heroProfile4 == null || heroProfile4.kind != CFNanoHeroKind.MechanicWomanHero)
										{
											form = 0;
											goto IL_030b;
										}
									}
									form = 1;
									goto IL_030b;
								}
								GetComponent<CFSubtletyHeroSkills>()?.CycleForm();
							}
							goto IL_0311;
						}
						goto IL_04ed;
					}
				}
			}
		}
		goto IL_082e;
		IL_0311:
		if (current.digit3Key.wasPressedThisFrame)
		{
			CFNanoHeroProfile heroProfile5 = HeroProfile;
			if (heroProfile5 == null || heroProfile5.kind != CFNanoHeroKind.MechanicHero)
			{
				CFNanoHeroProfile heroProfile6 = HeroProfile;
				if (heroProfile6 == null || heroProfile6.kind != CFNanoHeroKind.MechanicWomanHero)
				{
					goto IL_035b;
				}
			}
			HeroRuntime.SelectWeaponForm(0);
		}
		goto IL_035b;
		IL_030b:
		heroRuntime.SelectWeaponForm(form);
		goto IL_0311;
		IL_04ed:
		if (current != null && current.rKey.wasPressedThisFrame)
		{
			if (Role == CFNanoRole.MasterTerminator && ZombieStage == null)
			{
				Roar();
			}
			else if ((bool)HeroRuntime && Role == CFNanoRole.Hero)
			{
				HeroRuntime.Alternate();
			}
		}
		if (WeaponsLocked && current2 != null)
		{
			if (Role == CFNanoRole.MasterTerminator && ZombieStage == null)
			{
				if (current2.rightButton.wasPressedThisFrame)
				{
					chargeAt = Time.time;
				}
				if (current2.rightButton.wasReleasedThisFrame && chargeAt >= 0f)
				{
					if (CFNanoFireball.TryFire(this, null, Mathf.Max(0.25f, FireballCharge)) && (bool)hands)
					{
						hands.PlayAttack(heavy: true, 0, CFNanoMelee.Rate(this, heavy: true));
					}
					chargeAt = -1f;
				}
			}
			if (Role == CFNanoRole.Hero)
			{
				CFNanoHeroProfile heroProfile7 = HeroProfile;
				if (heroProfile7 != null && heroProfile7.kind == CFNanoHeroKind.SubtletyHero)
				{
					CFSubtletyHeroSkills component6 = GetComponent<CFSubtletyHeroSkills>();
					if ((bool)component6 && component6.RevengeEquipped)
					{
						if (current2.leftButton.wasPressedThisFrame)
						{
							component6.BeginRevengeCharge();
						}
						if (current2.leftButton.wasReleasedThisFrame)
						{
							component6.ReleaseRevenge();
						}
					}
					else if ((bool)component6 && component6.Charging)
					{
						if (current2.leftButton.wasReleasedThisFrame)
						{
							component6.ReleaseRevenge();
						}
					}
					else if ((HeroRuntime.FormIndex == 0) ? current2.leftButton.isPressed : current2.leftButton.wasPressedThisFrame)
					{
						Attack(null);
					}
					goto IL_082e;
				}
			}
			CFNanoHeroProfile heroProfile8 = HeroProfile;
			if (heroProfile8 != null && heroProfile8.kind == CFNanoHeroKind.TopMasterHero)
			{
				CFTopMasterGrenadeSkills component7 = GetComponent<CFTopMasterGrenadeSkills>();
				if ((object)component7 != null && component7.Held)
				{
					if (current2.leftButton.wasPressedThisFrame)
					{
						Attack(null);
					}
					goto IL_082e;
				}
			}
			CFNanoHeroProfile heroProfile9 = HeroProfile;
			if (heroProfile9 != null && heroProfile9.kind == CFNanoHeroKind.MysticHero)
			{
				CFMysticHeroSkills component8 = GetComponent<CFMysticHeroSkills>();
				if ((object)component8 != null && component8.HeldMode == 2)
				{
					if (current2.leftButton.wasPressedThisFrame)
					{
						Attack(null);
					}
					goto IL_082e;
				}
			}
			if (Role == CFNanoRole.Hero && HeroProfile != null && HeroProfile.sniper)
			{
				if (current2.rightButton.wasPressedThisFrame)
				{
					HeroRuntime.CycleZoom();
				}
				if (current2.leftButton.isPressed)
				{
					Attack(null);
				}
			}
			else if (ZombieRuntime?.Special?.Charging != true && (current2.leftButton.isPressed || ((Role != CFNanoRole.MasterTerminator || ZombieStage != null) && current2.rightButton.isPressed)))
			{
				Attack(null, (Role != CFNanoRole.MasterTerminator || ZombieStage != null) && current2.rightButton.isPressed);
			}
		}
		goto IL_082e;
		IL_035b:
		if (current.digit2Key.wasPressedThisFrame)
		{
			CFNanoHeroProfile heroProfile10 = HeroProfile;
			if (heroProfile10 == null || heroProfile10.kind != CFNanoHeroKind.MechanicHero)
			{
				CFNanoHeroProfile heroProfile11 = HeroProfile;
				if (heroProfile11 == null || heroProfile11.kind != CFNanoHeroKind.MechanicWomanHero)
				{
					CFNanoHeroProfile heroProfile12 = HeroProfile;
					if (heroProfile12 == null || heroProfile12.kind != CFNanoHeroKind.SubtletyHero)
					{
						GameObject[] alternateHands = HeroProfile.alternateHands;
						int num = ((alternateHands != null) ? alternateHands.Length : 0);
						if (num > 0)
						{
							HeroRuntime.SelectWeaponForm(HeroRuntime.FormIndex % num + 1);
						}
					}
				}
			}
		}
		if (current.digit4Key.wasPressedThisFrame)
		{
			CFNanoHeroProfile heroProfile13 = HeroProfile;
			if (heroProfile13 == null || heroProfile13.kind != CFNanoHeroKind.SubtletyHero)
			{
				goto IL_0487;
			}
		}
		CFNanoHeroProfile heroProfile14 = HeroProfile;
		if (heroProfile14 == null || heroProfile14.kind != CFNanoHeroKind.MysticHero)
		{
			CFNanoHeroProfile heroProfile15 = HeroProfile;
			if (heroProfile15 == null || heroProfile15.kind != CFNanoHeroKind.MechanicHero)
			{
				CFNanoHeroProfile heroProfile16 = HeroProfile;
				if (heroProfile16 == null || heroProfile16.kind != CFNanoHeroKind.MechanicWomanHero)
				{
					CFNanoHeroProfile heroProfile17 = HeroProfile;
					if (heroProfile17 == null || heroProfile17.kind != CFNanoHeroKind.SubtletyHero)
					{
						goto IL_0494;
					}
				}
			}
		}
		if (current.gKey.wasPressedThisFrame)
		{
			goto IL_0487;
		}
		goto IL_0494;
		IL_0487:
		HeroRuntime.UseUtility();
		goto IL_0494;
		IL_082e:
		ApplyPlayerLocomotion();
		SyncHealth();
		return;
		IL_0494:
		CFNanoHeroProfile heroProfile18 = HeroProfile;
		if (heroProfile18 == null || heroProfile18.kind != CFNanoHeroKind.MasterHumanHero)
		{
			CFNanoHeroProfile heroProfile19 = HeroProfile;
			if (heroProfile19 == null || heroProfile19.kind != CFNanoHeroKind.TopMasterHero)
			{
				CFNanoHeroProfile heroProfile20 = HeroProfile;
				if (heroProfile20 == null || heroProfile20.kind != CFNanoHeroKind.AsceticHero)
				{
					goto IL_04ed;
				}
			}
		}
		if (current.gKey.wasPressedThisFrame)
		{
			UseSkill();
		}
		goto IL_04ed;
	}

	public void ApplyPlayerLocomotion(bool force = false)
	{
		if (!Player || !Alive)
		{
			return;
		}
		if (!nativeMovement)
		{
			nativeMovement = Player.GetComponent<PlayerMovement>();
		}
		if (!nativeMovement)
		{
			return;
		}
		PlayerMovementSettings playerSettings = nativeMovement.playerSettings;
		bool flag = Role != CFNanoRole.Soldier;
		float num = (flag ? MovementSpeedScale : (1.08f * CFAIZombieBoost.SpeedFor(this) * (GetComponent<CFZombieRoarDebuff>()?.Multiplier ?? 1f) * (GetComponent<CFDemonDiveSlowDebuff>()?.Multiplier ?? 1f)));
		bool num2 = force || lastMoveRole != Role || !Mathf.Approximately(lastMoveScale, num);
		playerSettings.walkSpeed = originalWalk * num;
		playerSettings.runSpeed = originalRun * num;
		playerSettings.crouchSpeed = originalCrouch * num;
		WeaponController component = Player.GetComponent<WeaponController>();
		float num3 = (flag ? 1f : (component.Weapon ? component.Weapon.weightMultiplier : 1f));
		if (!flag)
		{
			num3 *= GetComponent<CFZombieReaperDebuff>()?.Multiplier ?? 1f;
			if (Time.time < DisorientedUntil)
			{
				num3 *= 0.45f;
			}
		}
		Player.GetComponent<PlayerDependencies>().PlayerMultipliers.WeightMultiplier.BaseValue = num3;
		if (num2)
		{
			float currentSpeed = (nativeMovement.IsCrouching ? playerSettings.crouchSpeed : playerSettings.walkSpeed);
			if (!flag && component.IsAiming && (bool)component.Weapon && component.Weapon.setMovementSpeedWhileAiming)
			{
				currentSpeed = component.Weapon.movementSpeedWhileAiming;
			}
			nativeMovement.CurrentSpeed = currentSpeed;
		}
		lastMoveRole = Role;
		lastMoveScale = num;
	}

	public void Shutdown()
	{
		CFNanoWorldSkinBudget.Restore(originalSkinStates);
		if ((bool)queryBody)
		{
			UnityEngine.Object.Destroy(queryBody);
			queryBody = null;
		}
		if (originalHitboxes != null && originalCollisionExclusions != null)
		{
			for (int i = 0; i < originalHitboxes.Length; i++)
			{
				if ((bool)originalHitboxes[i])
				{
					originalHitboxes[i].excludeLayers = originalCollisionExclusions[i];
				}
			}
		}
		if ((bool)ZombieRuntime)
		{
			ZombieRuntime.ResetState();
		}
		if ((bool)HeroRuntime)
		{
			HeroRuntime.ResetRole();
		}
		StopAllCoroutines();
		CancelInvoke();
		DestroyVisual();
		if ((bool)hands)
		{
			hands.Hide();
		}
		if ((bool)Player)
		{
			WeaponController component = Player.GetComponent<WeaponController>();
			if ((bool)component && (bool)component.WeaponHolder)
			{
				component.WeaponHolder.gameObject.SetActive(value: true);
			}
			PlayerMovement component2 = Player.GetComponent<PlayerMovement>();
			if ((bool)component2 && component2.playerSettings != null)
			{
				component2.playerSettings.walkSpeed = originalWalk;
				component2.playerSettings.runSpeed = originalRun;
				component2.playerSettings.crouchSpeed = originalCrouch;
				component2.CurrentSpeed = (component2.IsCrouching ? originalCrouch : originalWalk);
			}
			Weapon_SO weapon_SO = (component ? component.Weapon : null);
			PlayerDependencies component3 = Player.GetComponent<PlayerDependencies>();
			if ((bool)component3 && component3.PlayerMultipliers != null)
			{
				component3.PlayerMultipliers.WeightMultiplier.BaseValue = (weapon_SO ? weapon_SO.weightMultiplier : 1f);
			}
			PlayerControl component4 = Player.GetComponent<PlayerControl>();
			if ((bool)component4)
			{
				component4.GrantControl();
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)Mode)
		{
			Mode.Actors.Remove(this);
		}
		DestroyVisual();
	}
}
