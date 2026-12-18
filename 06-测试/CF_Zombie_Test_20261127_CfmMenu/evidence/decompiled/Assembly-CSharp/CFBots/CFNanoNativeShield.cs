using UnityEngine;

namespace CFBots;

public class CFNanoNativeShield : MonoBehaviour
{
	private CFNanoActor actor;

	private GameObject effect;

	private GameObject prefab;

	private GameObject nativeEffect;

	private string nativeName;

	private void LateUpdate()
	{
		if (!actor)
		{
			actor = GetComponent<CFNanoActor>();
		}
		if (!actor || !actor.Mode)
		{
			return;
		}
		CFNanoNativeAssets native = actor.Mode.Native;
		string text = null;
		if (actor.Alive && actor.Shielded && (!actor.IsPlayer || CFZombieThirdPerson.IsViewing(actor)) && actor.ZombieStage != null && !actor.ZombieStage.resource.StartsWith("DemonTerminator"))
		{
			string resource = actor.ZombieStage.resource;
			text = ((resource == "Terminator") ? "Zforce_N_Termi_Shield" : ((resource == "GrandTerminator") ? "Zforce_N_GrandTerminator_Shield" : "3rd_nano_terminator_common_shield"));
			if (CFZombieWorldFx.Find(text) == null)
			{
				text = null;
			}
		}
		if (text != nativeName)
		{
			if ((bool)nativeEffect)
			{
				Object.Destroy(nativeEffect);
			}
			nativeName = text;
			nativeEffect = ((text != null) ? CFZombieWorldFx.Play(actor, text, actor.transform.position, 0f, repeat: true, actor.transform) : null);
		}
		if ((bool)nativeEffect)
		{
			if ((bool)effect)
			{
				Object.Destroy(effect);
			}
			effect = null;
			prefab = null;
			return;
		}
		object obj;
		if ((bool)native && actor.Alive && actor.Shielded && (!actor.IsPlayer || CFZombieThirdPerson.IsViewing(actor)))
		{
			CFZombieStage zombieStage = actor.ZombieStage;
			if (zombieStage == null || !zombieStage.resource.StartsWith("DemonTerminator"))
			{
				obj = ((actor.Role == CFNanoRole.MasterTerminator) ? native.masterShield : ((actor.Role == CFNanoRole.Terminator) ? native.termShield : native.supplyShield));
				goto IL_022e;
			}
		}
		obj = null;
		goto IL_022e;
		IL_022e:
		GameObject gameObject = (GameObject)obj;
		if (prefab != gameObject)
		{
			if ((bool)effect)
			{
				Object.Destroy(effect);
			}
			prefab = gameObject;
			if ((bool)prefab)
			{
				effect = Object.Instantiate(prefab, actor.Mode.transform, worldPositionStays: false);
				effect.name = "Native timed shield - " + actor.name;
			}
		}
		if ((bool)effect)
		{
			effect.transform.position = actor.transform.position + Vector3.up * 1.4f;
			effect.transform.rotation = actor.transform.rotation;
		}
	}

	private void OnDisable()
	{
		if ((bool)nativeEffect)
		{
			Object.Destroy(nativeEffect);
		}
		nativeEffect = null;
		nativeName = null;
		if ((bool)effect)
		{
			Object.Destroy(effect);
		}
		effect = null;
		prefab = null;
	}
}
