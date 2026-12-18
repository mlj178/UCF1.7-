using System;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFMechanicArcane : MonoBehaviour
{
	public CFNanoActor owner;

	public Vector3 velocity;

	private float born;

	private bool exploded;

	public int Downgraded { get; private set; }

	private bool UnityRules
	{
		get
		{
			if ((bool)owner)
			{
				CFNanoHeroProfile heroProfile = owner.HeroProfile;
				if (heroProfile == null)
				{
					return false;
				}
				return heroProfile.kind == CFNanoHeroKind.MechanicHero;
			}
			return false;
		}
	}

	public static CFMechanicArcane Throw(CFNanoActor owner, Vector3 eye, Vector3 dir)
	{
		GameObject gameObject = new GameObject("CF Arcane grenade");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = eye + dir * 0.7f;
		CFMechanicArcane cFMechanicArcane = gameObject.AddComponent<CFMechanicArcane>();
		cFMechanicArcane.owner = owner;
		cFMechanicArcane.velocity = ((owner.HeroProfile.kind == CFNanoHeroKind.MechanicHero) ? (Vector3.RotateTowards(dir.normalized, Vector3.up, MathF.PI * 4f / 45f, 0f) * 26.5f) : (dir * 24f));
		cFMechanicArcane.born = Time.time;
		CFSubtletyDagger.SourceFx((owner.HeroProfile.kind == CFNanoHeroKind.MechanicWomanHero) ? "3rd_n_mechanic_woman_hero_arcane_proj" : "3rd_n_mechanic_hero_arcane_projectile", gameObject.transform, loop: true);
		return cFMechanicArcane;
	}

	private void Update()
	{
		if (!owner || !owner.Mode.Fighting)
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			if (UnityRules)
			{
				velocity += Vector3.down * (2.9430003f * Time.deltaTime);
			}
			float maxDistance = velocity.magnitude * Time.deltaTime;
			foreach (RaycastHit item in from h in Physics.RaycastAll(base.transform.position, velocity.normalized, maxDistance, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoActor cFNanoActor = item.collider.GetComponent<CFNanoHitbox>()?.actor;
				if (!(cFNanoActor == owner) && !item.collider.transform.IsChildOf(owner.transform) && (!cFNanoActor || cFNanoActor.Zombie) && ((bool)cFNanoActor || ((1 << item.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0))
				{
					base.transform.position = item.point;
					Detonate();
					return;
				}
			}
			base.transform.position += velocity * Time.deltaTime;
			CFNanoFireball[] array = UnityEngine.Object.FindObjectsByType<CFNanoFireball>();
			foreach (CFNanoFireball cFNanoFireball in array)
			{
				if (Vector3.Distance(cFNanoFireball.transform.position, base.transform.position) < 0.9f)
				{
					UnityEngine.Object.Destroy(cFNanoFireball.gameObject);
					Detonate();
					return;
				}
			}
			if (Time.time - born > (UnityRules ? 1.8f : 3f))
			{
				Detonate();
			}
		}
	}

	public void Detonate()
	{
		if (exploded || !owner)
		{
			return;
		}
		exploded = true;
		GameObject gameObject = new GameObject("CF Arcane explosion");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = base.transform.position;
		CFBladeHeroFx.Play("3rd_n_mechanic_hero_arcane_exp", gameObject.transform);
		UnityEngine.Object.Destroy(gameObject, 5f);
		CFThrownDevice.PlaySoundAt(owner.HeroProfile?.impactSound, base.transform.position);
		CFNanoActor[] array = owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < (float)(UnityRules ? 15 : 5) && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)).ToArray();
		foreach (CFNanoActor cFNanoActor in array)
		{
			CFNanoRole role = cFNanoActor.Role;
			int species = cFNanoActor.Species;
			if (!UnityRules && (role == CFNanoRole.Terminator || role == CFNanoRole.MasterTerminator))
			{
				float hP = cFNanoActor.HP;
				float invulnerableUntil = cFNanoActor.InvulnerableUntil;
				cFNanoActor.Transform(CFNanoRole.NanoGhost, species);
				cFNanoActor.Level = 3;
				cFNanoActor.InfectScore = 4;
				cFNanoActor.HP = Mathf.Min(cFNanoActor.MaxHP, Mathf.Max(1f, hP));
				cFNanoActor.InvulnerableUntil = invulnerableUntil;
				cFNanoActor.RefreshModel();
				cFNanoActor.SyncHealth();
				Downgraded++;
			}
			float num2 = Vector3.Distance(cFNanoActor.AimPoint, base.transform.position);
			cFNanoActor.Hurt(UnityRules ? (Mathf.Max(0f, 1f - num2 * 0.0983f) * 1500f) : 3000f, owner, knife: false, head: false, owner.CurrentWeapon);
			if (UnityRules)
			{
				cFNanoActor.SlowUntil = Time.time + 2f;
			}
			if (!cFNanoActor.Alive)
			{
				cFNanoActor.Level = 1;
				cFNanoActor.InfectScore = 0;
			}
		}
		UnityEngine.Object.Destroy(base.gameObject);
	}
}
