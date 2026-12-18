using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1940)]
public sealed class CFNanoUnityZombiePresentation : MonoBehaviour
{
	public CFNanoActor actor;

	private GameObject charge;

	private Transform chargeAnchor;

	private float stoppedAt;

	private float nextHeal;

	private float lastHP;

	private Vector3 lastPosition;

	private int lastType = -1;

	public GameObject ChargeEffect => charge;

	private void StopCharge()
	{
		if ((bool)charge)
		{
			charge.SetActive(value: false);
			Object.Destroy(charge);
		}
		charge = null;
		chargeAnchor = null;
	}

	private void LateUpdate()
	{
		if (!actor || !actor.Alive || !actor.Zombie || !actor.Mode.Fighting)
		{
			StopCharge();
			lastType = -1;
			return;
		}
		if (lastType != actor.NanoType)
		{
			StopCharge();
			lastType = actor.NanoType;
			lastPosition = actor.transform.position;
			lastHP = actor.HP;
			stoppedAt = Time.time;
			nextHeal = Time.time + 1f;
		}
		if (PauseMenu.isPaused)
		{
			return;
		}
		if (!actor.IsPlayer && CFNanoUnityRules.Enabled(actor) && actor.ZombieStage?.resource == "EvilTerminator")
		{
			CFZombieRuntime zombieRuntime = actor.ZombieRuntime;
			if ((object)zombieRuntime != null && zombieRuntime.Special?.ChargeVisible == true)
			{
				Transform transform = ((!actor.IsPlayer) ? actor.Visual?.transform : actor.GetComponent<CFNanoHands>()?.Native?.transform);
				if ((bool)transform && !charge)
				{
					chargeAnchor = CFNanoUnityAttach.Socket(transform, "EvilTerminator", "FireBall", actor.IsPlayer);
					if ((bool)chargeAnchor)
					{
						charge = CFNanoUnityAttach.Spawn(actor.IsPlayer ? "UnityEvilChargePV" : "UnityEvilChargeCV", chargeAnchor, Vector3.zero, Vector3.zero, actor.IsPlayer);
						if ((bool)charge)
						{
							Debug.Log("[Unity Nano FX] Evil charge bound to " + chargeAnchor.parent.name + " socket FireBall, view=" + (actor.IsPlayer ? "1P" : "3P"));
						}
					}
				}
				if ((bool)charge)
				{
					float size = (actor.IsPlayer ? Mathf.Lerp(0.03f, 0.08f, actor.ZombieRuntime.Special.Charge) : Mathf.Lerp(1f, 4f, actor.ZombieRuntime.Special.Charge));
					CFNanoUnityAttach.SourceScale(charge.transform, size);
				}
				goto IL_02d6;
			}
		}
		StopCharge();
		goto IL_02d6;
		IL_02d6:
		if (CFNanoUnityRules.Enabled(actor) && CFNanoUnityRules.ZombieRole(actor) >= 1)
		{
			if ((actor.transform.position - lastPosition).sqrMagnitude > 0.0001f || actor.HP < lastHP)
			{
				stoppedAt = Time.time;
				nextHeal = Time.time + 1f;
			}
			if (Time.time - stoppedAt >= 1f && Time.time >= nextHeal && actor.HP < actor.MaxHP && Physics.Raycast(actor.transform.position + Vector3.up * 0.2f, Vector3.down, 2f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				actor.HP = Mathf.Min(actor.MaxHP, actor.HP + 1000f);
				actor.SyncHealth();
				nextHeal = Time.time + 1f;
			}
			lastHP = actor.HP;
			lastPosition = actor.transform.position;
		}
	}

	private void OnDisable()
	{
		StopCharge();
	}
}
