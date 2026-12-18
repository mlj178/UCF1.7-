using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFZombieBarrier : MonoBehaviour, IDamageable
{
	private CFNanoActor owner;

	private Vector3 forward;

	private float born;

	private float traveled;

	private float maxHealth;

	private bool halted;

	private GameObject effect;

	private int visualState;

	public float Health { get; private set; }

	public float Shield => 0f;

	public bool IsDead => Health <= 0f;

	public static CFZombieBarrier Spawn(CFNanoActor owner)
	{
		if (CFZombieWorldFx.Find("3rd_n_darkness_terminator_shield_100") == null)
		{
			return null;
		}
		GameObject obj = new GameObject("CFQQ Darkness moving barrier");
		obj.layer = LayerMask.NameToLayer("Enemy");
		obj.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		Vector3 vector = (owner.Player ? owner.Player.GetComponent<WeaponController>().MainCamera.transform.forward : owner.transform.forward);
		vector = Vector3.ProjectOnPlane(vector, Vector3.up).normalized;
		obj.transform.SetPositionAndRotation(owner.transform.position + vector * 1.5f + Vector3.up, Quaternion.LookRotation(vector));
		CFZombieBarrier cFZombieBarrier = obj.AddComponent<CFZombieBarrier>();
		cFZombieBarrier.owner = owner;
		cFZombieBarrier.forward = vector;
		cFZombieBarrier.born = Time.time;
		int count = owner.Mode.Actors.Count;
		cFZombieBarrier.Health = (cFZombieBarrier.maxHealth = ((count <= 8) ? 6000 : ((count <= 15) ? 10000 : ((count <= 19) ? 14000 : ((count <= 24) ? 18000 : 22000)))));
		BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
		boxCollider.size = new Vector3(3f, 2.5f, 0.2f);
		foreach (CFNanoActor actor in owner.Mode.Actors)
		{
			if ((bool)actor)
			{
				Collider[] componentsInChildren = actor.GetComponentsInChildren<Collider>();
				foreach (Collider collider in componentsInChildren)
				{
					Physics.IgnoreCollision(boxCollider, collider, ignore: true);
				}
			}
		}
		cFZombieBarrier.RefreshEffect();
		return cFZombieBarrier;
	}

	private void RefreshEffect()
	{
		int num = ((Health > maxHealth * 0.7f) ? 100 : ((Health > maxHealth * 0.3f) ? 70 : ((Health > maxHealth * 0.1f) ? 30 : 10)));
		if (visualState != num)
		{
			visualState = num;
			if ((bool)effect)
			{
				Object.Destroy(effect);
			}
			string text = "3rd_n_darkness_terminator_shield_" + num;
			if (CFZombieWorldFx.Find(text) == null)
			{
				text = "3rd_n_darkness_terminator_shield_100";
			}
			effect = CFZombieWorldFx.Play(owner, text, base.transform.position, Mathf.Max(0.1f, 10f - (Time.time - born)), repeat: true, base.transform);
		}
	}

	public void Damage(float amount, bool head)
	{
		if (float.IsFinite(amount) && !(amount <= 0f))
		{
			Health = Mathf.Max(0f, Health - amount);
			if (IsDead)
			{
				Object.Destroy(base.gameObject);
			}
			else
			{
				RefreshEffect();
			}
		}
	}

	private void Update()
	{
		if ((bool)owner && owner.Alive)
		{
			CFZombieStage zombieStage = owner.ZombieStage;
			if (zombieStage != null && zombieStage.BehaviorSkill == 94 && owner.Mode.Fighting && !(Time.time - born >= 10f))
			{
				if (!PauseMenu.isPaused && !halted)
				{
					float num = Mathf.Min(15f * Time.deltaTime, 35f - traveled);
					if (num <= 0f || Physics.BoxCast(base.transform.position, new Vector3(1.5f, 1.25f, 0.1f), forward, base.transform.rotation, num, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
					{
						halted = true;
						return;
					}
					base.transform.position += forward * num;
					traveled += num;
				}
				return;
			}
		}
		Object.Destroy(base.gameObject);
	}
}
