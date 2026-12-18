using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFDajiBurn : MonoBehaviour
{
	public const float Duration = 3f;

	private CFNanoActor victim;

	private CFNanoActor owner;

	private GameObject fire;

	private float elapsed;

	private float nextTick;

	private float damage;

	private int round;

	public float Remaining => Mathf.Max(0f, 3f - elapsed);

	public int Ticks { get; private set; }

	public static void Apply(CFNanoActor victim, CFNanoActor owner)
	{
		if ((bool)victim && victim.Role == CFNanoRole.Soldier && victim.Alive && !(Time.time < victim.InvulnerableUntil) && CFNanoBotControls.DamageAllowed(victim, owner))
		{
			(victim.GetComponent<CFDajiBurn>() ?? victim.gameObject.AddComponent<CFDajiBurn>()).Initialize(victim, owner);
		}
	}

	private void Initialize(CFNanoActor target, CFNanoActor caster)
	{
		victim = target;
		owner = caster;
		round = target.Mode.Round;
		elapsed = 0f;
		nextTick = 0.25f;
		Ticks = 0;
		damage = (Mathf.Max(target.HP, target.MaxHP) + 1f) / 12f;
		if ((bool)fire)
		{
			Object.Destroy(fire);
		}
		fire = CFZombieWorldFx.Play(owner, "ZForce_BurnedAttacker", victim.transform.position + Vector3.up * 0.1f, 3.1f, repeat: true, victim.transform);
	}

	private void Update()
	{
		if (!victim || !owner || !victim.Mode || !victim.Mode.Fighting || victim.Mode.Round != round || !victim.Alive || victim.Role != CFNanoRole.Soldier)
		{
			Object.Destroy(this);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			elapsed += Time.deltaTime;
			while (elapsed + 1E-05f >= nextTick && Ticks < 12)
			{
				nextTick += 0.25f;
				Ticks++;
				victim.Hurt(damage, owner, knife: false, head: false, null, CFNanoDamageStyle.Normal, infectSoldier: false);
				if (!victim.Alive || victim.Role != CFNanoRole.Soldier)
				{
					break;
				}
			}
			if (elapsed >= 3f || victim.Role != CFNanoRole.Soldier)
			{
				Object.Destroy(this);
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)fire)
		{
			Object.Destroy(fire);
		}
	}
}
