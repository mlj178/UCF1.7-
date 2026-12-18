using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public sealed class CFZombieSmoke : MonoBehaviour
{
	private static readonly List<CFZombieSmoke> clouds = new List<CFZombieSmoke>();

	public CFNanoActor owner;

	public float radius = 5f;

	private float expires;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		clouds.Clear();
	}

	public static CFZombieSmoke Spawn(CFNanoActor owner, float lifetime)
	{
		if (CFZombieWorldFx.Find("ZForce_smoke_grenade_N_Ink") == null)
		{
			return null;
		}
		GameObject gameObject = new GameObject("CF Ink smoke volume");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = owner.transform.position + Vector3.up * 4.2f;
		CFZombieSmoke cFZombieSmoke = gameObject.AddComponent<CFZombieSmoke>();
		cFZombieSmoke.owner = owner;
		cFZombieSmoke.expires = Time.time + lifetime;
		CFZombieWorldFx.Play(owner, "ZForce_smoke_grenade_N_Ink", gameObject.transform.position, lifetime, repeat: false, gameObject.transform, 20f / Mathf.Max(0.1f, lifetime));
		return cFZombieSmoke;
	}

	public static bool Occludes(Vector3 from, Vector3 to)
	{
		Vector3 vector = to - from;
		float magnitude = vector.magnitude;
		if (magnitude < 2f)
		{
			return false;
		}
		Vector3 rhs = vector / magnitude;
		foreach (CFZombieSmoke cloud in clouds)
		{
			if (!cloud || Time.time >= cloud.expires)
			{
				continue;
			}
			Vector3 lhs = from - cloud.transform.position;
			float num = 0f - Vector3.Dot(lhs, rhs);
			float num2 = lhs.sqrMagnitude - num * num;
			float num3 = cloud.radius * cloud.radius - num2;
			if (!(num3 <= 0f))
			{
				float num4 = Mathf.Sqrt(num3);
				if (Mathf.Min(magnitude, num + num4) - Mathf.Max(0f, num - num4) > 0.45f)
				{
					return true;
				}
			}
		}
		return false;
	}

	private void OnEnable()
	{
		clouds.Add(this);
	}

	private void OnDisable()
	{
		clouds.Remove(this);
	}

	private void Update()
	{
		if (Time.time >= expires || !owner || !owner.Mode || !owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
	}
}
