using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFTopGravityField : MonoBehaviour
{
	private CFNanoActor owner;

	private float until;

	private float next;

	public void Initialize(CFNanoActor a)
	{
		owner = a;
		until = Time.time + 3f;
		next = Time.time + 0.5f;
		Apply(1200f);
	}

	private void Update()
	{
		if ((bool)owner && !(Time.time >= until) && Time.time >= next)
		{
			next = Time.time + 0.5f;
			Apply(500f);
		}
	}

	private void Apply(float damage)
	{
		if (!CFNanoBotControls.AttacksAllowed(owner))
		{
			return;
		}
		foreach (CFNanoActor item in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < 7f && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
		{
			item.Hurt(damage, owner, knife: false, head: false, owner.CurrentWeapon);
			item.SlowUntil = Time.time + 1f;
			Vector3 vector = Vector3.ProjectOnPlane(base.transform.position - item.transform.position, Vector3.up);
			if ((bool)item.Agent && item.Agent.enabled && item.Agent.isOnNavMesh && vector.magnitude > 0.5f && CFNanoBotControls.MovementAllowed(item))
			{
				item.Agent.Move(vector.normalized * Mathf.Min(0.5f, vector.magnitude));
			}
		}
	}
}
