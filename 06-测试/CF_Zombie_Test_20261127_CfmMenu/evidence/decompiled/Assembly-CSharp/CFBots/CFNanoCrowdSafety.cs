using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CFBots;

[DefaultExecutionOrder(1600)]
public sealed class CFNanoCrowdSafety : MonoBehaviour
{
	private sealed class Body
	{
		public CFNanoActor actor;

		public CapsuleCollider shape;

		public NavMeshAgent agent;

		public ObstacleAvoidanceType avoidance;

		public Vector3 previous;

		public bool trigger;

		public LayerMask exclusions;
	}

	private sealed class Pair
	{
		public Body a;

		public Body b;

		public bool original;

		public int state = -1;
	}

	private readonly List<Body> bodies = new List<Body>();

	private readonly List<Pair> pairs = new List<Pair>();

	private bool disposed;

	public static void Register(CFNanoMode mode, CFBotAgent bot)
	{
		if ((bool)mode && (bool)mode.PlayerActor && (bool)bot)
		{
			CFNanoCrowdSafety obj = mode.GetComponent<CFNanoCrowdSafety>() ?? mode.gameObject.AddComponent<CFNanoCrowdSafety>();
			obj.Add(mode.PlayerActor);
			obj.Add(bot.GetComponent<CFNanoActor>());
		}
	}

	private void Add(CFNanoActor actor)
	{
		if (!actor)
		{
			return;
		}
		foreach (Body body2 in bodies)
		{
			if (body2.actor == actor)
			{
				return;
			}
		}
		CapsuleCollider component = actor.GetComponent<CapsuleCollider>();
		if (!component)
		{
			return;
		}
		Body body = new Body
		{
			actor = actor,
			shape = component,
			agent = actor.Agent,
			trigger = component.isTrigger,
			exclusions = component.excludeLayers,
			previous = actor.transform.position
		};
		if ((bool)body.agent)
		{
			body.avoidance = body.agent.obstacleAvoidanceType;
			body.agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
		}
		component.isTrigger = false;
		component.excludeLayers = 0;
		foreach (Body body3 in bodies)
		{
			pairs.Add(new Pair
			{
				a = body3,
				b = body,
				original = Physics.GetIgnoreCollision(body3.shape, component)
			});
		}
		bodies.Add(body);
	}

	public static bool PassThrough(CFNanoActor a, CFNanoActor b)
	{
		if ((bool)a && (bool)b && a.Alive && b.Alive)
		{
			return a.Zombie == b.Zombie;
		}
		return true;
	}

	private void LateUpdate()
	{
		if (bodies.Exists((Body b) => !b.actor || !b.shape))
		{
			pairs.RemoveAll((Pair p) => !p.a.actor || !p.b.actor || !p.a.shape || !p.b.shape);
			bodies.RemoveAll((Body b) => !b.actor || !b.shape);
		}
		foreach (Pair pair in pairs)
		{
			if (!pair.a.actor || !pair.b.actor || !pair.a.shape || !pair.b.shape)
			{
				continue;
			}
			if (!pair.a.shape.enabled || !pair.b.shape.enabled || !pair.a.shape.gameObject.activeInHierarchy || !pair.b.shape.gameObject.activeInHierarchy)
			{
				pair.state = -1;
				continue;
			}
			int num = (PassThrough(pair.a.actor, pair.b.actor) ? 1 : 0);
			if (num != pair.state)
			{
				Physics.IgnoreCollision(pair.a.shape, pair.b.shape, num == 1);
				pair.state = num;
			}
		}
		foreach (Body body in bodies)
		{
			if (!body.actor || !body.shape)
			{
				continue;
			}
			if (!body.shape.enabled || !body.shape.gameObject.activeInHierarchy)
			{
				body.previous = body.actor.transform.position;
				continue;
			}
			if (!body.actor.Alive)
			{
				body.previous = body.actor.transform.position;
				continue;
			}
			if (!body.agent || !body.agent.enabled || !body.agent.isOnNavMesh)
			{
				body.previous = body.actor.transform.position;
				continue;
			}
			Vector3 position = body.actor.transform.position;
			Vector3 previous = body.previous;
			Vector2 rhs = new Vector2(position.x - previous.x, position.z - previous.z);
			float magnitude = rhs.magnitude;
			if (magnitude > 0.0001f && magnitude < 3f)
			{
				float num2 = 1f;
				Bounds bounds = body.shape.bounds;
				CFBotLinkTraversal component = body.actor.GetComponent<CFBotLinkTraversal>();
				if ((object)component == null || !component.OwnsMovement)
				{
					float num3 = body.agent.radius * 0.92f;
					Vector3 direction = new Vector3(rhs.x, 0f, rhs.y) / magnitude;
					if (Physics.CapsuleCast(previous + Vector3.up * Mathf.Max(0.72f, num3 + 0.05f), previous + Vector3.up * Mathf.Max(0.72f, body.agent.height - num3), num3, direction, out var hitInfo, magnitude, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
					{
						num2 = Mathf.Clamp01((hitInfo.distance - 0.015f) / magnitude);
					}
				}
				foreach (Body body2 in bodies)
				{
					if (body2 == body || !body2.shape || !body2.shape.enabled || !body2.shape.gameObject.activeInHierarchy || PassThrough(body.actor, body2.actor))
					{
						continue;
					}
					Bounds bounds2 = body2.shape.bounds;
					if (bounds.min.y >= bounds2.max.y - 0.05f || bounds.max.y <= bounds2.min.y + 0.05f)
					{
						continue;
					}
					float num4 = body.shape.radius * Mathf.Max(body.shape.transform.lossyScale.x, body.shape.transform.lossyScale.z) + body2.shape.radius * Mathf.Max(body2.shape.transform.lossyScale.x, body2.shape.transform.lossyScale.z);
					Vector2 lhs = new Vector2(previous.x - body2.actor.transform.position.x, previous.z - body2.actor.transform.position.z);
					float num5 = Vector2.Dot(lhs, rhs);
					if (num5 >= 0f)
					{
						continue;
					}
					float num6 = lhs.sqrMagnitude - num4 * num4;
					if (num6 < 0f)
					{
						num2 = 0f;
						continue;
					}
					float num7 = num5 * num5 - rhs.sqrMagnitude * num6;
					if (!(num7 < 0f))
					{
						float num8 = (0f - num5 - Mathf.Sqrt(num7)) / rhs.sqrMagnitude;
						if (num8 >= 0f && num8 < num2)
						{
							num2 = Mathf.Max(0f, num8 - 0.015f / magnitude);
						}
					}
				}
				if (num2 < 1f)
				{
					body.agent.Move(new Vector3(0f - rhs.x, 0f, 0f - rhs.y) * (1f - num2));
				}
			}
			body.previous = body.actor.transform.position;
		}
	}

	public void Dispose()
	{
		if (disposed)
		{
			return;
		}
		disposed = true;
		foreach (Pair pair in pairs)
		{
			if ((bool)pair.a.shape && (bool)pair.b.shape)
			{
				Physics.IgnoreCollision(pair.a.shape, pair.b.shape, pair.original);
			}
		}
		foreach (Body body in bodies)
		{
			if ((bool)body.shape)
			{
				body.shape.isTrigger = body.trigger;
				body.shape.excludeLayers = body.exclusions;
			}
			if ((bool)body.agent)
			{
				body.agent.obstacleAvoidanceType = body.avoidance;
			}
		}
		pairs.Clear();
		bodies.Clear();
	}

	private void OnDestroy()
	{
		Dispose();
	}
}
