using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFZombieProjectile : MonoBehaviour
{
	public enum Kind
	{
		Queen,
		Outlaw,
		Parasite
	}

	public CFNanoActor owner;

	public Kind kind;

	private Vector3 velocity;

	private float born;

	private float power;

	private int type;

	private string impactEffect;

	private CFNanoActor lockedTarget;

	private CFNanoActor directVictim;

	private float traveled;

	private float straightDistance;

	private bool exploded;

	public static bool Launch(CFNanoActor owner, Kind kind, float power, CFNanoActor target = null)
	{
		return LaunchInstance(owner, kind, power, target) != null;
	}

	public static CFZombieProjectile LaunchInstance(CFNanoActor owner, Kind kind, float power, CFNanoActor target = null)
	{
		string text = kind switch
		{
			Kind.Parasite => "3rd_n_parasitebomb_projectile", 
			Kind.Queen => "3rd_n_queen_terminator_hp_up_projectile", 
			_ => "3rd_n_outlaw_terminator_axe_projectile", 
		};
		if (CFZombieWorldFx.Find(text) == null)
		{
			return null;
		}
		if (kind == Kind.Queen && owner.ZombieStage?.resource == "QueenTerminator_FA")
		{
			text = "3rd_n_queen_terminator_fa_hp_up_proj";
		}
		if (kind == Kind.Queen && !target)
		{
			Transform view = (owner.Player ? owner.Player.GetComponent<WeaponController>().MainCamera.transform : owner.transform);
			target = (from a in owner.Mode.Actors
				where (bool)a && a != owner && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, owner.ProjectileEye) <= 50f && Vector3.Angle(view.forward, a.AimPoint - owner.ProjectileEye) <= 70f && !Physics.Linecast(owner.ProjectileEye, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
				orderby Vector3.Angle(view.forward, a.AimPoint - owner.ProjectileEye), (a.AimPoint - owner.ProjectileEye).sqrMagnitude
				select a).FirstOrDefault();
		}
		GameObject gameObject = new GameObject("CF Zombie projectile " + kind);
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		Vector3 vector = (target ? (target.AimPoint - owner.ProjectileEye).normalized : (owner.Player ? owner.Player.GetComponent<WeaponController>().MainCamera.transform.forward : owner.transform.forward));
		gameObject.transform.SetPositionAndRotation(CFZombieWorldFx.ProjectileOrigin(owner, vector), Quaternion.LookRotation(vector));
		CFZombieProjectile cFZombieProjectile = gameObject.AddComponent<CFZombieProjectile>();
		cFZombieProjectile.owner = owner;
		cFZombieProjectile.lockedTarget = target;
		cFZombieProjectile.impactEffect = ((owner.ZombieStage?.resource == "QueenTerminator_FA") ? "3rd_n_queen_terminator_fa_hp_up" : "3rd_n_queen_terminator_hp_up");
		cFZombieProjectile.kind = kind;
		cFZombieProjectile.power = power;
		cFZombieProjectile.born = Time.time;
		cFZombieProjectile.type = owner.NanoType;
		cFZombieProjectile.straightDistance = ((kind == Kind.Outlaw) ? Mathf.Min(11f, power * 12.5f) : 0f);
		cFZombieProjectile.velocity = kind switch
		{
			Kind.Outlaw => vector * 35f + Vector3.up * 0.6f, 
			Kind.Queen => vector * 30f, 
			_ => vector * Mathf.Lerp(12f, 24f, power) + Vector3.up * 3f, 
		};
		CFZombieWorldFx.Play(owner, text, gameObject.transform.position, 10f, repeat: true, gameObject.transform);
		return cFZombieProjectile;
	}

	public void ForceExplode()
	{
		if (!exploded)
		{
			Explode();
		}
	}

	private void Update()
	{
		if (!owner || !owner.Alive || owner.NanoType != type || !owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			Vector3 vector = velocity * Time.deltaTime;
			traveled += vector.magnitude;
			if (kind == Kind.Outlaw)
			{
				if (traveled > straightDistance)
				{
					float num = Mathf.Max(2f, velocity.magnitude - 3f * Time.deltaTime);
					velocity = velocity.normalized * num + Vector3.down * (23f * Time.deltaTime);
				}
			}
			else if (kind != Kind.Queen)
			{
				velocity += Vector3.down * (9.81f * Time.deltaTime);
			}
			foreach (RaycastHit item in from h in Physics.SphereCastAll(base.transform.position, 0.15f, vector.normalized, vector.magnitude, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoActor cFNanoActor = item.collider.GetComponent<CFNanoHitbox>()?.actor ?? item.collider.GetComponentInParent<CFNanoActor>();
				if (!(cFNanoActor == owner) && !item.transform.IsChildOf(owner.transform) && (!cFNanoActor || !((kind == Kind.Queen) ? (!cFNanoActor.Zombie) : cFNanoActor.Zombie)) && ((bool)cFNanoActor || ((1 << item.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0))
				{
					directVictim = cFNanoActor;
					base.transform.position = item.point;
					Explode();
					return;
				}
			}
			base.transform.position += vector;
			if (Time.time - born > 10f)
			{
				Explode();
			}
		}
	}

	private void Explode()
	{
		if (exploded)
		{
			return;
		}
		exploded = true;
		if (kind == Kind.Parasite)
		{
			AudioClip audioClip = CFNanoCombatAudio.Load()?.parasiteExplosion;
			if ((bool)audioClip)
			{
				AudioSource.PlayClipAtPoint(audioClip, base.transform.position, 0.85f);
			}
			CFZombieWorldFx.Play(owner, "3rd_n_parasitebomb_explosion", base.transform.position);
			foreach (CFNanoActor item in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < 4f && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
			{
				if (item.Role == CFNanoRole.Hero)
				{
					item.Hurt(500f, owner, knife: false, head: false);
				}
				else
				{
					CFZombieParasite.Infect(owner, item);
				}
			}
			Object.Destroy(base.gameObject);
			return;
		}
		if (kind == Kind.Queen)
		{
			CFZombieWorldFx.Play(owner, impactEffect, base.transform.position);
			CFNanoActor cFNanoActor = (((bool)directVictim && directVictim.Alive && directVictim.Zombie) ? directVictim : (((bool)lockedTarget && lockedTarget != owner && lockedTarget.Alive && lockedTarget.Zombie && Vector3.Distance(lockedTarget.AimPoint, base.transform.position) <= 10f) ? lockedTarget : (from a in owner.Mode.Actors
				where (bool)a && a != owner && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) <= 10f && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
				orderby (a.AimPoint - base.transform.position).sqrMagnitude
				select a).FirstOrDefault()));
			if ((bool)cFNanoActor)
			{
				if (cFNanoActor == directVictim)
				{
					cFNanoActor.ZombieRuntime?.GainSupplyEvolution(1);
				}
				(cFNanoActor.GetComponent<CFZombieQueenBuff>() ?? cFNanoActor.gameObject.AddComponent<CFZombieQueenBuff>()).Apply(cFNanoActor);
				if (owner.NanoType == 68)
				{
					(owner.GetComponent<CFZombieQueenBuff>() ?? owner.gameObject.AddComponent<CFZombieQueenBuff>()).ApplyFinalSelf(owner);
				}
			}
		}
		else
		{
			string text = ((type == 69 && CFZombieWorldFx.Find("3rd_n_outlaw_terminator_axe_exp_up") != null) ? "3rd_n_outlaw_terminator_axe_exp_up" : "3rd_n_outlaw_terminator_axe_exp");
			CFZombieWorldFx.Play(owner, text, base.transform.position);
			float radius = Mathf.Lerp(3f, 8f, power);
			foreach (CFNanoActor item2 in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) <= radius && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
			{
				float num = Vector3.Distance(item2.AimPoint, base.transform.position);
				float num2 = ((num <= 0.5f) ? 1f : Mathf.Lerp(1f, 0.5f, (num - 0.5f) / Mathf.Max(0.1f, radius - 0.5f)));
				float num3 = ((item2.Role == CFNanoRole.Hero) ? 1500f : 50f);
				item2.Hurt(num3 * num2, owner, knife: false, head: false);
				item2.DisorientedUntil = Mathf.Max(item2.DisorientedUntil, Time.time + 2f);
				Vector3 normalized = (item2.transform.position - base.transform.position).normalized;
				Rigidbody component = item2.GetComponent<Rigidbody>();
				if ((bool)component)
				{
					component.AddForce((normalized + Vector3.up * 0.84f) * 11f, ForceMode.VelocityChange);
				}
				else if ((bool)item2.Agent && item2.Agent.isOnNavMesh)
				{
					item2.Agent.Move(normalized * 0.8f);
				}
			}
		}
		Object.Destroy(base.gameObject);
	}
}
