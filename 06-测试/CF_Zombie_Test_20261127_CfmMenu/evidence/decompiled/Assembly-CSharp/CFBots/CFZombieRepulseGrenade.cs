using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFZombieRepulseGrenade : MonoBehaviour
{
	private CFNanoActor owner;

	private Rigidbody body;

	private float born;

	public static CFZombieRepulseGrenade Launch(CFNanoActor owner, GameObject source)
	{
		GameObject gameObject = Object.Instantiate(source);
		gameObject.name = "CF Assassin pressure grenade (zero damage)";
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		Vector3 vector = (owner.Player ? owner.Player.GetComponent<WeaponController>().MainCamera.transform.forward : owner.transform.forward);
		gameObject.transform.SetPositionAndRotation(CFZombieWorldFx.ProjectileOrigin(owner, vector), Quaternion.LookRotation(vector));
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Object.Destroy(componentsInChildren[i]);
		}
		MonoBehaviour[] componentsInChildren2 = gameObject.GetComponentsInChildren<MonoBehaviour>();
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].enabled = false;
		}
		CFZombieRepulseGrenade cFZombieRepulseGrenade = gameObject.AddComponent<CFZombieRepulseGrenade>();
		cFZombieRepulseGrenade.owner = owner;
		cFZombieRepulseGrenade.born = Time.time;
		cFZombieRepulseGrenade.body = gameObject.AddComponent<Rigidbody>();
		cFZombieRepulseGrenade.body.mass = 0.3f;
		cFZombieRepulseGrenade.body.useGravity = false;
		cFZombieRepulseGrenade.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		SphereCollider sphereCollider = gameObject.AddComponent<SphereCollider>();
		sphereCollider.radius = 0.12f;
		componentsInChildren = owner.GetComponentsInChildren<Collider>();
		foreach (Collider collider in componentsInChildren)
		{
			Physics.IgnoreCollision(sphereCollider, collider, ignore: true);
		}
		cFZombieRepulseGrenade.body.linearVelocity = Quaternion.AngleAxis(-16f, Vector3.Cross(Vector3.up, vector)) * vector * 26.5f;
		cFZombieRepulseGrenade.body.angularVelocity = Random.insideUnitSphere * 10f;
		return cFZombieRepulseGrenade;
	}

	private void FixedUpdate()
	{
		if (!PauseMenu.isPaused && (bool)body)
		{
			body.AddForce(Vector3.down * 30f, ForceMode.Acceleration);
		}
	}

	private void Update()
	{
		if (!owner || !owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else if (Time.time - born >= 1.8f)
		{
			Explode();
		}
	}

	public void Explode()
	{
		foreach (CFNanoActor item in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.transform.position, base.transform.position) < 13f))
		{
			Vector3 normalized = (item.transform.position - base.transform.position).normalized;
			float num = Mathf.Lerp(3f, 14f, 1f - Mathf.Clamp01(Vector3.Distance(item.transform.position, base.transform.position) / 13f));
			Rigidbody component = item.GetComponent<Rigidbody>();
			if ((bool)component)
			{
				component.AddForce((normalized + Vector3.up * 0.7f) * num, ForceMode.VelocityChange);
			}
			else if ((bool)item.Agent && item.Agent.enabled && item.Agent.isOnNavMesh)
			{
				item.Agent.Move(normalized * num * 0.1f);
			}
		}
		Object.Destroy(base.gameObject);
	}
}
