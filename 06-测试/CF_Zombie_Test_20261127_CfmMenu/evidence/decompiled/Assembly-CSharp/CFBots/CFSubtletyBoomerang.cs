using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFSubtletyBoomerang : MonoBehaviour
{
	private CFNanoActor owner;

	private CFSubtletyHeroData data;

	private Weapon_SO weapon;

	private Vector3 velocity;

	private float born;

	private float outward;

	private float damage;

	private bool returning;

	private bool finished;

	private Action returned;

	private Transform solid;

	private CFNanoActor stuck;

	private float stuckUntil;

	private float nextDamageTick;

	private float pausedAt;

	private float totalPaused;

	private readonly HashSet<CFNanoActor> outboundHits = new HashSet<CFNanoActor>();

	private readonly HashSet<CFNanoActor> returnHits = new HashSet<CFNanoActor>();

	public bool Stuck => stuck;

	public int DamageTicks { get; private set; }

	public bool Returning => returning;

	public int HitCount { get; private set; }

	public float Age => Time.time - born;

	public static CFSubtletyBoomerang Launch(CFNanoActor owner, CFSubtletyHeroData data, float charge, Vector3 eye, Vector3 dir, Vector3 inherited, Weapon_SO weapon, Action returned)
	{
		GameObject gameObject = new GameObject("CF Revenge returning dagger");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(eye + dir * 0.6f, Quaternion.LookRotation(dir));
		CFSubtletyBoomerang cFSubtletyBoomerang = gameObject.AddComponent<CFSubtletyBoomerang>();
		cFSubtletyBoomerang.owner = owner;
		cFSubtletyBoomerang.data = data;
		cFSubtletyBoomerang.weapon = weapon;
		cFSubtletyBoomerang.returned = returned;
		cFSubtletyBoomerang.velocity = dir * data.revengeSpeed + inherited;
		cFSubtletyBoomerang.born = Time.time;
		cFSubtletyBoomerang.outward = Mathf.Lerp(t: Mathf.InverseLerp(data.chargeMin, data.chargeMax, charge), a: data.outboundMin, b: data.outboundMax);
		cFSubtletyBoomerang.damage = data.revengeDamage * Mathf.Pow(data.chargeDamageRate, Mathf.Clamp(charge, data.chargeMin, data.chargeMax));
		Transform transform = new GameObject("CF original Revenge solid model").transform;
		transform.SetParent(gameObject.transform, worldPositionStays: false);
		cFSubtletyBoomerang.solid = transform;
		CFSubtletyDagger.FitModel(owner.HeroProfile.skillHeld ? owner.HeroProfile.skillHeld : data.projectiles[0], transform, 0.65f);
		Bounds bounds = CFSubtletyDagger.ModelBounds(transform);
		Vector3 fromDirection = ((!(bounds.size.x < bounds.size.y)) ? ((bounds.size.y < bounds.size.z) ? Vector3.up : Vector3.forward) : ((bounds.size.x < bounds.size.z) ? Vector3.right : Vector3.forward));
		transform.localRotation = Quaternion.FromToRotation(fromDirection, Vector3.forward);
		CFSubtletyDagger.SourceFx("3rd_n_subtlyhero_dart_revenge_dart_trail", gameObject.transform, loop: true);
		return cFSubtletyBoomerang;
	}

	public bool Recall()
	{
		if (returning || Age < data.returnCooldown)
		{
			return false;
		}
		returning = true;
		return true;
	}

	private void Update()
	{
		if (!owner || !owner.Alive || !owner.Mode.Fighting)
		{
			Finish();
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			if ((bool)stuck)
			{
				if (stuck.Alive && stuck.Zombie && Time.time < stuckUntil)
				{
					base.transform.position = stuck.AimPoint;
					if (Time.time >= nextDamageTick)
					{
						nextDamageTick = Time.time + 0.25f;
						stuck.Hurt(damage * owner.Mode.HumanMultiplier * 0.125f, owner, knife: false, head: false, weapon);
						DamageTicks++;
					}
					return;
				}
				totalPaused += Time.time - pausedAt;
				stuck = null;
			}
			if (!returning && Age >= outward)
			{
				returning = true;
			}
			Vector3 vector = (owner.IsPlayer ? owner.Player.GetComponent<WeaponController>().MainCamera.transform.position : owner.Eye);
			float deltaTime = Time.deltaTime;
			if ((bool)solid)
			{
				solid.Rotate(base.transform.forward, 900f * deltaTime, Space.World);
			}
			Vector3 vector3;
			if (returning)
			{
				Vector3 vector2 = vector - base.transform.position;
				if (vector2.magnitude < 0.5f)
				{
					Finish();
					return;
				}
				vector3 = vector2.normalized * Mathf.Min(vector2.magnitude, data.revengeSpeed * deltaTime);
			}
			else
			{
				vector3 = velocity * deltaTime + Physics.gravity * (0.5f * deltaTime * deltaTime);
				velocity += Physics.gravity * deltaTime;
				if (Physics.SphereCast(base.transform.position, 0.05f, vector3.normalized, out var hitInfo, vector3.magnitude, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					vector3 = hitInfo.point + hitInfo.normal * 0.1f - base.transform.position;
					returning = true;
				}
			}
			HashSet<CFNanoActor> hashSet = (returning ? returnHits : outboundHits);
			foreach (RaycastHit item in from h in Physics.SphereCastAll(base.transform.position, data.revengeRadius, vector3.normalized, vector3.magnitude, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoActor cFNanoActor = item.collider.GetComponent<CFNanoHitbox>()?.actor;
				if ((bool)cFNanoActor && cFNanoActor.Alive && cFNanoActor.Zombie && !hashSet.Contains(cFNanoActor) && CFNanoBotControls.DamageAllowed(cFNanoActor, owner) && !Physics.Linecast(base.transform.position, cFNanoActor.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					hashSet.Add(cFNanoActor);
					cFNanoActor.Hurt(damage * owner.Mode.HumanMultiplier, owner, knife: false, head: false, weapon);
					HitCount++;
					GameObject gameObject = new GameObject("CF Revenge hit");
					gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
					gameObject.transform.position = item.point;
					CFSubtletyDagger.SourceFx("3rd_n_subtlyhero_dart_revenge_hit", gameObject.transform);
					UnityEngine.Object.Destroy(gameObject, 3f);
					if (returning)
					{
						stuck = cFNanoActor;
						pausedAt = Time.time;
						stuckUntil = Time.time + 2f;
						nextDamageTick = Time.time + 0.25f;
						base.transform.position = cFNanoActor.AimPoint;
						return;
					}
				}
			}
			base.transform.position += vector3;
			if (Age - totalPaused > data.outboundMax + 8f)
			{
				Finish();
			}
		}
	}

	private void Finish()
	{
		if (!finished)
		{
			finished = true;
			if ((bool)owner)
			{
				CFThrownDevice.PlaySoundAt(data.revengeReturn, base.transform.position);
			}
			returned?.Invoke();
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}
}
