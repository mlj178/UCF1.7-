using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFViperWeakpoint : MonoBehaviour, IDamageable
{
	private CFViperZombieSkills owner;

	private bool statue;

	public float Health { get; private set; }

	public float Shield => 0f;

	public bool IsDead => Health <= 0f;

	public static CFViperWeakpoint Spawn(CFViperZombieSkills owner, bool statue, Vector3 point)
	{
		string text = (statue ? "3rd_n_viper_terminator_brattack_shape" : "3rd_n_viper_terminator_brattack_pit");
		if (CFZombieWorldFx.Find(text) == null)
		{
			return null;
		}
		GameObject gameObject = new GameObject(statue ? "CF Viper damageable statue" : "CF Viper damageable snake hole");
		gameObject.layer = LayerMask.NameToLayer("Enemy");
		gameObject.transform.SetParent(owner.Actor.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(point, owner.Actor.transform.rotation);
		CFViperWeakpoint cFViperWeakpoint = gameObject.AddComponent<CFViperWeakpoint>();
		cFViperWeakpoint.owner = owner;
		cFViperWeakpoint.statue = statue;
		cFViperWeakpoint.Health = (statue ? 11000 : 7000);
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.center = Vector3.up * (statue ? 1.2f : 0.25f);
		boxCollider.size = (statue ? new Vector3(0.8f, 2.4f, 0.8f) : new Vector3(1.2f, 0.5f, 1.2f));
		foreach (Collider item in owner.Actor.Mode.Actors.SelectMany((CFNanoActor a) => a.GetComponentsInChildren<Collider>()))
		{
			Physics.IgnoreCollision(boxCollider, item, ignore: true);
		}
		CFZombieWorldFx.Play(owner.Actor, text, point, 20f, repeat: true, gameObject.transform);
		return cFViperWeakpoint;
	}

	public void Damage(float amount, bool head)
	{
		if (float.IsFinite(amount) && !(amount <= 0f) && !IsDead)
		{
			Health = Mathf.Max(0f, Health - amount);
			if (IsDead)
			{
				owner.WeakpointBroken(statue);
				Object.Destroy(base.gameObject);
			}
		}
	}
}
