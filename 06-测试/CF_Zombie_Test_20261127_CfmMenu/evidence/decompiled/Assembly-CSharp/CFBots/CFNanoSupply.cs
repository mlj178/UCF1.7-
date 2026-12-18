using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNanoSupply : MonoBehaviour
{
	public CFNanoMode Mode;

	private Vector3 floor;

	private GameObject model;

	private float born;

	private bool picked;

	public bool Red { get; private set; }

	public bool Landed { get; private set; }

	public void Initialize(CFNanoMode mode, bool red, Vector3 target)
	{
		Mode = mode;
		Red = red;
		born = Time.time;
		GameObject gameObject = ((!mode.Native) ? null : (red ? mode.Native.zombieSupply : mode.Native.humanSupply));
		if ((bool)gameObject)
		{
			model = Object.Instantiate(gameObject, base.transform, worldPositionStays: false);
			Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].gameObject.layer = 2;
			}
		}
		else
		{
			model = GameObject.CreatePrimitive(PrimitiveType.Cube);
			model.transform.SetParent(base.transform, worldPositionStays: false);
			model.transform.localScale = Vector3.one * 0.6f;
			Object.Destroy(model.GetComponent<Collider>());
		}
		float num = (from r in model.GetComponentsInChildren<Renderer>()
			select r.bounds).Aggregate(delegate(Bounds a, Bounds b)
		{
			a.Encapsulate(b);
			return a;
		}).min.y - base.transform.position.y;
		Vector3 vector = target;
		if (Physics.Raycast(target + Vector3.up * 2f, Vector3.down, out var hitInfo, 8f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			vector = hitInfo.point;
		}
		floor = vector + Vector3.up * (0.015f - num);
	}

	private void Update()
	{
		if (!Mode || !Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			if (!Landed)
			{
				base.transform.position = Vector3.MoveTowards(base.transform.position, floor, Time.deltaTime * 3f);
				Landed = Vector3.Distance(base.transform.position, floor) < 0.01f;
			}
			if (Landed && !picked)
			{
				CFNanoActor cFNanoActor = Mode.Actors.FirstOrDefault((CFNanoActor a) => (bool)a && a.Alive && a.Zombie == Red && Vector3.Distance(a.transform.position, base.transform.position) < 1.8f);
				if ((bool)cFNanoActor)
				{
					Pick(cFNanoActor);
				}
				if (Time.time > born + 60f)
				{
					Object.Destroy(base.gameObject);
				}
			}
		}
	}

	public bool Pick(CFNanoActor actor)
	{
		if (picked || !actor || actor.Zombie != Red || !actor.Alive)
		{
			return false;
		}
		picked = true;
		if (Mode.config.originalRules)
		{
			Mode.UnityRules.Pickup(actor);
			if ((bool)Mode.Native)
			{
				actor.PlaySound(Mode.Native.pickup, 0.8f);
			}
			Mode.Supplies.Remove(this);
			Object.Destroy(base.gameObject);
			return true;
		}
		if (Red)
		{
			actor.MaxHP += 1500f;
			actor.HP = actor.MaxHP;
			if (actor.ZombieStage != null)
			{
				actor.ZombieRuntime?.Evolve();
			}
			else
			{
				actor.Level = Mathf.Min(3, actor.Level + 1);
			}
			actor.ShieldUntil = Time.time + 5f;
			actor.RefreshModel();
			actor.SyncHealth();
		}
		else
		{
			if (actor.Role == CFNanoRole.Soldier)
			{
				actor.GiveHeavyWeapon((Random.value < 0.5f) ? Mode.assets.gatling : Mode.assets.launcher);
			}
			actor.BotReserve = 600;
			actor.InfiniteAmmoUntil = Time.time + 15f;
			actor.DamageBonusUntil = Time.time + 30f;
			if ((bool)actor.Player)
			{
				WeaponController component = actor.Player.GetComponent<WeaponController>();
				if ((bool)component.Id)
				{
					component.Id.bulletsLeftInMagazine = component.Id.weapon.magazineSize;
					component.Id.totalBullets = component.Id.weapon.magazineSize * 6;
				}
			}
			if (actor.Role == CFNanoRole.Hero)
			{
				actor.HP = Mathf.Min(actor.MaxHP, actor.HP + 1500f);
				actor.SyncHealth();
			}
		}
		if ((bool)Mode.Native)
		{
			actor.PlaySound(Mode.Native.pickup, 0.8f);
			if (Red)
			{
				actor.PlaySound(Mode.Native.heal, 0.7f);
				actor.PlaySound((actor.Level >= 3) ? Mode.Native.evolve3 : Mode.Native.evolve2, 0.65f);
				if (!actor.GetComponent<CFNanoNativeShield>())
				{
					actor.gameObject.AddComponent<CFNanoNativeShield>();
				}
			}
		}
		CFNanoFX.Pulse(actor, Red ? Color.red : Color.yellow);
		if (actor.IsPlayer)
		{
			Mode.Notify(Red ? "TIẾN HÓA • HỒI MÁU • KHIÊN 5 GIÂY" : "TIẾP TẾ • ĐẠN VÔ HẠN 15 GIÂY • TĂNG SÁT THƯƠNG", 3f);
		}
		Mode.Supplies.Remove(this);
		Object.Destroy(base.gameObject);
		return true;
	}

	private void OnDestroy()
	{
		if ((bool)Mode)
		{
			Mode.Supplies.Remove(this);
		}
	}
}
