using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

public sealed class CFSaviorWeaponFx : MonoBehaviour
{
	private CFNativeWeaponPlayer native;

	private Action pending;

	private float started;

	private bool sequence;

	private int variant;

	private int lastMuzzleFrame = -1;

	private CFHeroFxPlayback currentMuzzle;

	public float MuzzleScale = 2f;

	public int RifleFlashes { get; private set; }

	public int GrenadeReleases { get; private set; }

	public bool SecondaryBusy => sequence;

	private void OnEnable()
	{
		native = GetComponent<CFNativeWeaponPlayer>();
		if ((bool)native)
		{
			native.AnimationCycleStarted += Cycle;
		}
		CFMuzzleFlash[] componentsInChildren = GetComponentsInChildren<CFMuzzleFlash>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
	}

	private void OnDisable()
	{
		if ((bool)native)
		{
			native.AnimationCycleStarted -= Cycle;
		}
		pending = null;
		sequence = false;
	}

	public bool QueueSecondary(Action release)
	{
		if (sequence || release == null)
		{
			return false;
		}
		pending = release;
		sequence = true;
		started = Time.time;
		return true;
	}

	public bool PrimaryShot()
	{
		if (sequence || lastMuzzleFrame == Time.frameCount)
		{
			return true;
		}
		lastMuzzleFrame = Time.frameCount;
		string[] array = new string[3] { "PV_muz_handguns_M4", "PV_muz_handguns_M4_1", "PV_muz_handguns_M4_2" };
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(array[variant++ % 3]);
		if (cFHeroFxTimeline == null)
		{
			return false;
		}
		if ((bool)currentMuzzle)
		{
			currentMuzzle.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(currentMuzzle.gameObject);
		}
		CFHeroFxPlayback cFHeroFxPlayback = (currentMuzzle = CFHeroFxPlayback.Play(cFHeroFxTimeline, base.transform));
		if ((bool)cFHeroFxPlayback)
		{
			cFHeroFxPlayback.transform.localScale = Vector3.one * MuzzleScale;
		}
		RifleFlashes++;
		if (RifleFlashes % 4 == 1)
		{
			SmokePuff();
		}
		return true;
	}

	public void LauncherShot()
	{
		if (lastMuzzleFrame != Time.frameCount)
		{
			lastMuzzleFrame = Time.frameCount;
			if ((bool)currentMuzzle)
			{
				currentMuzzle.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(currentMuzzle.gameObject);
			}
			CFHeroFxPlayback cFHeroFxPlayback = (currentMuzzle = CFHeroFxPlayback.Play(CFHeroFxLibrary.Load()?.Find("PV_muz_handguns_Stray"), base.transform));
			if ((bool)cFHeroFxPlayback)
			{
				cFHeroFxPlayback.transform.localScale = Vector3.one * MuzzleScale;
			}
			GrenadeReleases++;
			SmokePuff();
		}
	}

	private void Cycle(string name)
	{
		if (sequence)
		{
			if (name.Equals("fire_A", StringComparison.OrdinalIgnoreCase) && pending != null)
			{
				Action action = pending;
				pending = null;
				LauncherShot();
				action();
				Debug.Log("[CF Savior FX] Grenade released on native fire_A; sequence=" + GrenadeReleases);
			}
			if (name.StartsWith("idle", StringComparison.OrdinalIgnoreCase))
			{
				pending = null;
				sequence = false;
			}
		}
	}

	private void Update()
	{
		if (sequence && Time.time - started > 5f)
		{
			pending = null;
			sequence = false;
		}
	}

	private void SmokePuff()
	{
		CFClassicHeroFxAssets cFClassicHeroFxAssets = CFClassicHeroFxAssets.Load();
		if ((bool)cFClassicHeroFxAssets && (bool)cFClassicHeroFxAssets.smoke)
		{
			Transform transform = GetComponent<CFMuzzleFlash>()?.muzzle;
			if ((bool)transform)
			{
				GameObject gameObject = new GameObject("CF Savior muzzle smoke");
				gameObject.layer = base.gameObject.layer;
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.position = transform.position;
				ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
				particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				ParticleSystem.MainModule main = particleSystem.main;
				main.loop = false;
				main.duration = 0.15f;
				main.startLifetime = 0.18f;
				main.startSpeed = 0.015f;
				main.startSize = 0.025f;
				main.startColor = new Color(0.6f, 0.6f, 0.6f, 0.12f);
				main.simulationSpace = ParticleSystemSimulationSpace.World;
				ParticleSystem.EmissionModule emission = particleSystem.emission;
				emission.rateOverTime = 0f;
				emission.SetBursts(new ParticleSystem.Burst[1]
				{
					new ParticleSystem.Burst(0f, 3)
				});
				ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
				component.sharedMaterial = cFClassicHeroFxAssets.smoke;
				component.shadowCastingMode = ShadowCastingMode.Off;
				particleSystem.Play();
				UnityEngine.Object.Destroy(gameObject, 0.4f);
			}
		}
	}

	public static void World(CFNanoActor actor, bool launcher)
	{
		if (!actor || actor.IsPlayer || !actor.Visual)
		{
			return;
		}
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(launcher ? "3rd_Stray" : "3rd_Lifle_Gun");
		if (cFHeroFxTimeline != null)
		{
			Transform transform = Array.Find(actor.Visual.GetComponentsInChildren<Transform>(), (Transform t) => t.name.Equals("gunfire", StringComparison.OrdinalIgnoreCase) || t.name.Equals("Socket_gunfire", StringComparison.OrdinalIgnoreCase));
			GameObject gameObject = new GameObject("CF Savior world muzzle");
			gameObject.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
			gameObject.transform.SetPositionAndRotation(transform ? transform.position : actor.Eye, transform ? transform.rotation : actor.transform.rotation);
			CFHeroFxKey[] keys = Array.ConvertAll(cFHeroFxTimeline.keys, delegate(CFHeroFxKey k)
			{
				CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
				cFHeroFxKey.positionMode = 1;
				cFHeroFxKey.attach = "";
				return cFHeroFxKey;
			});
			CFHeroFxPlayback.Play(new CFHeroFxTimeline
			{
				name = cFHeroFxTimeline.name,
				source = cFHeroFxTimeline.source,
				duration = cFHeroFxTimeline.duration,
				keys = keys
			}, gameObject.transform);
			UnityEngine.Object.Destroy(gameObject, cFHeroFxTimeline.duration + 0.6f);
		}
	}

	public static void AddProjectileTrail(GameObject projectile)
	{
		CFHeroGrenadeTrail.Add(projectile);
		CFClassicHeroFxAssets cFClassicHeroFxAssets = CFClassicHeroFxAssets.Load();
		if ((bool)cFClassicHeroFxAssets && (bool)cFClassicHeroFxAssets.smoke)
		{
			projectile.AddComponent<CFSaviorProjectileTrail>().Initialize(cFClassicHeroFxAssets.smoke);
		}
	}
}
