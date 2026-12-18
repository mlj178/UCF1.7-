using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

public sealed class CFSaviorProjectileTrail : MonoBehaviour
{
	private ParticleSystem particles;

	public void Initialize(Material material)
	{
		GameObject gameObject = new GameObject("CF Savior grenade smoke trail");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		particles = gameObject.AddComponent<ParticleSystem>();
		particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particles.main;
		main.loop = true;
		main.startLifetime = 0.28f;
		main.startSpeed = 0f;
		main.startSize = 0.11f;
		main.startColor = new Color(0.55f, 0.55f, 0.55f, 0.15f);
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.maxParticles = 48;
		ParticleSystem.EmissionModule emission = particles.emission;
		emission.rateOverTime = 24f;
		ParticleSystem.ShapeModule shape = particles.shape;
		shape.enabled = false;
		ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
		colorOverLifetime.enabled = true;
		Gradient gradient = new Gradient();
		gradient.SetKeys(new GradientColorKey[2]
		{
			new GradientColorKey(Color.white, 0f),
			new GradientColorKey(Color.white, 1f)
		}, new GradientAlphaKey[2]
		{
			new GradientAlphaKey(0.7f, 0f),
			new GradientAlphaKey(0f, 1f)
		});
		colorOverLifetime.color = gradient;
		ParticleSystemRenderer component = particles.GetComponent<ParticleSystemRenderer>();
		component.sharedMaterial = material;
		component.shadowCastingMode = ShadowCastingMode.Off;
		particles.Play();
	}

	public void Finish()
	{
		if ((bool)particles)
		{
			particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
			particles.transform.SetParent(null, worldPositionStays: true);
			Object.Destroy(particles.gameObject, 0.35f);
			particles = null;
		}
	}
}
