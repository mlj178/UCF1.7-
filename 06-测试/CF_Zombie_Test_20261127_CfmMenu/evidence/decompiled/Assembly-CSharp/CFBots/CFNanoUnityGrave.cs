using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityGrave : MonoBehaviour, IDamageable
{
	private CFNanoActor actor;

	private int round;

	private int death;

	public float Health { get; private set; } = 6000f;

	public float Shield => 0f;

	public bool IsDead => Health <= 0f;

	public static void Create(CFNanoActor a)
	{
		GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find("UnityTombstone");
		if (!gameObject)
		{
			Debug.LogError("[Unity Nano4T] Missing original tombstone prefab");
			return;
		}
		GameObject gameObject2 = Object.Instantiate(gameObject, a.Mode.transform, worldPositionStays: false);
		gameObject2.name = "Unity Nano4T TombStone";
		gameObject2.transform.position = a.transform.position;
		Bounds bounds = (from r in gameObject2.GetComponentsInChildren<Renderer>()
			select r.bounds).Aggregate(delegate(Bounds b, Bounds c)
		{
			b.Encapsulate(c);
			return b;
		});
		BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
		boxCollider.center = gameObject2.transform.InverseTransformPoint(bounds.center);
		boxCollider.size = new Vector3(bounds.size.x / gameObject2.transform.lossyScale.x, bounds.size.y / gameObject2.transform.lossyScale.y, bounds.size.z / gameObject2.transform.lossyScale.z);
		gameObject2.layer = LayerMask.NameToLayer("Enemy");
		CFNanoUnityGrave cFNanoUnityGrave = gameObject2.AddComponent<CFNanoUnityGrave>();
		cFNanoUnityGrave.actor = a;
		a.Permanent = false;
		CFNanoUnityRoundRules.Of(a).For(a).grave = cFNanoUnityGrave;
		cFNanoUnityGrave.round = a.Mode.Round;
		cFNanoUnityGrave.death = a.Deaths;
	}

	public void Damage(float amount, bool head)
	{
		if (!float.IsFinite(amount) || amount <= 0f)
		{
			return;
		}
		Health = Mathf.Max(0f, Health - amount);
		if (IsDead)
		{
			if ((bool)actor && actor.Dead && actor.Deaths == death)
			{
				actor.Permanent = true;
			}
			Object.Destroy(base.gameObject);
		}
	}

	private void Update()
	{
		if (!actor || !actor.Mode || actor.Mode.Round != round || actor.Deaths != death || !actor.Dead)
		{
			Object.Destroy(base.gameObject);
		}
	}
}
