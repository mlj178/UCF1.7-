using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

[RequireComponent(typeof(CharacterController))]
public class MonkeyKingHeroPawn : MonoBehaviour
{
	[Header("Configuration (Auto-created at runtime if null)")]
	public MonkeyKingConfigSO Config;

	[Header("Camera & View Setup")]
	public Camera WorldCamera;

	public Transform CameraPivot;

	public MonkeyKingViewMode ViewMode;

	[Header("Hero Health & Runtime State")]
	public ulong PlayerID = 10001uL;

	public float MaxHealth = 7000f;

	public float CurrentHealth = 7000f;

	private CharacterController _cc;

	private ZombieSkill_JingGuBang _jingGuBangSkill;

	private MonkeyKingRigFactory.BuiltRigRefs _rig;

	private MonkeyKingVFXController _vfx;

	private MonkeyKingSoundController _sound;

	private WeaponImpactJinGuBang _impact;

	private JinGuBangWeaponController _weapon;

	private IMonkeyKingNetSync _netSync;

	private bool _isMonkeyJump;

	private bool _isMonkeyJumpAndBioTransport;

	private bool _inSlideVolume;

	private bool _inFanFlyVolume;

	private bool _hasSpeedBuff;

	private bool _isDead;

	private bool _wasGroundedLastFrame = true;

	private MonkeyKingPhysicsState _physicsState = MonkeyKingPhysicsState.Walking;

	private Vector2 _localMoveInput;

	private Vector3 _planarVelocity;

	private float _verticalVelocity;

	private float _aimPitchDegrees;

	private float _skillEndTime;

	private float _skillReadyTime;

	private float _targetCameraFov;

	private Coroutine _weakNetTimerRoutine;

	private Coroutine _skillDurationRoutine;

	private Coroutine _hideCorpseRoutine;

	public bool IsAlive
	{
		get
		{
			if (!_isDead)
			{
				return CurrentHealth > 0f;
			}
			return false;
		}
	}

	public bool IsFirstPersonLikeView
	{
		get
		{
			if (ViewMode != MonkeyKingViewMode.FirstPerson)
			{
				return ViewMode == MonkeyKingViewMode.SpectatorFirstPerson;
			}
			return true;
		}
	}

	public MonkeyKingPhysicsState PhysicsState => _physicsState;

	public float VerticalVelocity => _verticalVelocity;

	public float AimPitchDegrees => _aimPitchDegrees;

	public float SkillCooldownRemaining => Mathf.Max(0f, _skillReadyTime - Time.time);

	public float SkillActiveRemaining
	{
		get
		{
			if (_jingGuBangSkill == null || !_jingGuBangSkill.IsActive)
			{
				return 0f;
			}
			return Mathf.Max(0f, _skillEndTime - Time.time);
		}
	}

	public bool HasSpeedBuff => _hasSpeedBuff;

	public Transform AimTransform
	{
		get
		{
			if (!(CameraPivot != null))
			{
				return base.transform;
			}
			return CameraPivot;
		}
	}

	public MonkeyKingVFXController VFXController => _vfx;

	public MonkeyKingSoundController SoundController => _sound;

	public JinGuBangWeaponController WeaponController => _weapon;

	public MonkeyKingRigFactory.BuiltRigRefs RigRefs => _rig;

	public bool IsMonkeyJump
	{
		get
		{
			return _isMonkeyJump;
		}
		set
		{
			if (_isMonkeyJump == value)
			{
				return;
			}
			_isMonkeyJump = value;
			if (value)
			{
				_physicsState = MonkeyKingPhysicsState.MonkeyJump;
				_verticalVelocity = Config.MonkeyJumpInitSpeed;
				_wasGroundedLastFrame = false;
				if (_weapon != null)
				{
					_weapon.PlaySkillStateAnim("SkillStart");
				}
				if (_sound != null)
				{
					_sound.PlaySkillAudio(IsFirstPersonLikeView);
				}
			}
			else
			{
				_physicsState = ((_cc != null && _cc.isGrounded) ? MonkeyKingPhysicsState.Walking : MonkeyKingPhysicsState.Falling);
			}
		}
	}

	public event Action<HudSkillEventData> OnHudSkillEvent;

	public event Action<int, float> OnMonkeyRepulseHudFeedback;

	private void Awake()
	{
		_cc = GetComponent<CharacterController>();
		if (Config == null)
		{
			Config = Resources.Load<MonkeyKingConfigSO>("MonkeyKingConfig");
		}
		if (Config == null)
		{
			Config = ScriptableObject.CreateInstance<MonkeyKingConfigSO>();
		}
		EnsureCameraPivot();
		_netSync = GetComponent<IMonkeyKingNetSync>();
		_jingGuBangSkill = new ZombieSkill_JingGuBang(this);
		_rig = MonkeyKingRigFactory.BuildOrBindRig(this, Config, CameraPivot);
		_vfx = GetOrAddComponent<MonkeyKingVFXController>();
		_sound = GetOrAddComponent<MonkeyKingSoundController>();
		_impact = GetOrAddComponent<WeaponImpactJinGuBang>();
		_weapon = GetOrAddComponent<JinGuBangWeaponController>();
		_vfx.Initialize(this, Config, _rig);
		_sound.Initialize(this, Config);
		_impact.Initialize(Config);
		_weapon.Initialize(this, Config, _rig, _vfx, _sound, _impact);
		_targetCameraFov = Config.DefaultWorldFov;
		if (WorldCamera != null)
		{
			WorldCamera.fieldOfView = _targetCameraFov;
		}
	}

	private void Start()
	{
		SetViewMode(ViewMode, forceRefresh: true);
		_sound.PlayHeroBornAudio(IsFirstPersonLikeView);
	}

	private void Update()
	{
		if (IsAlive)
		{
			if (_isMonkeyJump && (_inSlideVolume || _inFanFlyVolume))
			{
				StopSkill();
			}
			TickMovementAndPhysics(Time.deltaTime);
			UpdateLocomotionAnimators(Time.deltaTime);
			TickCameraFov(Time.deltaTime);
		}
	}

	private void LateUpdate()
	{
		if (IsAlive && !IsFirstPersonLikeView)
		{
			SimulatedUpdateAimRotation();
		}
	}

	public void SetMoveInput(Vector2 moveInput, bool sprint)
	{
		if (!IsAlive)
		{
			_localMoveInput = Vector2.zero;
			_planarVelocity = Vector3.zero;
			return;
		}
		Vector2 vector = (_localMoveInput = Vector2.ClampMagnitude(moveInput, 1f));
		float num = Config.MoveSpeed * ((sprint || _hasSpeedBuff) ? Config.SprintMultiplier : 1f);
		if (_isMonkeyJump)
		{
			num *= 1.18f;
		}
		Vector3 vector2 = base.transform.right * vector.x + base.transform.forward * vector.y;
		_planarVelocity = vector2 * num;
	}

	public void AddLookInput(float yawDeltaDegrees, float pitchDeltaDegrees)
	{
		if (IsAlive)
		{
			base.transform.Rotate(0f, yawDeltaDegrees, 0f, Space.Self);
			_aimPitchDegrees = Mathf.Clamp(_aimPitchDegrees - pitchDeltaDegrees, -89f, 89f);
			if (WorldCamera != null)
			{
				WorldCamera.nearClipPlane = (IsFirstPersonLikeView ? 0.14f : 0.05f);
			}
			UpdateCameraTransformForViewMode();
		}
	}

	public bool TryNormalJump()
	{
		if (!IsAlive || _isMonkeyJump || !_cc.isGrounded)
		{
			return false;
		}
		_verticalVelocity = Config.NormalJumpSpeed;
		_physicsState = MonkeyKingPhysicsState.Falling;
		_wasGroundedLastFrame = false;
		Play3PStateIfReady("JumpUp", 0.06f);
		return true;
	}

	public void AddExternalImpulse(Vector3 deltaVelocity)
	{
		_verticalVelocity += deltaVelocity.y;
		_planarVelocity += new Vector3(deltaVelocity.x, 0f, deltaVelocity.z);
	}

	private void TickMovementAndPhysics(float dt)
	{
		MonkeyKingPhysicsState physicsState = _physicsState;
		bool isGrounded = _cc.isGrounded;
		float num = (_isMonkeyJump ? Config.MonkeyJumpGravity : Config.NormalGravity);
		if (isGrounded && _verticalVelocity < 0f && !_isMonkeyJump)
		{
			_verticalVelocity = -2f;
			_physicsState = MonkeyKingPhysicsState.Walking;
		}
		else
		{
			_verticalVelocity += num * dt;
			if (!_isMonkeyJump && !isGrounded)
			{
				_physicsState = MonkeyKingPhysicsState.Falling;
			}
		}
		Vector3 motion = (_planarVelocity + Vector3.up * _verticalVelocity) * dt;
		CollisionFlags collisionFlags = _cc.Move(motion);
		bool flag = _cc.isGrounded || (collisionFlags & CollisionFlags.Below) != 0;
		if (_isMonkeyJump && flag && _verticalVelocity <= 0.1f && !_wasGroundedLastFrame)
		{
			OnPhysicsStateChanged(physicsState, MonkeyKingPhysicsState.Walking);
		}
		else if (physicsState != _physicsState)
		{
			OnPhysicsStateChanged(physicsState, _physicsState);
		}
		_wasGroundedLastFrame = flag;
	}

	private void OnPhysicsStateChanged(MonkeyKingPhysicsState preState, MonkeyKingPhysicsState curState)
	{
		if (_isMonkeyJump && (curState == MonkeyKingPhysicsState.Walking || curState == MonkeyKingPhysicsState.ClimbOrCustom))
		{
			if (_isMonkeyJumpAndBioTransport)
			{
				_isMonkeyJumpAndBioTransport = false;
			}
			else
			{
				StopSkill(playSlamOnGround: true);
			}
		}
	}

	public bool DisAbleTimeTravel()
	{
		if (!IsAlive || _inSlideVolume || _inFanFlyVolume)
		{
			return true;
		}
		if (_physicsState == MonkeyKingPhysicsState.Walking || _physicsState == MonkeyKingPhysicsState.Falling || _physicsState == MonkeyKingPhysicsState.ClimbOrCustom)
		{
			return false;
		}
		return true;
	}

	public bool OnRequestCastSkill()
	{
		if (DisAbleTimeTravel())
		{
			return false;
		}
		if (_jingGuBangSkill.IsActive || Time.time < _skillReadyTime)
		{
			return false;
		}
		if (_netSync != null)
		{
			_netSync.SendRequestCastSkill(10022, base.transform.position);
		}
		StartSkill();
		StartProtectSkill_WeakNet_Timer();
		return true;
	}

	public void StartSkill()
	{
		_skillEndTime = Time.time + Config.SkillActiveDuration;
		_skillReadyTime = Time.time + Config.SkillCooldown;
		_weapon.LockFire = true;
		_vfx.RefreshBuff2Effect3p(active: true);
		if (IsFirstPersonLikeView)
		{
			_vfx.PlayBuff2Effect1P();
		}
		_jingGuBangSkill.StartSkill(IsFirstPersonLikeView);
		if (_skillDurationRoutine != null)
		{
			StopCoroutine(_skillDurationRoutine);
		}
		_skillDurationRoutine = StartCoroutine(SkillSafetyTimeoutRoutine(Config.SkillActiveDuration));
		BroadcastHudSkillEvent(isActive: true);
	}

	public void StopSkill(bool playSlamOnGround = false)
	{
		if (_skillDurationRoutine != null)
		{
			StopCoroutine(_skillDurationRoutine);
			_skillDurationRoutine = null;
		}
		if (_weakNetTimerRoutine != null)
		{
			StopCoroutine(_weakNetTimerRoutine);
			_weakNetTimerRoutine = null;
		}
		_jingGuBangSkill.StopSkill(IsFirstPersonLikeView);
		IsMonkeyJump = false;
		_isMonkeyJumpAndBioTransport = false;
		_weapon.LockFire = false;
		_vfx.RefreshBuff2Effect3p(active: false);
		_vfx.StopBuff2Effect1P();
		if (playSlamOnGround)
		{
			_weapon.PlaySkillStateAnim("SkillEnd");
			Vector3 position = base.transform.position;
			if (IsFirstPersonLikeView)
			{
				_vfx.PlaySkillEffect1p(position);
			}
			else
			{
				_vfx.PlaySkillEffect3p(position);
			}
			PerformMonkeyJumpLandingSlam(position);
		}
		BroadcastHudSkillEvent(isActive: false);
	}

	private void OnMonkeyJumpLanded()
	{
		if (_isMonkeyJumpAndBioTransport)
		{
			_isMonkeyJumpAndBioTransport = false;
		}
		else
		{
			StopSkill(playSlamOnGround: true);
		}
	}

	private IEnumerator SkillSafetyTimeoutRoutine(float maxDuration)
	{
		yield return new WaitForSeconds(maxDuration);
		_skillDurationRoutine = null;
		if (_jingGuBangSkill.IsActive || _isMonkeyJump)
		{
			StopSkill();
		}
	}

	public void StartProtectSkill_WeakNet_Timer()
	{
		if (_weakNetTimerRoutine != null)
		{
			StopCoroutine(_weakNetTimerRoutine);
		}
		_weakNetTimerRoutine = StartCoroutine(WeakNetTimerRoutine(Config.WeakNetProtectTimeout));
	}

	private IEnumerator WeakNetTimerRoutine(float delay)
	{
		yield return new WaitForSeconds(delay);
		_weakNetTimerRoutine = null;
		ProtectSkill_WeakNet();
	}

	public void ProtectSkill_WeakNet()
	{
		if (_isMonkeyJump && _netSync != null && !_netSync.IsSkillActiveInServer(10022))
		{
			IsMonkeyJump = false;
			_jingGuBangSkill.StopSkill(IsFirstPersonLikeView);
			_weapon.LockFire = false;
			_weapon.PlaySkillStateAnim("SkillEnd");
			_vfx.RefreshBuff2Effect3p(active: false);
			_vfx.StopBuff2Effect1P();
			_skillReadyTime = Time.time;
			BroadcastHudSkillEvent(isActive: false);
		}
	}

	public void EnterBioTransportVolume(Vector3 targetPosition, Quaternion targetRotation)
	{
		if (_isMonkeyJump)
		{
			_isMonkeyJumpAndBioTransport = true;
		}
		bool flag = _cc.enabled;
		_cc.enabled = false;
		base.transform.SetPositionAndRotation(targetPosition, Quaternion.Euler(0f, targetRotation.eulerAngles.y, 0f));
		_cc.enabled = flag;
	}

	public void SetInSlideVolume(bool inside)
	{
		_inSlideVolume = inside;
	}

	public void SetInFanFlyVolume(bool inside)
	{
		_inFanFlyVolume = inside;
	}

	private void PerformMonkeyJumpLandingSlam(Vector3 center)
	{
		float slamRepulseRadius = Config.SlamRepulseRadius;
		Collider[] array = Physics.OverlapSphere(center, slamRepulseRadius, -1, QueryTriggerInteraction.Ignore);
		int num = 0;
		HashSet<IMonkeyKingDamageable> hashSet = new HashSet<IMonkeyKingDamageable>();
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].transform.IsChildOf(base.transform))
			{
				continue;
			}
			IMonkeyKingDamageable componentInParent = array[i].GetComponentInParent<IMonkeyKingDamageable>();
			if (componentInParent != null && componentInParent.IsAlive && hashSet.Add(componentInParent))
			{
				float num2 = Vector3.Distance(center, componentInParent.TargetTransform.position);
				float t = Mathf.Clamp01((slamRepulseRadius - num2) / slamRepulseRadius);
				float damage = Config.SlamMaxDamage * Mathf.Lerp(Config.SlamMinDamageRatio, 1f, t);
				componentInParent.ApplyMonkeyJumpRepulse(center, slamRepulseRadius, Config.SlamRepulseDuration, Config.SlamRepulsePeakSpeed);
				if (componentInParent.ApplyDamage(damage, componentInParent.TargetTransform.position, (componentInParent.TargetTransform.position - center).normalized, this) && _sound != null)
				{
					_sound.PlayKillNemesisAudio(componentInParent.IsWhiteBoneDemon);
				}
				num++;
			}
		}
		if (_impact != null)
		{
			_impact.SpawnSurfaceImpact(center, Vector3.up, null, null, isHeavy: true);
		}
		if (num > 0)
		{
			this.OnMonkeyRepulseHudFeedback?.Invoke(num, Config.RepulseHudBadgeDuration);
		}
	}

	private void SimulatedUpdateAimRotation()
	{
		float num = Mathf.Clamp(_aimPitchDegrees, -89f, 89f);
		if (!(Mathf.Abs(num) < 0.01f))
		{
			Vector3 right = base.transform.right;
			if (_rig.SpineBase3P != null)
			{
				_rig.SpineBase3P.Rotate(right, num * (Config.TorsoPitchFactor * 0.35f), Space.World);
			}
			if (_rig.Spine1_3P != null)
			{
				_rig.Spine1_3P.Rotate(right, num * Config.Spine1PitchFactor, Space.World);
			}
			if (_rig.Spine2_3P != null)
			{
				_rig.Spine2_3P.Rotate(right, num * Config.Spine2PitchFactor, Space.World);
			}
		}
	}

	private void UpdateLocomotionAnimators(float dt)
	{
		bool value = _cc != null && _cc.isGrounded && !_isMonkeyJump;
		float magnitude = _localMoveInput.magnitude;
		if (_rig.Animator3P != null && _rig.Animator3P.runtimeAnimatorController != null && _rig.Animator3P.gameObject.activeInHierarchy)
		{
			_rig.Animator3P.SetFloat("MoveX", _localMoveInput.x, 0.08f, dt);
			_rig.Animator3P.SetFloat("MoveY", _localMoveInput.y, 0.08f, dt);
			_rig.Animator3P.SetFloat("MoveSpeed", magnitude, 0.08f, dt);
			_rig.Animator3P.SetBool("IsGrounded", value);
			if (_rig.Animator3P.layerCount > 1 && _rig.Animator3P.GetLayerWeight(1) > 0.001f && !_rig.Animator3P.IsInTransition(1) && _rig.Animator3P.GetCurrentAnimatorStateInfo(1).IsName("Empty"))
			{
				_rig.Animator3P.SetLayerWeight(1, 0f);
			}
		}
		if (_rig.Animator1P != null && _rig.Animator1P.runtimeAnimatorController != null && _rig.Animator1P.gameObject.activeInHierarchy)
		{
			_rig.Animator1P.SetFloat("MoveSpeed", magnitude, 0.08f, dt);
		}
	}

	private void Play3PStateIfReady(string stateName, float fade = 0.08f)
	{
		if ((_isMonkeyJump && stateName == "JumpUp") || !(_rig.Animator3P != null) || !(_rig.Animator3P.runtimeAnimatorController != null) || !_rig.Animator3P.gameObject.activeInHierarchy)
		{
			return;
		}
		int num = Animator.StringToHash(stateName);
		if (_rig.Animator3P.layerCount > 1)
		{
			switch (stateName)
			{
			case "SkillStart":
			case "SkillEnd":
			case "JumpUp":
			case "Hit":
			case "Dead":
			{
				_rig.Animator3P.SetLayerWeight(1, 0f);
				int num2 = Animator.StringToHash("Empty");
				if (_rig.Animator3P.HasState(1, num2))
				{
					_rig.Animator3P.Play(num2, 1, 0f);
				}
				break;
			}
			}
		}
		if (_rig.Animator3P.HasState(0, num))
		{
			if (_rig.Animator3P.IsInTransition(0))
			{
				_rig.Animator3P.Play(num, 0, 0f);
			}
			else
			{
				_rig.Animator3P.CrossFadeInFixedTime(num, fade, 0);
			}
		}
	}

	public void OnMonkeyFireAnimation_Heavy_3P()
	{
		if (IsAlive && _vfx != null)
		{
			_vfx.PlayHeavyAttack3PEffect();
		}
	}

	public void SetViewMode(MonkeyKingViewMode newMode, bool forceRefresh = false)
	{
		if (forceRefresh || ViewMode != newMode)
		{
			ViewMode = newMode;
			bool active = IsFirstPersonLikeView && IsAlive;
			bool active2 = !IsFirstPersonLikeView && IsAlive;
			if (_rig.Avatar1PRoot != null)
			{
				_rig.Avatar1PRoot.gameObject.SetActive(active);
			}
			if (_rig.Avatar3PRoot != null)
			{
				_rig.Avatar3PRoot.gameObject.SetActive(active2);
			}
			if (WorldCamera != null)
			{
				WorldCamera.nearClipPlane = (IsFirstPersonLikeView ? 0.14f : 0.05f);
			}
			UpdateCameraTransformForViewMode();
			if (_vfx != null)
			{
				_vfx.OnRefreshBySpectatorViewChanged(ViewMode, IsAlive, _hasSpeedBuff);
			}
		}
	}

	public void SetSpeedBuff(bool enabled)
	{
		if (_hasSpeedBuff != enabled)
		{
			_hasSpeedBuff = enabled;
			if (_vfx != null)
			{
				_vfx.RefreshAcceBuffEffect(_hasSpeedBuff, IsFirstPersonLikeView);
			}
		}
	}

	public void SmoothChangeFov(float targetFov, float speed)
	{
		_targetCameraFov = targetFov;
	}

	public void RestoreDefaultFov()
	{
		_targetCameraFov = ((Config != null) ? Config.DefaultWorldFov : 65f);
	}

	private void TickCameraFov(float dt)
	{
		if (!(WorldCamera == null))
		{
			float num = ((Config != null) ? Config.AccelBuffFovChangeRate : 100f);
			WorldCamera.fieldOfView = Mathf.MoveTowards(WorldCamera.fieldOfView, _targetCameraFov, num * dt);
		}
	}

	public void TakeHeroDamage(float amount, bool attackerIsBaiGuJing = false)
	{
		if (!IsAlive)
		{
			return;
		}
		CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
		if (CurrentHealth > 0f)
		{
			if (!_isMonkeyJump)
			{
				Play3PStateIfReady("Hit", 0.06f);
			}
			if (_sound != null)
			{
				_sound.PlayHurtAudio(IsFirstPersonLikeView);
			}
		}
		else
		{
			Die(attackerIsBaiGuJing);
		}
	}

	public void Die(bool killedByBaiGuJing = false)
	{
		if (!_isDead)
		{
			if (_jingGuBangSkill.IsActive || _isMonkeyJump)
			{
				StopSkill();
			}
			_isDead = true;
			CurrentHealth = 0f;
			_localMoveInput = Vector2.zero;
			_planarVelocity = Vector3.zero;
			Play3PStateIfReady("Dead", 0.06f);
			if (_vfx != null)
			{
				_vfx.CleanupAllEffects();
				_vfx.PlayDieEffect();
			}
			if (_sound != null)
			{
				_sound.PlayDeathAudio(killedByBaiGuJing);
			}
			if (_hideCorpseRoutine != null)
			{
				StopCoroutine(_hideCorpseRoutine);
			}
			_hideCorpseRoutine = StartCoroutine(HideCorpseAfterDelay(Config.CorpseHideDelay));
		}
	}

	private IEnumerator HideCorpseAfterDelay(float delay)
	{
		yield return new WaitForSeconds(delay);
		_hideCorpseRoutine = null;
		HidPawn();
	}

	public void HidPawn()
	{
		if (_vfx != null)
		{
			_vfx.CleanupAllEffects();
		}
		if (_rig.Avatar1PRoot != null)
		{
			_rig.Avatar1PRoot.gameObject.SetActive(value: false);
		}
		if (_rig.Avatar3PRoot != null)
		{
			_rig.Avatar3PRoot.gameObject.SetActive(value: false);
		}
	}

	public void RespawnHero(Vector3 spawnPos)
	{
		if (_hideCorpseRoutine != null)
		{
			StopCoroutine(_hideCorpseRoutine);
			_hideCorpseRoutine = null;
		}
		_isDead = false;
		CurrentHealth = MaxHealth;
		_verticalVelocity = 0f;
		_planarVelocity = Vector3.zero;
		_skillReadyTime = 0f;
		_hasSpeedBuff = false;
		RestoreDefaultFov();
		bool flag = _cc.enabled;
		_cc.enabled = false;
		base.transform.position = spawnPos;
		_cc.enabled = flag;
		if (_sound != null)
		{
			_sound.ResetSceneAudioList();
			_sound.PlayHeroBornAudio(IsFirstPersonLikeView);
		}
		SetViewMode(ViewMode, forceRefresh: true);
	}

	private void EnsureCameraPivot()
	{
		if (CameraPivot == null)
		{
			GameObject gameObject = new GameObject("CameraPivot");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
			CameraPivot = gameObject.transform;
		}
		if (WorldCamera == null)
		{
			WorldCamera = GetComponentInChildren<Camera>();
			if (WorldCamera == null && Camera.main != null)
			{
				WorldCamera = Camera.main;
				WorldCamera.transform.SetParent(CameraPivot, worldPositionStays: false);
			}
			else if (WorldCamera == null)
			{
				GameObject gameObject2 = new GameObject("MonkeyKingCamera");
				gameObject2.tag = "MainCamera";
				gameObject2.transform.SetParent(CameraPivot, worldPositionStays: false);
				WorldCamera = gameObject2.AddComponent<Camera>();
				gameObject2.AddComponent<AudioListener>();
			}
		}
		if (WorldCamera != null)
		{
			WorldCamera.nearClipPlane = (IsFirstPersonLikeView ? 0.14f : 0.05f);
		}
		UpdateCameraTransformForViewMode();
	}

	private void UpdateCameraTransformForViewMode()
	{
		if (CameraPivot == null)
		{
			return;
		}
		CameraPivot.localRotation = Quaternion.Euler(_aimPitchDegrees, 0f, 0f);
		if (WorldCamera == null)
		{
			return;
		}
		if (IsFirstPersonLikeView)
		{
			WorldCamera.transform.localPosition = Vector3.zero;
			WorldCamera.transform.localRotation = Quaternion.Euler(3.5f, 0f, 0f);
			if (!_hasSpeedBuff)
			{
				_targetCameraFov = 56f;
			}
		}
		else
		{
			WorldCamera.transform.localPosition = new Vector3(0.45f, 0.35f, -3.35f);
			WorldCamera.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
			if (!_hasSpeedBuff)
			{
				_targetCameraFov = ((Config != null) ? Config.DefaultWorldFov : 65f);
			}
		}
	}

	private void BroadcastHudSkillEvent(bool isActive)
	{
		this.OnHudSkillEvent?.Invoke(new HudSkillEventData
		{
			PlayerID = PlayerID,
			SkillID = 10022,
			IsActive = isActive,
			StartRealtime = Time.realtimeSinceStartup,
			Duration = Config.SkillActiveDuration,
			Cooldown = Config.SkillCooldown
		});
	}

	private T GetOrAddComponent<T>() where T : Component
	{
		T component = GetComponent<T>();
		if (!(component != null))
		{
			return base.gameObject.AddComponent<T>();
		}
		return component;
	}
}
