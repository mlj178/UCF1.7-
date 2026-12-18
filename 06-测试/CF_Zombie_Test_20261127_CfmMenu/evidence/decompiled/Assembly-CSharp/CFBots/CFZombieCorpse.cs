using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFZombieCorpse : MonoBehaviour
{
	private static readonly List<CFZombieCorpse> live = new List<CFZombieCorpse>();

	public CFNanoActor actor;

	public int round;

	public int death;

	public float expires;

	public bool Consumed { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		live.Clear();
	}

	public static void Register(CFNanoActor actor)
	{
		if ((bool)actor && actor.Zombie && !live.Any((CFZombieCorpse c) => (bool)c && c.actor == actor && c.round == actor.Mode.Round && c.death == actor.Deaths))
		{
			GameObject obj = new GameObject("CF absorbable mutant corpse");
			obj.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
			obj.transform.position = actor.transform.position;
			CFZombieCorpse cFZombieCorpse = obj.AddComponent<CFZombieCorpse>();
			cFZombieCorpse.actor = actor;
			cFZombieCorpse.round = actor.Mode.Round;
			cFZombieCorpse.death = actor.Deaths;
			cFZombieCorpse.expires = Time.time + 30f;
			obj.layer = LayerMask.NameToLayer("Enemy");
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.isTrigger = true;
			boxCollider.center = Vector3.up * 0.45f;
			boxCollider.size = new Vector3(1.6f, 0.9f, 1.6f);
		}
	}

	public static CFZombieCorpse Nearest(CFNanoActor queen)
	{
		return (from c in live
			where (bool)c && !c.Consumed && (bool)c.actor && c.actor.Mode == queen.Mode && c.round == queen.Mode.Round && Time.time < c.expires && Vector3.Distance(c.transform.position, queen.transform.position) < 5f && !Physics.Linecast(queen.Eye, c.transform.position + Vector3.up, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
			orderby Vector3.SqrMagnitude(c.transform.position - queen.transform.position)
			select c).FirstOrDefault();
	}

	public void Consume()
	{
		if (!Consumed)
		{
			Consumed = true;
			Collider[] components = GetComponents<Collider>();
			for (int i = 0; i < components.Length; i++)
			{
				components[i].enabled = false;
			}
			live.Remove(this);
			Object.Destroy(base.gameObject);
		}
	}

	private void OnEnable()
	{
		live.Add(this);
	}

	private void OnDisable()
	{
		live.Remove(this);
	}

	private void Update()
	{
		if (!actor || !actor.Mode || !actor.Mode.Fighting || actor.Mode.Round != round || Time.time >= expires)
		{
			Consume();
		}
	}
}
