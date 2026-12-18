using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFViperFakeBox : MonoBehaviour
{
	public bool Evil;

	private CFNanoActor owner;

	private float born;

	private bool picked;

	public static float EvilChance(int type)
	{
		if (type != 81)
		{
			return 0.15f;
		}
		return 0.3f;
	}

	public static CFViperFakeBox Spawn(CFNanoActor owner, Vector3 point)
	{
		if (!owner || !(owner.Mode.Native?.humanSupply))
		{
			return null;
		}
		GameObject gameObject = new GameObject("CFQQ Viper fake supply box");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = point;
		CFViperFakeBox cFViperFakeBox = gameObject.AddComponent<CFViperFakeBox>();
		cFViperFakeBox.owner = owner;
		cFViperFakeBox.Evil = Random.value < EvilChance(owner.NanoType);
		cFViperFakeBox.born = Time.time;
		CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find(cFViperFakeBox.Evil ? "n_nano_obj_fake_evilcube" : "n_nano_obj_fake_supplycube");
		if (cFHeroFxTimeline != null)
		{
			CFHeroFxPlayback.Play(cFHeroFxTimeline, gameObject.transform, loop: true);
		}
		else
		{
			Collider[] componentsInChildren = Object.Instantiate((cFViperFakeBox.Evil && (bool)owner.Mode.Native.zombieSupply) ? owner.Mode.Native.zombieSupply : owner.Mode.Native.humanSupply, gameObject.transform, worldPositionStays: false).GetComponentsInChildren<Collider>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Object.Destroy(componentsInChildren[i]);
			}
		}
		CFZombieWorldFx.Play(owner, "3rd_n_viper_terminator_fakebox_cast", point);
		return cFViperFakeBox;
	}

	private void Update()
	{
		if (!owner || !owner.Mode || !owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else if (!PauseMenu.isPaused && !picked)
		{
			CFNanoActor cFNanoActor = owner.Mode.Actors.FirstOrDefault((CFNanoActor a) => (bool)a && a.Alive && (!Evil || Eligible(a)) && (a != owner || Time.time - born > 2f) && Vector3.Distance(a.transform.position, base.transform.position) < 1.3f);
			if ((bool)cFNanoActor)
			{
				Pick(cFNanoActor);
			}
		}
	}

	private static bool Eligible(CFNanoActor actor)
	{
		if ((bool)actor && actor.Zombie)
		{
			if (actor.Role != CFNanoRole.Terminator)
			{
				if (actor.Role == CFNanoRole.NanoGhost && actor.Level >= 3)
				{
					if (actor.ZombieStage != null)
					{
						return !actor.ZombieStage.resource.Contains("Terminator");
					}
					return true;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public bool Pick(CFNanoActor actor)
	{
		if (picked || !actor || !actor.Alive || (Evil && !Eligible(actor)))
		{
			return false;
		}
		picked = true;
		if (Evil)
		{
			actor.ZombieRuntime?.GainSupplyEvolution(5);
			CFZombieCatalog cFZombieCatalog = CFZombieCatalog.Load();
			if (actor.IsPlayer)
			{
				actor.Mode.GetComponent<CFZombieSelection>().OpenMasterChoice(grantedByBox: true);
			}
			else
			{
				actor.Transform(CFNanoRole.MasterTerminator, 0, -1, cFZombieCatalog.MasterChoices[Random.Range(0, cFZombieCatalog.MasterChoices.Length)]);
			}
		}
		else if (actor.Zombie)
		{
			actor.ZombieRuntime?.GainSupplyEvolution(1);
			actor.MaxHP += 1000f;
			actor.HP = Mathf.Min(actor.MaxHP, actor.HP + 1000f);
			actor.SyncHealth();
		}
		else
		{
			(actor.GetComponent<CFViperConfusion>() ?? actor.gameObject.AddComponent<CFViperConfusion>()).Apply(2f);
		}
		Object.Destroy(base.gameObject);
		return true;
	}
}
