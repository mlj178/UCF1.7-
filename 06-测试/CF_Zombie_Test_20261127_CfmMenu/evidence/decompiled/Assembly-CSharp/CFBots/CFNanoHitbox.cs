using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1070)]
public class CFNanoHitbox : MonoBehaviour, IDamageable
{
	public CFNanoActor actor;

	public CFHitZone zone;

	public Transform start;

	public Transform end;

	public CapsuleCollider shape;

	public float Health
	{
		get
		{
			if (!actor)
			{
				return 0f;
			}
			return actor.HP;
		}
	}

	public float Shield => 0f;

	public bool IsDead
	{
		get
		{
			if ((bool)actor)
			{
				return !actor.Alive;
			}
			return true;
		}
	}

	public void Damage(float damage, bool head)
	{
		if ((bool)actor)
		{
			CFNanoActor cFNanoActor = (CFNanoMode.Active ? CFNanoMode.Active.PlayerActor : null);
			actor.SetImpactContext(this, base.transform.position, cFNanoActor ? (base.transform.position - cFNanoActor.Eye).normalized : Vector3.forward);
			actor.ReceiveHit(damage, CFNanoMode.Active ? CFNanoMode.Active.PlayerActor.CurrentWeapon : null, CFNanoMode.Active ? CFNanoMode.Active.PlayerActor : null, (!head) ? zone : CFHitZone.Head, 0f);
		}
	}

	private void LateUpdate()
	{
		if (!actor || !shape || !start)
		{
			return;
		}
		bool alive = actor.Alive;
		if (shape.enabled != alive)
		{
			shape.enabled = alive;
		}
		if (alive)
		{
			Vector3 position = start.position;
			Vector3 vector = (end ? end.position : position);
			Vector3 toDirection = vector - position;
			base.transform.SetPositionAndRotation((position + vector) * 0.5f, (toDirection.sqrMagnitude > 0.0001f) ? Quaternion.FromToRotation(Vector3.up, toDirection) : base.transform.rotation);
			float num = Mathf.Max(shape.radius * 2f, toDirection.magnitude + shape.radius * 2f);
			if (Mathf.Abs(shape.height - num) > 0.001f)
			{
				shape.height = num;
			}
		}
	}
}
