using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

namespace CFBots;

public class CFNanoFireball : MonoBehaviour
{
	private float power = 1f;

	private bool daji;

	private string impactEffect;

	private CFNanoActor owner;

	private Vector3 direction;

	private float until;

	private static readonly Dictionary<CFNanoActor, float> ready = new Dictionary<CFNanoActor, float>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		ready.Clear();
	}

	public static bool TryFire(CFNanoActor actor, CFNanoActor target = null, float charge = 1f, float yaw = 0f)
	{
		if (!CFNanoBotControls.AttacksAllowed(actor))
		{
			return false;
		}
		if (!actor || !actor.Alive || ((actor.ZombieStage != null) ? (actor.ZombieStage.skillId != 80) : (actor.Role != CFNanoRole.MasterTerminator)) || !actor.Mode.Fighting || PauseMenu.isPaused)
		{
			goto IL_00a7;
		}
		bool num;
		if (actor.ZombieStage == null)
		{
			if (ready.TryGetValue(actor, out var value))
			{
				num = Time.time < value;
				goto IL_00a5;
			}
		}
		else if ((bool)actor.ZombieRuntime)
		{
			num = actor.ZombieRuntime.Cooldown(0) > 0f;
			goto IL_00a5;
		}
		goto IL_00a9;
		IL_0180:
		GameObject obj = new GameObject();
		goto IL_0185;
		IL_00a5:
		if (num)
		{
			goto IL_00a7;
		}
		goto IL_00a9;
		IL_00a9:
		if (actor.ZombieStage == null)
		{
			ready[actor] = Time.time + 10f;
		}
		if (Mathf.Approximately(yaw, 0f) && (bool)actor.Visual)
		{
			actor.Visual.PlayAction("heavy", 0, CFNanoMelee.Rate(actor, heavy: true));
		}
		CFNanoNativeAssets native = actor.Mode.Native;
		object obj2;
		if (!(actor.ZombieStage?.resource == "EvilTerminator_Daji"))
		{
			CFZombieStage zombieStage = actor.ZombieStage;
			obj2 = ((zombieStage != null && zombieStage.resource.StartsWith("EvilTerminator")) ? "3rd_n_evil_master_terminator_projectile" : null);
		}
		else
		{
			obj2 = "3rd_n_evil_terminator_daji_sphere_proj";
		}
		string text = (string)obj2;
		int num2;
		if (text != null)
		{
			num2 = ((CFZombieWorldFx.Find(text) != null) ? 1 : 0);
			if (num2 != 0)
			{
				goto IL_0180;
			}
		}
		else
		{
			num2 = 0;
		}
		if ((bool)native && (bool)native.fireballFx)
		{
			goto IL_0180;
		}
		obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
		goto IL_0185;
		IL_00a7:
		return false;
		IL_0185:
		GameObject gameObject = obj;
		gameObject.name = "Master Terminator fireball";
		Object.Destroy(gameObject.GetComponent<Collider>());
		gameObject.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = CFZombieWorldFx.ProjectileOrigin(actor, target ? (target.AimPoint - actor.ProjectileEye).normalized : (actor.Player ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward));
		gameObject.transform.localScale = Vector3.one * 1.3f;
		if (num2 != 0)
		{
			gameObject.transform.localScale = Vector3.one;
			CFZombieWorldFx.Play(actor, text, gameObject.transform.position, 10f, repeat: true, gameObject.transform);
		}
		else if ((bool)native && (bool)native.fireballFx)
		{
			Object.Instantiate(native.fireballFx, gameObject.transform, worldPositionStays: false).transform.localPosition = Vector3.zero;
		}
		else
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
			material.SetTexture("_BaseMap", actor.Mode.assets.fireball);
			material.SetColor("_BaseColor", Color.white);
			material.SetFloat("_Surface", 1f);
			material.SetFloat("_Cull", 0f);
			material.SetFloat("_SrcBlend", 5f);
			material.SetFloat("_DstBlend", 1f);
			material.SetFloat("_ZWrite", 0f);
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.renderQueue = 3000;
			gameObject.GetComponent<Renderer>().material = material;
			gameObject.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
		}
		if (Mathf.Approximately(yaw, 0f))
		{
			actor.PlaySound(actor.Mode.assets.fireballSound, 0.75f);
		}
		CFNanoFireball cFNanoFireball = gameObject.AddComponent<CFNanoFireball>();
		cFNanoFireball.power = Mathf.Clamp01(charge);
		cFNanoFireball.daji = actor.ZombieStage?.resource == "EvilTerminator_Daji";
		gameObject.transform.localScale *= Mathf.Lerp(0.7f, 1.2f, cFNanoFireball.power);
		cFNanoFireball.owner = actor;
		cFNanoFireball.impactEffect = ((actor.ZombieStage?.resource == "EvilTerminator_Daji") ? "3rd_n_evil_terminator_daji_hit" : null);
		cFNanoFireball.direction = (target ? (target.AimPoint - gameObject.transform.position).normalized : (actor.Player ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward));
		cFNanoFireball.direction = Quaternion.AngleAxis(yaw, Vector3.up) * cFNanoFireball.direction;
		cFNanoFireball.until = Time.time + 10f;
		if (actor.NanoType == 65 && Mathf.Approximately(yaw, 0f))
		{
			TryFire(actor, target, charge, -15f);
			TryFire(actor, target, charge, 15f);
		}
		return true;
	}

	private void Update()
	{
		if (!owner || !owner.Mode.Fighting || Time.time > until)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			Camera mainCamera = owner.Mode.PlayerActor.Player.GetComponent<WeaponController>().MainCamera;
			base.transform.rotation = (owner.Mode.Native ? Quaternion.LookRotation(direction) : Quaternion.LookRotation(base.transform.position - mainCamera.transform.position));
			float num = 12.5f * Time.deltaTime;
			foreach (RaycastHit item in from h in Physics.SphereCastAll(base.transform.position, 0.28f, direction, num, -69, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoActor cFNanoActor = item.collider.GetComponent<CFNanoHitbox>()?.actor ?? item.collider.GetComponentInParent<CFNanoActor>();
				if (!cFNanoActor || !cFNanoActor.Zombie)
				{
					Explode(item.point);
					return;
				}
			}
			base.transform.position += direction * num;
		}
	}

	private void ApplyImpact(CFNanoActor target)
	{
		if (target.Role != CFNanoRole.Soldier)
		{
			target.Hurt(daji ? Mathf.Lerp(750f, 2300f, power) : Mathf.Lerp(1500f, 4000f, power), owner, knife: false, head: false);
		}
		else if (CFNanoBotControls.DamageAllowed(target, owner) && !(Time.time < target.InvulnerableUntil))
		{
			target.NanoArmor = false;
			if (daji)
			{
				CFDajiBurn.Apply(target, owner);
			}
			else
			{
				target.Hurt(Mathf.Max(target.HP, target.MaxHP) + 1f, owner, knife: false, head: false, null, CFNanoDamageStyle.Normal, infectSoldier: false);
			}
		}
	}

	private void OnDestroy()
	{
		Renderer component = GetComponent<Renderer>();
		if ((bool)component && (bool)component.sharedMaterial)
		{
			Object.Destroy(component.sharedMaterial);
		}
	}

	private void Explode(Vector3 point)
	{
		foreach (CFNanoActor item in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.transform.position, point) < (daji ? 2.7f : 3f) * (1f + 0.5f * (float)Mathf.Clamp(Mathf.CeilToInt(power * 3f), 1, 3))))
		{
			if (!Physics.Linecast(point, item.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				ApplyImpact(item);
			}
		}
		if (impactEffect != null && CFZombieWorldFx.Find(impactEffect) != null)
		{
			CFZombieWorldFx.Play(owner, impactEffect, point);
		}
		else if ((bool)owner.Mode.Native && (bool)owner.Mode.Native.fireballImpact)
		{
			CFNanoFX.NativeBurst(owner.Mode, owner.Mode.Native.fireballImpact, point, 1.5f);
		}
		else
		{
			CFNanoFX.PulseAt(owner.Mode, point, new Color(1f, 0.25f, 0.02f));
		}
		Object.Destroy(base.gameObject);
	}
}
