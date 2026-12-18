using System.Collections.Generic;
using UnityEngine;

namespace CFHUD;

public class CFBloodCollision : MonoBehaviour
{
	public CFBloodSurfaces owner;

	private ParticleSystem ps;

	private float nextCollisionStamp;

	private readonly List<ParticleCollisionEvent> contacts = new List<ParticleCollisionEvent>(64);

	private void Awake()
	{
		ps = GetComponent<ParticleSystem>();
	}

	private void OnParticleCollision(GameObject other)
	{
		if (!(Time.time < nextCollisionStamp) && (bool)owner && (CFBloodSurfaces.WorldMask & (1 << other.layer)) != 0)
		{
			int collisionEvents = ps.GetCollisionEvents(other, contacts);
			nextCollisionStamp = Time.time + 0.08f;
			for (int i = 0; i < Mathf.Min(collisionEvents, 2); i++)
			{
				owner.Stamp(contacts[i].intersection, contacts[i].normal, Random.Range(0.1f, 0.22f));
			}
		}
	}
}
