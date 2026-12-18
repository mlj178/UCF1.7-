using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnitySupplyRocket : MonoBehaviour, IBullet
{
	public AudioClip explosionSound;

	private Vector3 direction;

	private float ends;

	private bool exploded;

	public float Speed { get; set; } = 50f;

	public float Damage { get; set; } = 5000f;

	public Vector3 Destination { get; set; }

	public bool Gravity { get; set; }

	public Transform Player { get; set; }

	public bool HurtsPlayer { get; set; }

	public bool ExplosionOnHit { get; set; }

	public GameObject ExplosionVFX { get; set; }

	public float ExplosionRadius { get; set; } = 12f;

	public float ExplosionForce { get; set; }

	public float CriticalMultiplier { get; set; }

	public float Duration { get; set; } = 3f;

	private void Start()
	{
		direction = (Destination - base.transform.position).normalized;
		if (direction.sqrMagnitude < 0.1f)
		{
			direction = base.transform.forward;
		}
		base.transform.rotation = Quaternion.LookRotation(direction);
		ends = Time.time + Mathf.Max(0.1f, Duration);
	}

	private void Update()
	{
		if (exploded)
		{
			return;
		}
		float num = Speed * Time.deltaTime;
		CFNanoMode mode = ((!Player) ? null : Player.GetComponent<CFNanoActor>()?.Mode);
		foreach (RaycastHit item in from h in Physics.SphereCastAll(base.transform.position, 0.06f, direction, num, -1, QueryTriggerInteraction.Ignore)
			orderby h.distance
			select h)
		{
			if ((!Player || !item.transform.IsChildOf(Player)) && !item.transform.IsChildOf(base.transform))
			{
				CFNanoActor componentInParent = item.transform.GetComponentInParent<CFNanoActor>();
				if (!componentInParent || componentInParent.Zombie)
				{
					base.transform.position = item.point;
					Explode(mode);
					return;
				}
			}
		}
		base.transform.position += direction * num;
		if (Time.time >= ends)
		{
			Explode(mode);
		}
	}

	private void Explode(CFNanoMode mode)
	{
		if (exploded)
		{
			return;
		}
		exploded = true;
		CFNanoActor cFNanoActor = (Player ? Player.GetComponent<CFNanoActor>() : null);
		if ((bool)mode)
		{
			foreach (CFNanoActor item in mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie))
			{
				float num = Vector3.Distance(base.transform.position, item.AimPoint);
				if (!(num > 12f) && !Physics.Linecast(base.transform.position, item.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					item.Hurt(Damage * Mathf.Clamp01(1f - num * 0.0983f), cFNanoActor, knife: false, head: false, cFNanoActor ? cFNanoActor.CurrentWeapon : null);
				}
			}
		}
		if ((bool)ExplosionVFX)
		{
			Object.Destroy(Object.Instantiate(ExplosionVFX, base.transform.position, Quaternion.identity), 6f);
		}
		CFThrownDevice.PlaySoundAt(explosionSound, base.transform.position);
		Object.Destroy(base.gameObject);
	}
}
