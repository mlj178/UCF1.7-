using System;
using System.Collections;
using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public class JinGuBangWeaponController : MonoBehaviour
{
	private enum ProceduralMove
	{
		Light1,
		Light2,
		HeavySmash,
		SkillVault,
		SkillSlam
	}

	private MonkeyKingHeroPawn _pawn;

	private MonkeyKingConfigSO _config;

	private MonkeyKingRigFactory.BuiltRigRefs _rig;

	private MonkeyKingVFXController _vfx;

	private MonkeyKingSoundController _sound;

	private WeaponImpactJinGuBang _impact;

	private int _comboStep;

	private float _lastLightAttackTime = -99f;

	private float _nextActionAllowedTime;

	private Coroutine _heavyWindupRoutine;

	private Coroutine _proceduralAnimRoutine;

	private Quaternion _restRot1P = Quaternion.identity;

	private Vector3 _restPos1P = Vector3.zero;

	private Quaternion _restRot3P = Quaternion.identity;

	public bool LockFire { get; set; }

	public bool IsBusy => Time.time < _nextActionAllowedTime;

	public void Initialize(MonkeyKingHeroPawn pawn, MonkeyKingConfigSO config, MonkeyKingRigFactory.BuiltRigRefs rig, MonkeyKingVFXController vfx, MonkeyKingSoundController sound, WeaponImpactJinGuBang impact)
	{
		_pawn = pawn;
		_config = config;
		_rig = rig;
		_vfx = vfx;
		_sound = sound;
		_impact = impact;
		if (_rig.Weapon1PRoot != null)
		{
			_restPos1P = _rig.Weapon1PRoot.localPosition;
			_restRot1P = _rig.Weapon1PRoot.localRotation;
		}
		if (_rig.Weapon3PRoot != null)
		{
			_restRot3P = _rig.Weapon3PRoot.localRotation;
		}
	}

	public bool TryLightAttack()
	{
		if (LockFire || IsBusy || _pawn == null || !_pawn.IsAlive)
		{
			return false;
		}
		if (Time.time - _lastLightAttackTime > _config.ComboResetWindow)
		{
			_comboStep = 0;
		}
		_comboStep = _comboStep % 2 + 1;
		_lastLightAttackTime = Time.time;
		_nextActionAllowedTime = Time.time + _config.LightAttackInterval;
		bool isFirstPersonLikeView = _pawn.IsFirstPersonLikeView;
		string animName = ((_comboStep == 1) ? "Attack1" : "Attack2");
		TriggerWeaponAnim(animName, (_comboStep != 1) ? ProceduralMove.Light2 : ProceduralMove.Light1, 0.36f);
		if (isFirstPersonLikeView && _vfx != null)
		{
			MonkeyKingAssetID vfxId = ((_comboStep == 1) ? MonkeyKingAssetID.FX_1P_SunWuKong_FireFirst : MonkeyKingAssetID.FX_1P_SunWuKong_FireSecond);
			_vfx.PlayMeleeSwingEffect(vfxId, is1P: true);
		}
		if (_sound != null)
		{
			_sound.PlayAttackAudio(_comboStep, isHeavy: false, isFirstPersonLikeView);
		}
		float damage = ((_comboStep == 1) ? _config.LightAttack1Damage : _config.LightAttack2Damage);
		PerformMeleeSweep(_config.LightAttackRange, _config.LightAttackRadius, damage, isHeavy: false);
		return true;
	}

	public bool TryHeavyAttack()
	{
		if (LockFire || IsBusy || _pawn == null || !_pawn.IsAlive)
		{
			return false;
		}
		_nextActionAllowedTime = Time.time + _config.HeavyAttackInterval;
		bool isFirstPersonLikeView = _pawn.IsFirstPersonLikeView;
		TriggerWeaponAnim("AttackHeavy", ProceduralMove.HeavySmash, 0.68f);
		if (isFirstPersonLikeView && _vfx != null)
		{
			_vfx.PlayMeleeSwingEffect(MonkeyKingAssetID.FX_1P_SunWuKong_FireHeavy, is1P: true);
		}
		if (_sound != null)
		{
			_sound.PlayAttackAudio(0, isHeavy: true, isFirstPersonLikeView);
		}
		if (_heavyWindupRoutine != null)
		{
			StopCoroutine(_heavyWindupRoutine);
		}
		_heavyWindupRoutine = StartCoroutine(HeavyStrikeImpactRoutine());
		return true;
	}

	public void PlaySkillStateAnim(string animName)
	{
		if (_heavyWindupRoutine != null)
		{
			StopCoroutine(_heavyWindupRoutine);
			_heavyWindupRoutine = null;
		}
		ProceduralMove fallbackMove = ((animName == "SkillStart") ? ProceduralMove.SkillVault : ProceduralMove.SkillSlam);
		TriggerWeaponAnim(animName, fallbackMove, 0.5f);
	}

	private IEnumerator HeavyStrikeImpactRoutine()
	{
		yield return new WaitForSeconds(_config.HeavyAttackWindup);
		_heavyWindupRoutine = null;
		if (_pawn == null || !_pawn.IsAlive || LockFire)
		{
			yield break;
		}
		bool isFirstPersonLikeView = _pawn.IsFirstPersonLikeView;
		if (_vfx != null)
		{
			if (isFirstPersonLikeView)
			{
				_vfx.PlayMeleeSwingEffect(MonkeyKingAssetID.FX_1P_SunWuKong_AttackHeavy, is1P: true);
				_vfx.PlayHeavyAttackGround1PEffect();
			}
			else
			{
				_vfx.PlayMeleeSwingEffect(MonkeyKingAssetID.FX_3P_SunWuKong_AttackHeavy, is1P: false);
				if (!HasValidController(_rig.Animator3P))
				{
					_pawn.OnMonkeyFireAnimation_Heavy_3P();
				}
			}
		}
		PerformMeleeSweep(_config.HeavyAttackRange, _config.HeavyAttackRadius, _config.HeavyAttackDamage, isHeavy: true);
	}

	private void PerformMeleeSweep(float range, float radius, float damage, bool isHeavy)
	{
		Transform aimTransform = _pawn.AimTransform;
		RaycastHit[] array = Physics.SphereCastAll(new Ray(aimTransform.position, aimTransform.forward), radius, range, -1, QueryTriggerInteraction.Ignore);
		bool flag = false;
		float num = float.MaxValue;
		RaycastHit raycastHit = default(RaycastHit);
		for (int i = 0; i < array.Length; i++)
		{
			Collider collider = array[i].collider;
			if (collider == null || collider.transform.IsChildOf(_pawn.transform))
			{
				continue;
			}
			IMonkeyKingDamageable componentInParent = collider.GetComponentInParent<IMonkeyKingDamageable>();
			if (componentInParent != null)
			{
				if (componentInParent.IsAlive)
				{
					Vector3 vector = ((array[i].point.sqrMagnitude > 0.001f) ? array[i].point : collider.bounds.ClosestPoint(aimTransform.position));
					bool num2 = componentInParent.ApplyDamage(damage, vector, aimTransform.forward, _pawn);
					if (isHeavy)
					{
						componentInParent.ApplyMonkeyJumpRepulse(_pawn.transform.position, range + 1f, 0.45f, 9f);
					}
					if (_impact != null)
					{
						_impact.SpawnSurfaceImpact(vector, -aimTransform.forward, collider, componentInParent, isHeavy);
					}
					if (num2 && _sound != null)
					{
						_sound.PlayKillNemesisAudio(componentInParent.IsWhiteBoneDemon);
					}
					flag = true;
				}
			}
			else if (array[i].distance < num)
			{
				num = array[i].distance;
				raycastHit = array[i];
			}
		}
		if (!flag && num < float.MaxValue && _impact != null)
		{
			Vector3 point = ((raycastHit.point.sqrMagnitude > 0.001f) ? raycastHit.point : (aimTransform.position + aimTransform.forward * num));
			Vector3 normal = ((raycastHit.normal.sqrMagnitude > 0.001f) ? raycastHit.normal : (-aimTransform.forward));
			_impact.SpawnSurfaceImpact(point, normal, raycastHit.collider, null, isHeavy);
		}
	}

	private void TriggerWeaponAnim(string animName, ProceduralMove fallbackMove, float duration)
	{
		bool flag = HasAssignedController(_rig.Animator1P);
		bool flag2 = HasAssignedController(_rig.Animator3P);
		TryPlayAnimator(_rig.Animator1P, animName, is3P: false);
		TryPlayAnimator(_rig.Animator3P, animName, is3P: true);
		if (!flag || !flag2)
		{
			if (_proceduralAnimRoutine != null)
			{
				StopCoroutine(_proceduralAnimRoutine);
			}
			_proceduralAnimRoutine = StartCoroutine(ProceduralSwingRoutine(fallbackMove, duration, !flag, !flag2));
		}
	}

	private static bool HasAssignedController(Animator anim)
	{
		if (anim != null)
		{
			return anim.runtimeAnimatorController != null;
		}
		return false;
	}

	private static bool HasValidController(Animator anim)
	{
		if (anim != null && anim.runtimeAnimatorController != null)
		{
			return anim.gameObject.activeInHierarchy;
		}
		return false;
	}

	private static bool TryPlayAnimator(Animator anim, string stateOrTrigger, bool is3P)
	{
		if (!HasValidController(anim))
		{
			return false;
		}
		int num = Animator.StringToHash(stateOrTrigger);
		for (int i = 0; i < anim.parameters.Length; i++)
		{
			if (anim.parameters[i].nameHash == num && anim.parameters[i].type == AnimatorControllerParameterType.Trigger)
			{
				anim.SetTrigger(num);
				return true;
			}
		}
		if (is3P && anim.layerCount > 1)
		{
			float num2 = anim.GetFloat("MoveSpeed");
			bool num3 = stateOrTrigger == "Attack1" || stateOrTrigger == "Attack2";
			int num4 = Animator.StringToHash("Empty");
			if (num3 && num2 > 0.12f && anim.HasState(1, num))
			{
				anim.SetLayerWeight(1, 1f);
				if (anim.IsInTransition(1))
				{
					anim.Play(num, 1, 0f);
				}
				else
				{
					anim.CrossFadeInFixedTime(num, 0.06f, 1);
				}
				return true;
			}
			anim.SetLayerWeight(1, 0f);
			if (anim.HasState(1, num4))
			{
				anim.Play(num4, 1, 0f);
			}
		}
		if (anim.HasState(0, num))
		{
			if (anim.IsInTransition(0))
			{
				anim.Play(num, 0, 0f);
			}
			else
			{
				anim.CrossFadeInFixedTime(num, 0.06f, 0);
			}
			return true;
		}
		return false;
	}

	private IEnumerator ProceduralSwingRoutine(ProceduralMove move, float duration, bool animate1P, bool animate3P)
	{
		float elapsed = 0f;
		while (elapsed < duration)
		{
			elapsed += Time.deltaTime;
			float num = Mathf.Clamp01(elapsed / duration);
			float num2 = Mathf.Sin(num * MathF.PI);
			if (animate1P && _rig.Weapon1PRoot != null)
			{
				Vector3 vector = Vector3.zero;
				Vector3 euler = Vector3.zero;
				switch (move)
				{
				case ProceduralMove.Light1:
					vector = new Vector3(-0.28f * num2, 0.05f * num2, 0.22f * num2);
					euler = new Vector3(25f * num2, -68f * num2, -32f * num2);
					break;
				case ProceduralMove.Light2:
					vector = new Vector3(0.26f * num2, 0.08f * num2, 0.24f * num2);
					euler = new Vector3(22f * num2, 64f * num2, 36f * num2);
					break;
				case ProceduralMove.HeavySmash:
				{
					float num3 = ((num < 0.48f) ? Mathf.SmoothStep(0f, 1f, num / 0.48f) : (1f - Mathf.SmoothStep(0f, 1f, (num - 0.48f) / 0.52f)));
					float num4 = ((num >= 0.45f) ? Mathf.Sin(Mathf.Clamp01((num - 0.45f) / 0.55f) * MathF.PI) : 0f);
					vector = new Vector3(-0.12f * num3, 0.28f * num3 - 0.36f * num4, 0.32f * num4);
					euler = new Vector3(-52f * num3 + 88f * num4, -18f * num3, -15f * num3);
					break;
				}
				case ProceduralMove.SkillVault:
					vector = new Vector3(-0.15f * num2, 0.3f * num2, 0.15f * num2);
					euler = new Vector3(-45f * num2, 360f * num, -20f * num2);
					break;
				case ProceduralMove.SkillSlam:
					vector = new Vector3(0f, -0.32f * num2, 0.28f * num2);
					euler = new Vector3(78f * num2, 0f, 0f);
					break;
				}
				_rig.Weapon1PRoot.localPosition = _restPos1P + vector;
				_rig.Weapon1PRoot.localRotation = _restRot1P * Quaternion.Euler(euler);
			}
			if (animate3P && _rig.Weapon3PRoot != null)
			{
				Vector3 euler2 = Vector3.zero;
				switch (move)
				{
				case ProceduralMove.Light1:
					euler2 = new Vector3(35f * num2, -75f * num2, 0f);
					break;
				case ProceduralMove.Light2:
					euler2 = new Vector3(30f * num2, 75f * num2, 0f);
					break;
				case ProceduralMove.HeavySmash:
				case ProceduralMove.SkillSlam:
					euler2 = new Vector3(95f * num2, 0f, 0f);
					break;
				case ProceduralMove.SkillVault:
					euler2 = new Vector3(0f, 360f * num, 45f * num2);
					break;
				}
				_rig.Weapon3PRoot.localRotation = _restRot3P * Quaternion.Euler(euler2);
			}
			yield return null;
		}
		if (animate1P && _rig.Weapon1PRoot != null)
		{
			_rig.Weapon1PRoot.localPosition = _restPos1P;
			_rig.Weapon1PRoot.localRotation = _restRot1P;
		}
		if (animate3P && _rig.Weapon3PRoot != null)
		{
			_rig.Weapon3PRoot.localRotation = _restRot3P;
		}
		_proceduralAnimRoutine = null;
	}
}
