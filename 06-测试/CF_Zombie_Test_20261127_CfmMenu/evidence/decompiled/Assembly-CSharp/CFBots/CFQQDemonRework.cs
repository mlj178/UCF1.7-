using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1180)]
public sealed class CFQQDemonRework : MonoBehaviour
{
	public enum DivePhase
	{
		Idle = 0,
		Hover = 2,
		Launch = 3,
		Dive = 4,
		Impact = 5
	}

	public CFNanoActor Actor;

	public const int DiveHpCost = 300;

	public const float DiveCooldownSeconds = 10f;

	public const float DiveMinStartHeight = 1.2f;

	public const float DiveReuseLandHeight = 0.8f;

	public const float DiveRiseHeight = 2f;

	public const float DiveRiseTime = 0.3f;

	public const float DiveConfirmLockTime = 0.3f;

	public const float DiveHoverMaxTime = 5f;

	public const float DiveAimMaxDist = 70f;

	public const float DiveAimMaxSlopeDeg = 50f;

	public const float DiveAimMaxDrop = 25f;

	public const float DiveLandStepUp = 0.66f;

	public const float DiveLandStandCheck = 0.6f;

	public const float DivePrecheckRadiusScale = 1.2f;

	public const float DiveLaunchDelay = 0.3f;

	public const float DiveSpeed = 85f;

	public const float DiveMaxFlightTime = 4f;

	public const float DiveShortDistanceThreshold = 7f;

	public const float DiveImpactLockTime = 0.8f;

	public const float DiveDamageSoldier = 50f;

	public const float DiveDamageHero = 2500f;

	public const float DiveBoomRadius = 7.5f;

	public const float DiveSlowRadius = 7f;

	public const float DiveSlowDuration = 3f;

	public const float DiveSlowMultiplier = 0.2f;

	public const float DiveLandFovKick = 25f;

	public const float DiveLandFovKickTime = 1.1f;

	public const float DashSpeed = 25f;

	public const float DashDuration = 0.3f;

	public const float DashCooldownSeconds = 4f;

	public const int DashFinalMaxStacks = 2;

	public const float DashReaperHealRatio = 0.1f;

	public const float DashFovAdd = 20f;

	public const float GlideMaxTime = 5f;

	public const float GlideMaxFallSpeed = 4.5f;

	public const float GlideCooldownSeconds = 1f;

	public const float GlideHorizontalDrag = 7f;

	public const float GlideMinStartHeight = 1f;

	public const float GlideLandHeight = 0.8f;

	public float GlideHorizontalMaxSpeed = 20f;

	private int boundNanoType = -1;

	private float diveReadyAt;

	private float dashRechargeAt;

	private float glideReadyAt;

	private bool requireGroundBeforeDive;

	private float nextDiveReadinessAt;

	private float nextDiveHintAt;

	private bool cachedDiveReady;

	private Vector3 hoverOrigin;

	private Vector3 hoverAnchor;

	private float hoverStartAt;

	private float hoverEndAt;

	private Vector3 diveStartPos;

	private Vector3 diveControlPos;

	private Vector3 diveTargetPos;

	private float divePhaseStartAt;

	private float diveFlightDuration;

	private bool diveShortMode;

	private float impactEndAt;

	private bool savedUseGravity;

	private bool gravityOverridden;

	private bool controlOwned;

	private bool previousMovementControl;

	private bool fovOwned;

	private bool glideNeedsRelease;

	private bool agentDisabledForSkill;

	private Vector3 dashDir;

	private float dashEndAt;

	private float glideEndAt;

	private string lastGlideClip;

	private GameObject hoverFx;

	private GameObject diveFx;

	private GameObject dashWorldFx;

	private GameObject dashPvFx;

	private GameObject aimRing;

	private GameObject validAimFx;

	private GameObject invalidAimFx;

	private bool hoverLoop;

	private Renderer aimRingRenderer;

	private Material aimRingMaterial;

	public DivePhase Phase { get; private set; }

	public bool IsHovering => Phase == DivePhase.Hover;

	public bool IsDiving
	{
		get
		{
			if (Phase != DivePhase.Launch)
			{
				return Phase == DivePhase.Dive;
			}
			return true;
		}
	}

	public bool IsImpactLocked => Phase == DivePhase.Impact;

	public bool IsDiveBusy => Phase != DivePhase.Idle;

	public bool IsDashing { get; private set; }

	public bool IsGliding { get; private set; }

	public bool HoverAimValid { get; private set; }

	public Vector3 HoverTargetPoint { get; private set; }

	public int DashCharges { get; private set; } = 1;

	public int DashMaxCharges
	{
		get
		{
			if (!IsFinalVariant(Actor?.ZombieStage))
			{
				return 1;
			}
			return 2;
		}
	}

	public float DiveCooldown => Mathf.Max(0f, diveReadyAt - Time.time);

	public float DashCooldown
	{
		get
		{
			if (DashCharges < DashMaxCharges)
			{
				return Mathf.Max(0f, dashRechargeAt - Time.time);
			}
			return 0f;
		}
	}

	public float GlideCooldown => Mathf.Max(0f, glideReadyAt - Time.time);

	public float HoverRemaining
	{
		get
		{
			if (Phase != DivePhase.Hover)
			{
				return 0f;
			}
			return Mathf.Max(0f, hoverEndAt - Time.time);
		}
	}

	public float GlideRemaining
	{
		get
		{
			if (!IsGliding)
			{
				return 0f;
			}
			return Mathf.Max(0f, glideEndAt - Time.time);
		}
	}

	public bool ActiveForActor
	{
		get
		{
			if ((bool)Actor && Actor.Alive && Actor.Zombie)
			{
				return IsReworkStage(Actor.ZombieStage);
			}
			return false;
		}
	}

	public bool DiveAvailable
	{
		get
		{
			if (Phase == DivePhase.Hover)
			{
				if (HoverAimValid)
				{
					return Time.time >= hoverStartAt + 0.3f;
				}
				return false;
			}
			if (!ActiveForActor || IsDiveBusy || IsDashing || DiveCooldown > 0f || Actor.HP <= 300f || requireGroundBeforeDive)
			{
				return false;
			}
			if (Time.time >= nextDiveReadinessAt)
			{
				nextDiveReadinessAt = Time.time + 0.1f;
				cachedDiveReady = FootHeightAboveGround() >= 1.2f && CheckHoverPrecheckClearance(Actor.transform.position);
			}
			return cachedDiveReady;
		}
	}

	private CFNanoHands Hands
	{
		get
		{
			if (!Actor)
			{
				return null;
			}
			return Actor.GetComponent<CFNanoHands>();
		}
	}

	private Rigidbody Body
	{
		get
		{
			if (!Actor)
			{
				return null;
			}
			return Actor.GetComponent<Rigidbody>();
		}
	}

	private PlayerMovement Movement
	{
		get
		{
			if (!Actor || !Actor.Player)
			{
				return null;
			}
			return Actor.Player.GetComponent<PlayerMovement>();
		}
	}

	private Camera MainCamera
	{
		get
		{
			if (!Actor || !Actor.Player)
			{
				return null;
			}
			return Actor.Player.GetComponent<WeaponController>()?.MainCamera;
		}
	}

	public static bool IsReworkStage(CFZombieStage stage)
	{
		if (stage == null || string.IsNullOrEmpty(stage.resource))
		{
			return false;
		}
		if (stage.nanoType == 90)
		{
			return false;
		}
		if (!stage.resource.Equals("DemonTerminator", StringComparison.Ordinal) && !stage.resource.Equals("DemonTerminator_Reaper", StringComparison.Ordinal))
		{
			return stage.resource.Equals("DemonTerminator_Festival", StringComparison.Ordinal);
		}
		return true;
	}

	public static bool IsFinalVariant(CFZombieStage stage)
	{
		if (!IsReworkStage(stage))
		{
			return false;
		}
		if (stage.skillId != 95)
		{
			return stage.nanoType == 66;
		}
		return true;
	}

	public static bool IsReaperVariant(CFZombieStage stage)
	{
		return stage?.resource.Equals("DemonTerminator_Reaper", StringComparison.Ordinal) ?? false;
	}

	public bool Supports(int slot)
	{
		if (ActiveForActor)
		{
			if (slot != 0)
			{
				return slot == 1;
			}
			return true;
		}
		return false;
	}

	private void DiveHint(string text)
	{
		if (Actor.IsPlayer && Time.time >= nextDiveHintAt)
		{
			nextDiveHintAt = Time.time + 1.5f;
			Actor.Mode.Notify(text, 1.5f);
		}
	}

	public bool StartSkill(int slot)
	{
		if (!ActiveForActor || Actor.ZombieRuntime == null || !Actor.ZombieRuntime.CanAct)
		{
			return false;
		}
		SyncBoundStage();
		return slot switch
		{
			0 => TryTriggerDiveKey(), 
			1 => TryStartDash(Vector3.zero), 
			_ => false, 
		};
	}

	public bool ConsumeCancelInput()
	{
		if (!ActiveForActor || !Actor.IsPlayer || !IsHovering)
		{
			return false;
		}
		CancelHover(markRequireGround: true);
		return true;
	}

	public int Attack(bool heavy)
	{
		if (!ActiveForActor)
		{
			return -1;
		}
		if (Phase == DivePhase.Hover)
		{
			if (heavy)
			{
				CancelHover(markRequireGround: true);
				return 1;
			}
			if (Time.time >= hoverStartAt + 0.3f && HoverAimValid)
			{
				ConfirmDive();
				return 1;
			}
			return 0;
		}
		if (IsDiveBusy || IsDashing)
		{
			return 0;
		}
		return -1;
	}

	public void BotUse(CFNanoActor target)
	{
		if (!ActiveForActor || !target || !target.Alive || Actor.ZombieRuntime == null || !Actor.ZombieRuntime.CanAct)
		{
			return;
		}
		SyncBoundStage();
		if (IsDiveBusy || IsDashing)
		{
			return;
		}
		float num = Vector3.Distance(Actor.transform.position, target.transform.position);
		if (DashCharges > 0 && num >= 6f && num <= 20f && CFNanoBrain.Visible(Actor, target))
		{
			Vector3 vector = Vector3.ProjectOnPlane(target.transform.position - Actor.transform.position, Vector3.up);
			if (vector.sqrMagnitude > 0.01f)
			{
				TryStartDash(vector.normalized);
			}
			return;
		}
		float num2 = Actor.transform.position.y - target.transform.position.y;
		if (DiveCooldown <= 0f && FootHeightAboveGround() >= 1.2f && Actor.HP > 300f && num2 >= 2.5f && num <= 28f && CFNanoBrain.Visible(Actor, target) && ValidateDiveLanding(target.transform.position, Vector3.up, Actor.transform.position + Vector3.up * 2f, out var landing) && BeginHover(skipAirCheck: false))
		{
			HoverAimValid = true;
			HoverTargetPoint = landing;
			ConfirmDive();
		}
	}

	private bool TryTriggerDiveKey()
	{
		if (Phase == DivePhase.Hover)
		{
			if (Time.time >= hoverStartAt + 0.3f && HoverAimValid)
			{
				ConfirmDive();
				return true;
			}
			return false;
		}
		if (IsDiveBusy || IsDashing)
		{
			return false;
		}
		if (DiveCooldown > 0f || Actor.HP <= 300f)
		{
			return false;
		}
		if (requireGroundBeforeDive)
		{
			return false;
		}
		if (FootHeightAboveGround() < 1.2f)
		{
			DiveHint("Jump first, then press F to dive");
			return false;
		}
		if (!CheckHoverPrecheckClearance(Actor.transform.position))
		{
			DiveHint("Not enough space to use Dive Bomb");
			return false;
		}
		return BeginHover(skipAirCheck: false);
	}

	private bool BeginHover(bool skipAirCheck)
	{
		if (!skipAirCheck && FootHeightAboveGround() < 1.2f)
		{
			return false;
		}
		StopGlide(startCooldown: false);
		Phase = DivePhase.Hover;
		hoverLoop = false;
		hoverStartAt = Time.time;
		hoverEndAt = Time.time + 5f;
		hoverOrigin = Actor.transform.position;
		hoverAnchor = ComputeSafeRiseAnchor(hoverOrigin, 2f);
		HoverAimValid = false;
		LockActorForAerialSkill();
		PlayBodyClipWithFallback("skill01_1", loop: false, "M-jump");
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = true;
		}
		hoverFx = PlayFxWithFallback("3rd_n_demon_terminator_fly", null, Actor.transform.position, 5.5f, repeat: true, Actor.transform);
		EnsureAimRing();
		UpdateHoverAim();
		return true;
	}

	private void ConfirmDive()
	{
		if (Phase == DivePhase.Hover && HoverAimValid)
		{
			DestroyAimRing();
			ClearFx(ref hoverFx);
			Actor.HP = Mathf.Max(1f, Actor.HP - 300f);
			Actor.SyncHealth();
			diveStartPos = Actor.transform.position;
			diveTargetPos = HoverTargetPoint + (Actor.IsPlayer ? (Actor.transform.position - FeetAt(Actor.transform.position)) : Vector3.zero);
			float magnitude = Vector3.ProjectOnPlane(diveTargetPos - diveStartPos, Vector3.up).magnitude;
			diveShortMode = magnitude < 7f;
			Vector3 vector = (diveStartPos + diveTargetPos) * 0.5f;
			vector.y = Mathf.Max(diveStartPos.y, diveTargetPos.y) - 1f;
			diveControlPos = vector;
			float num = Vector3.Distance(diveStartPos, diveTargetPos);
			diveFlightDuration = Mathf.Clamp(num / Mathf.Max(1f, 85f), 0.12f, 4f);
			divePhaseStartAt = Time.time;
			Phase = DivePhase.Launch;
			PlayBodyClipWithFallback(diveShortMode ? "skill01_3_1" : "skill01_3", loop: false, "M-Bigshot_nano");
			diveFx = PlayFxWithFallback("3rd_n_demon_terminator_down", null, Actor.transform.position, 5f, repeat: true, Actor.transform);
		}
	}

	private void CancelHover(bool markRequireGround)
	{
		if (Phase == DivePhase.Hover)
		{
			if (markRequireGround)
			{
				requireGroundBeforeDive = true;
			}
			DestroyAimRing();
			ClearFx(ref hoverFx);
			Phase = DivePhase.Idle;
			RestoreActorAfterAerialSkill();
		}
	}

	private void ExecuteDiveImpact(Vector3 impactPoint)
	{
		ClearFx(ref diveFx);
		DestroyAimRing();
		Vector3 vector = ResolveFinalLandingPosition(impactPoint);
		SetActorPositionImmediate(vector);
		Phase = DivePhase.Impact;
		impactEndAt = Time.time + 0.8f;
		diveReadyAt = Time.time + 10f;
		Actor.ZombieRuntime?.SetCooldown(0, 10f);
		Actor.BlockMelee(0.8f, interrupt: true);
		PlayBodyClipWithFallback("skill01_5", loop: false, "M-Bigshot_nano");
		if ((bool)Hands)
		{
			Hands.PlayNamed("bigshot", "combo_1");
		}
		Vector3 pos = FeetAt(vector) + Vector3.up * 0.1f;
		PlayFxWithFallback("3rd_n_demon_terminator_explosion", null, pos, 2.5f, repeat: false, null);
		if (Actor.IsPlayer)
		{
			PlayFxWithFallback("3rd_n_explosive_nano_exp", null, pos, 2f, repeat: false, null);
		}
		if (Actor.IsPlayer)
		{
			Camera mainCamera = MainCamera;
			if ((bool)mainCamera)
			{
				CFNanoUnityFov obj = GetComponent<CFNanoUnityFov>() ?? base.gameObject.AddComponent<CFNanoUnityFov>();
				fovOwned = true;
				obj.Begin(Actor, mainCamera.fieldOfView + 25f, 1.1f);
			}
		}
		foreach (CFNanoActor actor in Actor.Mode.Actors)
		{
			if (!actor || !actor.Alive || actor.Zombie)
			{
				continue;
			}
			float num = Vector3.Distance(actor.transform.position, vector);
			if (num > Mathf.Max(7.5f, 7f) || Physics.Linecast(vector + Vector3.up * 0.9f, actor.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				continue;
			}
			if (num <= 7.5f)
			{
				if (actor.Role == CFNanoRole.Hero)
				{
					actor.Hurt(2500f, Actor, knife: false, head: false);
				}
				else
				{
					float num2 = Mathf.Clamp01(1f - num / 7.5f * 0.5f);
					float amount = Mathf.Max(1f, 50f * num2);
					actor.Hurt(amount, Actor, knife: false, head: false, null, CFNanoDamageStyle.Normal, infectSoldier: false);
				}
			}
			if (num <= 7f && actor.Alive)
			{
				(actor.GetComponent<CFDemonDiveSlowDebuff>() ?? actor.gameObject.AddComponent<CFDemonDiveSlowDebuff>()).Apply(3f, 0.2f);
			}
		}
	}

	private bool TryStartDash(Vector3 botDirection)
	{
		if (IsDiveBusy || IsDashing)
		{
			return false;
		}
		if (DashCharges <= 0)
		{
			return false;
		}
		StopGlide(startCooldown: false);
		int dashMaxCharges = DashMaxCharges;
		if (DashCharges >= dashMaxCharges)
		{
			dashRechargeAt = Time.time + 4f;
		}
		DashCharges = Mathf.Max(0, DashCharges - 1);
		if (DashCharges == 0)
		{
			Actor.ZombieRuntime?.SetCooldown(1, Mathf.Max(0.05f, dashRechargeAt - Time.time));
		}
		if (IsReaperVariant(Actor.ZombieStage))
		{
			Actor.HP = Mathf.Min(Actor.MaxHP, Actor.HP + Actor.MaxHP * 0.1f);
			Actor.SyncHealth();
		}
		dashDir = ((botDirection.sqrMagnitude > 0.01f) ? botDirection.normalized : ResolveDashDirection8Way());
		IsDashing = true;
		dashEndAt = Time.time + 0.3f;
		LockActorForAerialSkill();
		PlayBodyClipWithFallback("skill00_1", loop: false, "M-run-nano");
		dashWorldFx = PlayFxWithFallback("3rd_n_demon_terminator_dash_attack", null, Actor.transform.position, 0.6f, repeat: true, Actor.transform);
		if (Actor.IsPlayer)
		{
			if ((bool)Hands && (bool)Hands.ViewCamera)
			{
				CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find("pv_n_demon_terminator_speed");
				if (cFHeroFxTimeline != null)
				{
					dashPvFx = new GameObject("CF Demon Rework Dash PV FX");
					dashPvFx.layer = 6;
					dashPvFx.transform.SetParent(Hands.ViewCamera.transform, worldPositionStays: false);
					dashPvFx.transform.localPosition = new Vector3(0f, 0f, 0.2f);
					CFHeroFxPlayback.Play(cFHeroFxTimeline, dashPvFx.transform);
					UnityEngine.Object.Destroy(dashPvFx, 0.70000005f);
				}
			}
			Camera mainCamera = MainCamera;
			if ((bool)mainCamera)
			{
				CFNanoUnityFov obj = GetComponent<CFNanoUnityFov>() ?? base.gameObject.AddComponent<CFNanoUnityFov>();
				fovOwned = true;
				obj.Begin(Actor, mainCamera.fieldOfView + 20f, 0.55f);
			}
		}
		return true;
	}

	private Vector3 ResolveDashDirection8Way()
	{
		Transform obj = (MainCamera ? MainCamera.transform : Actor.transform);
		Vector3 vector = Vector3.ProjectOnPlane(obj.forward, Vector3.up).normalized;
		Vector3 normalized = Vector3.ProjectOnPlane(obj.right, Vector3.up).normalized;
		if (vector.sqrMagnitude < 0.01f)
		{
			vector = Actor.transform.forward;
		}
		if (!Actor.IsPlayer || Keyboard.current == null)
		{
			return vector;
		}
		Keyboard current = Keyboard.current;
		int num = (current.wKey.isPressed ? 1 : 0) - (current.sKey.isPressed ? 1 : 0);
		int num2 = (current.dKey.isPressed ? 1 : 0) - (current.aKey.isPressed ? 1 : 0);
		if (num2 == 0 && num == 0)
		{
			return vector;
		}
		return (vector * num + normalized * num2).normalized;
	}

	private void EndDash()
	{
		if (!IsDashing)
		{
			return;
		}
		IsDashing = false;
		ClearFx(ref dashWorldFx);
		ClearFx(ref dashPvFx);
		if ((bool)Body && Actor.IsPlayer)
		{
			Vector3 linearVelocity = Body.linearVelocity;
			Vector3 vector = Vector3.ProjectOnPlane(linearVelocity, Vector3.up);
			float num = Actor.HumanRunSpeed * Actor.MovementSpeedScale;
			if (vector.magnitude > num)
			{
				vector = vector.normalized * num;
				Body.linearVelocity = new Vector3(vector.x, linearVelocity.y, vector.z);
			}
		}
		if ((bool)Actor.Agent && Actor.Agent.enabled && Actor.Agent.isOnNavMesh)
		{
			Actor.Agent.isStopped = false;
		}
		RestoreActorAfterAerialSkill();
		Actor.Visual?.ResumeZombieLocomotion();
	}

	private void UpdateGlideInput()
	{
		if (!Actor.IsPlayer || !Movement || !Body)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		if (current == null)
		{
			return;
		}
		if (Movement.Grounded)
		{
			if (IsGliding)
			{
				StopGlide(startCooldown: true);
			}
		}
		else if (!current.spaceKey.isPressed)
		{
			glideNeedsRelease = false;
			if (IsGliding)
			{
				StopGlide(startCooldown: true);
			}
		}
		else if (IsDiveBusy || IsDashing)
		{
			if (IsGliding)
			{
				StopGlide(startCooldown: false);
			}
		}
		else if (!IsGliding)
		{
			if (!glideNeedsRelease && GlideCooldown <= 0f && Body.linearVelocity.y < -0.15f && FootHeightAboveGround() >= 1f)
			{
				StartGlide();
			}
		}
		else if (Time.time >= glideEndAt || FootHeightAboveGround() <= 0.8f)
		{
			StopGlide(startCooldown: true);
		}
		else
		{
			UpdateGlideAnimation();
		}
	}

	private void StartGlide()
	{
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = true;
			if (Hands.PlayNamed("skill02"))
			{
				Hands.Native.loop = true;
			}
		}
		IsGliding = true;
		glideReadyAt = Time.time + 1f;
		glideEndAt = Time.time + 5f;
		lastGlideClip = null;
		UpdateGlideAnimation();
	}

	private void StopGlide(bool startCooldown)
	{
		if (IsGliding)
		{
			IsGliding = false;
			lastGlideClip = null;
			if ((bool)Hands)
			{
				Hands.ExternalPoseLocked = false;
			}
			if (startCooldown)
			{
				glideNeedsRelease = true;
			}
			Actor.Visual?.ResumeZombieLocomotion();
		}
	}

	private void UpdateGlideAnimation()
	{
		if (!Actor.Visual || !Body)
		{
			return;
		}
		Vector3 vector = Actor.transform.InverseTransformDirection(Vector3.ProjectOnPlane(Body.linearVelocity, Vector3.up));
		string text = "skill02_Fside";
		if (vector.sqrMagnitude > 0.25f)
		{
			if (Mathf.Abs(vector.x) > Mathf.Abs(vector.z))
			{
				text = ((vector.x > 0f) ? "skill02_Rside" : "skill02_Lside");
			}
			else if (vector.z < 0f)
			{
				text = "skill02_Bside";
			}
		}
		if (text != lastGlideClip)
		{
			lastGlideClip = text;
			PlayBodyClipWithFallback(text, loop: true, "M-jump");
		}
	}

	private void Update()
	{
		if (!Actor)
		{
			Actor = GetComponent<CFNanoActor>();
		}
		if (!Actor || !Actor.Mode || !Actor.Mode.Fighting || !ActiveForActor)
		{
			Cancel(resetCooldowns: true);
			return;
		}
		SyncBoundStage();
		if (PauseMenu.isPaused)
		{
			return;
		}
		int dashMaxCharges = DashMaxCharges;
		if (DashCharges < dashMaxCharges && Time.time >= dashRechargeAt)
		{
			DashCharges++;
			if (DashCharges < dashMaxCharges)
			{
				dashRechargeAt = Time.time + 4f;
			}
			Actor.ZombieRuntime?.SetCooldown(1, 0f);
		}
		if (requireGroundBeforeDive && (((bool)Movement && Movement.Grounded) || FootHeightAboveGround() <= 0.8f))
		{
			requireGroundBeforeDive = false;
		}
		if (Time.time < Actor.FrozenUntil)
		{
			if (IsDiveBusy || IsDashing || IsGliding)
			{
				Cancel();
			}
			return;
		}
		if (Phase == DivePhase.Hover)
		{
			if (Actor.IsPlayer && Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
			{
				CancelHover(markRequireGround: true);
				return;
			}
			if (Time.time >= hoverEndAt)
			{
				CancelHover(markRequireGround: true);
				return;
			}
			if (!hoverLoop && Time.time - hoverStartAt >= 0.3f)
			{
				hoverLoop = true;
				PlayBodyClipWithFallback("skill01_2", loop: true, "M-jump");
			}
			UpdateHoverAim();
		}
		else if (Phase == DivePhase.Launch)
		{
			if (Time.time - divePhaseStartAt >= 0.3f)
			{
				Phase = DivePhase.Dive;
				divePhaseStartAt = Time.time;
				PlayBodyClipWithFallback(diveShortMode ? "skill01_4_1" : "skill01_4", loop: true, "M-jump");
			}
		}
		else if (Phase == DivePhase.Impact && Time.time >= impactEndAt)
		{
			Phase = DivePhase.Idle;
			RestoreActorAfterAerialSkill();
		}
		if (IsDashing && Time.time >= dashEndAt)
		{
			EndDash();
		}
		UpdateGlideInput();
	}

	private void FixedUpdate()
	{
		if (!ActiveForActor || PauseMenu.isPaused || !Actor.Mode.Fighting)
		{
			return;
		}
		if (IsDiveBusy || IsDashing)
		{
			GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.2f);
		}
		if (Phase == DivePhase.Hover)
		{
			float t = Mathf.Clamp01((Time.time - hoverStartAt) / Mathf.Max(0.01f, 0.3f));
			Vector3 actorPositionImmediate = Vector3.Lerp(hoverOrigin, hoverAnchor, t);
			SetActorPositionImmediate(actorPositionImmediate);
		}
		else if (Phase == DivePhase.Launch)
		{
			SetActorPositionImmediate(diveStartPos);
		}
		else if (Phase == DivePhase.Dive)
		{
			float num = Time.time - divePhaseStartAt;
			float num2 = Mathf.Clamp01(num / Mathf.Max(0.05f, diveFlightDuration));
			Vector3 vector = EvaluateQuadraticBezier(diveStartPos, diveControlPos, diveTargetPos, num2);
			Vector3 position = Actor.transform.position;
			Vector3 vector2 = vector - position;
			float magnitude = vector2.magnitude;
			if (magnitude > 0.001f && SweepCapsule(position, vector2.normalized, magnitude, out var hit))
			{
				ExecuteDiveImpact(hit.point + hit.normal * 0.35f);
				return;
			}
			SetActorPositionImmediate(vector);
			if (num2 >= 1f || num >= 4f)
			{
				ExecuteDiveImpact(diveTargetPos);
			}
		}
		else if (IsDashing)
		{
			float num3 = 25f * Time.fixedDeltaTime;
			Vector3 position2 = Actor.transform.position;
			if (SweepCapsule(position2, dashDir, num3, out var _))
			{
				EndDash();
				return;
			}
			Vector3 vector3 = position2 + dashDir * num3;
			if ((bool)Body && Actor.IsPlayer)
			{
				Body.MovePosition(vector3);
				Body.linearVelocity = Vector3.zero;
			}
			else
			{
				SetActorPositionImmediate(vector3);
			}
		}
		else if (IsGliding && (bool)Body && Actor.IsPlayer)
		{
			Vector3 linearVelocity = Body.linearVelocity;
			if (linearVelocity.y < -4.5f)
			{
				linearVelocity.y = -4.5f;
			}
			Vector3 current = new Vector3(linearVelocity.x, 0f, linearVelocity.z);
			Vector3 vector4 = ResolveGlideWishDirection();
			current = ((!(vector4.sqrMagnitude > 0.01f)) ? Vector3.MoveTowards(current, Vector3.zero, 7f * Time.fixedDeltaTime) : Vector3.MoveTowards(current, vector4 * GlideHorizontalMaxSpeed, 18f * Time.fixedDeltaTime));
			if (current.magnitude > GlideHorizontalMaxSpeed)
			{
				current = current.normalized * GlideHorizontalMaxSpeed;
			}
			Body.linearVelocity = new Vector3(current.x, linearVelocity.y, current.z);
		}
	}

	private void UpdateHoverAim()
	{
		if (!Actor.IsPlayer || !MainCamera)
		{
			return;
		}
		Transform transform = MainCamera.transform;
		bool flag = false;
		Vector3 vector = Actor.transform.position;
		if (Physics.Raycast(transform.position, transform.forward, out var hitInfo, 70f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			vector = hitInfo.point;
			if (ValidateDiveLanding(hitInfo.point, hitInfo.normal, Actor.transform.position, out var landing))
			{
				flag = true;
				vector = landing;
			}
		}
		HoverAimValid = flag;
		HoverTargetPoint = vector;
		if ((bool)aimRing)
		{
			aimRing.SetActive(Vector3.Distance(vector, Actor.transform.position) > 0.01f);
			if ((bool)validAimFx)
			{
				validAimFx.SetActive(flag);
			}
			if ((bool)invalidAimFx)
			{
				invalidAimFx.SetActive(!flag);
			}
			aimRing.transform.position = vector + Vector3.up * 0.06f;
			if ((bool)aimRingMaterial)
			{
				aimRingMaterial.color = new Color(1f, 0.22f, 0.12f, 0.55f);
			}
		}
	}

	private bool ValidateDiveLanding(Vector3 rawPoint, Vector3 surfaceNormal, Vector3 fromPos, out Vector3 landing)
	{
		landing = rawPoint;
		float num = Mathf.Cos(0.87266463f);
		if (surfaceNormal.y < num)
		{
			return false;
		}
		if (fromPos.y - rawPoint.y > 25f)
		{
			return false;
		}
		if (!Physics.Raycast(rawPoint + Vector3.up * 0.25f, Vector3.down, out var hitInfo, 0.85f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		if (hitInfo.normal.y < num)
		{
			return false;
		}
		Vector3 vector = hitInfo.point;
		if (!IsStandingVolumeClear(vector))
		{
			Vector3 vector2 = vector + Vector3.up * 0.66f;
			if (!IsStandingVolumeClear(vector2))
			{
				return false;
			}
			vector = vector2;
		}
		Vector3 vector3 = fromPos + Vector3.up * 0.6f;
		Vector3 vector4 = vector + Vector3.up * 0.6f - vector3;
		float magnitude = vector4.magnitude;
		if (magnitude > 0.5f && Physics.SphereCast(vector3, 0.25f, vector4 / magnitude, out var hitInfo2, magnitude - 0.35f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && Vector3.Distance(hitInfo2.point, vector) > 1.2f)
		{
			return false;
		}
		landing = vector;
		return true;
	}

	private bool CheckHoverPrecheckClearance(Vector3 pos)
	{
		GetActorCapsule(out var radius, out var height);
		float num = radius * 1.2f;
		Vector3 vector = FeetAt(pos);
		Vector3 start = vector + Vector3.up * num;
		Vector3 end = vector + Vector3.up * Mathf.Max(num + 0.1f, height - num);
		return !Physics.CheckCapsule(start, end, num * 0.85f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
	}

	private Vector3 ComputeSafeRiseAnchor(Vector3 start, float rise)
	{
		GetActorCapsule(out var radius, out var height);
		Vector3 vector = FeetAt(start);
		Vector3 point = vector + Vector3.up * radius;
		Vector3 point2 = vector + Vector3.up * Mathf.Max(radius + 0.1f, height - radius);
		if (Physics.CapsuleCast(point, point2, radius * 0.9f, Vector3.up, out var hitInfo, rise, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return start + Vector3.up * Mathf.Max(0f, hitInfo.distance - 0.1f);
		}
		return start + Vector3.up * rise;
	}

	private bool IsStandingVolumeClear(Vector3 groundPoint)
	{
		GetActorCapsule(out var radius, out var height);
		float num = radius * 0.7f;
		Vector3 start = groundPoint + Vector3.up * (num + 0.08f);
		Vector3 end = groundPoint + Vector3.up * Mathf.Max(num + 0.15f, height - num);
		return !Physics.CheckCapsule(start, end, num, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
	}

	private bool SweepCapsule(Vector3 pos, Vector3 dir, float dist, out RaycastHit hit)
	{
		GetActorCapsule(out var radius, out var height);
		Vector3 vector = FeetAt(pos);
		Vector3 point = vector + Vector3.up * (radius + 0.03f);
		Vector3 point2 = vector + Vector3.up * Mathf.Max(radius + 0.03f, height - radius);
		return Physics.CapsuleCast(point, point2, radius * 0.9f, dir, out hit, dist, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
	}

	private Vector3 FeetAt(Vector3 position)
	{
		CapsuleCollider component = Actor.GetComponent<CapsuleCollider>();
		return position + (component ? (Vector3.up * (component.bounds.min.y - Actor.transform.position.y)) : Vector3.zero);
	}

	private float FootHeightAboveGround()
	{
		Vector3 position = Actor.transform.position;
		CapsuleCollider component = Actor.GetComponent<CapsuleCollider>();
		if ((bool)component)
		{
			position.y = component.bounds.min.y;
		}
		if (Physics.Raycast(position + Vector3.up * 0.15f, Vector3.down, out var hitInfo, 100f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return Mathf.Max(0f, position.y - hitInfo.point.y);
		}
		return 100f;
	}

	private void GetActorCapsule(out float radius, out float height)
	{
		CapsuleCollider component = Actor.GetComponent<CapsuleCollider>();
		if ((bool)Actor.Agent)
		{
			radius = Actor.Agent.radius;
			height = Actor.Agent.height;
		}
		else if ((bool)component)
		{
			float num = Mathf.Max(Actor.transform.lossyScale.x, Actor.transform.lossyScale.z);
			radius = component.radius * num;
			height = component.height * Actor.transform.lossyScale.y;
		}
		else
		{
			radius = 0.35f;
			height = 2f;
		}
	}

	private Vector3 ResolveFinalLandingPosition(Vector3 point)
	{
		if (Physics.Raycast(point + Vector3.up * 1.2f, Vector3.down, out var hitInfo, 3f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			point = hitInfo.point;
		}
		if (Actor.IsPlayer)
		{
			CapsuleCollider component = Actor.GetComponent<CapsuleCollider>();
			float num = (component ? (Actor.transform.position.y - component.bounds.min.y) : 1.05f);
			return point + Vector3.up * (num + 0.05f);
		}
		if ((bool)Actor.Agent && NavMesh.SamplePosition(point, out var hit, 2f, -1))
		{
			return hit.position;
		}
		return point;
	}

	private Vector3 ResolveGlideWishDirection()
	{
		if (!MainCamera || Keyboard.current == null)
		{
			return Vector3.zero;
		}
		Keyboard current = Keyboard.current;
		int num = (current.wKey.isPressed ? 1 : 0) - (current.sKey.isPressed ? 1 : 0);
		int num2 = (current.dKey.isPressed ? 1 : 0) - (current.aKey.isPressed ? 1 : 0);
		if (num2 == 0 && num == 0)
		{
			return Vector3.zero;
		}
		Vector3 normalized = Vector3.ProjectOnPlane(MainCamera.transform.forward, Vector3.up).normalized;
		Vector3 normalized2 = Vector3.ProjectOnPlane(MainCamera.transform.right, Vector3.up).normalized;
		return (normalized * num + normalized2 * num2).normalized;
	}

	private static Vector3 EvaluateQuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
	{
		float num = 1f - t;
		return num * num * a + 2f * num * t * b + t * t * c;
	}

	private void LockActorForAerialSkill()
	{
		if (Actor.IsPlayer && !controlOwned)
		{
			PlayerControl component = Actor.GetComponent<PlayerControl>();
			if ((bool)component)
			{
				previousMovementControl = component.IsMovementControllable;
				component.LoseMovementControl();
				controlOwned = true;
			}
		}
		GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.2f);
		if ((bool)Body && Actor.IsPlayer && !gravityOverridden)
		{
			savedUseGravity = Body.useGravity;
			gravityOverridden = true;
			Body.useGravity = false;
			Body.linearVelocity = Vector3.zero;
		}
		if ((bool)Actor.Agent && Actor.Agent.enabled)
		{
			Actor.Agent.enabled = false;
			agentDisabledForSkill = true;
		}
	}

	private void RestoreActorAfterAerialSkill()
	{
		if (controlOwned && (bool)Actor)
		{
			PlayerControl component = Actor.GetComponent<PlayerControl>();
			if ((bool)component && previousMovementControl && Actor.Alive)
			{
				component.GrantMovementControl();
			}
			controlOwned = false;
		}
		if ((bool)Body && gravityOverridden)
		{
			Body.useGravity = savedUseGravity;
			gravityOverridden = false;
		}
		if (agentDisabledForSkill && (bool)Actor && (bool)Actor.Agent)
		{
			agentDisabledForSkill = false;
			Actor.Agent.enabled = true;
			if (NavMesh.SamplePosition(Actor.transform.position, out var hit, 0.8f, -1))
			{
				Actor.Agent.Warp(hit.position);
			}
			if (Actor.Agent.isOnNavMesh)
			{
				Actor.Agent.isStopped = false;
			}
		}
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = false;
		}
		Actor?.Visual?.ResumeZombieLocomotion();
	}

	private void SetActorPositionImmediate(Vector3 pos)
	{
		if ((bool)Body && Actor.IsPlayer)
		{
			Body.linearVelocity = Vector3.zero;
			Body.position = pos;
		}
		Actor.transform.position = pos;
	}

	private void PlayBodyClipWithFallback(string cfqqClip, bool loop, string fallbackClip)
	{
		if ((bool)Actor && (bool)Actor.Visual && !Actor.Visual.PlayZombieClip(cfqqClip, loop) && !string.IsNullOrEmpty(fallbackClip))
		{
			Actor.Visual.PlayHeroClip(fallbackClip, loop);
		}
	}

	private GameObject PlayFxWithFallback(string primary, string fallback, Vector3 pos, float lifetime, bool repeat, Transform follow)
	{
		if (CFZombieWorldFx.Find(primary) != null)
		{
			return CFZombieWorldFx.Play(Actor, primary, pos, lifetime, repeat, follow);
		}
		if (!string.IsNullOrEmpty(fallback) && CFZombieWorldFx.Find(fallback) != null)
		{
			return CFZombieWorldFx.Play(Actor, fallback, pos, lifetime, repeat, follow);
		}
		return null;
	}

	private void EnsureAimRing()
	{
		if (!aimRing && Actor.IsPlayer)
		{
			aimRing = new GameObject("CFQQ Demon native ground target");
			aimRing.transform.SetParent(Actor.Mode.transform, worldPositionStays: false);
			validAimFx = CFZombieWorldFx.Play(Actor, "3rd_n_target_available", Vector3.zero, 5.5f, repeat: true, aimRing.transform);
			invalidAimFx = CFZombieWorldFx.Play(Actor, "3rd_n_target_unavailable", Vector3.zero, 5.5f, repeat: true, aimRing.transform);
		}
	}

	private void DestroyAimRing()
	{
		if ((bool)aimRing)
		{
			UnityEngine.Object.Destroy(aimRing);
		}
		aimRing = null;
		validAimFx = (invalidAimFx = null);
		aimRingRenderer = null;
		if ((bool)aimRingMaterial)
		{
			UnityEngine.Object.Destroy(aimRingMaterial);
		}
		aimRingMaterial = null;
	}

	private static void ClearFx(ref GameObject fx)
	{
		if ((bool)fx)
		{
			UnityEngine.Object.Destroy(fx);
		}
		fx = null;
	}

	private void SyncBoundStage()
	{
		int num = (((bool)Actor && Actor.ZombieStage != null) ? Actor.ZombieStage.nanoType : (-1));
		if (num != boundNanoType)
		{
			Cancel(resetCooldowns: true);
			boundNanoType = num;
			DashCharges = DashMaxCharges;
			diveReadyAt = 0f;
			dashRechargeAt = 0f;
			glideReadyAt = 0f;
			requireGroundBeforeDive = false;
		}
	}

	public void Cancel(bool resetCooldowns = false)
	{
		DestroyAimRing();
		ClearFx(ref hoverFx);
		ClearFx(ref diveFx);
		ClearFx(ref dashWorldFx);
		ClearFx(ref dashPvFx);
		bool num = Phase != DivePhase.Idle || gravityOverridden || agentDisabledForSkill || controlOwned;
		Phase = DivePhase.Idle;
		HoverAimValid = false;
		if (IsDashing)
		{
			IsDashing = false;
			if ((bool)Actor && (bool)Actor.Agent && Actor.Agent.enabled && Actor.Agent.isOnNavMesh)
			{
				Actor.Agent.isStopped = false;
			}
		}
		if (IsGliding)
		{
			IsGliding = false;
			lastGlideClip = null;
			if ((bool)Hands)
			{
				Hands.ExternalPoseLocked = false;
			}
		}
		if (num)
		{
			RestoreActorAfterAerialSkill();
		}
		if (fovOwned)
		{
			GetComponent<CFNanoUnityFov>()?.Restore();
			fovOwned = false;
		}
		if (resetCooldowns)
		{
			boundNanoType = -1;
			DashCharges = DashMaxCharges;
			diveReadyAt = 0f;
			dashRechargeAt = 0f;
			glideReadyAt = 0f;
			requireGroundBeforeDive = false;
			glideNeedsRelease = false;
		}
	}

	private void OnDisable()
	{
		Cancel(resetCooldowns: true);
	}

	private void OnDestroy()
	{
		Cancel(resetCooldowns: true);
	}
}
