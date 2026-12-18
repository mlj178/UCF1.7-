using UnityEngine;

namespace CFBots;

public static class CFNanoFX
{
	private static Material material;

	public static GameObject NativeBurst(CFNanoMode mode, GameObject prefab, Vector3 point, float seconds)
	{
		if (!mode || !prefab)
		{
			return null;
		}
		GameObject gameObject = Object.Instantiate(prefab, mode.transform, worldPositionStays: false);
		gameObject.transform.position = point;
		Object.Destroy(gameObject, seconds);
		return gameObject;
	}

	public static void Pulse(CFNanoActor actor, Color color)
	{
		if ((!actor || !actor.Mode || !actor.Mode.Native) && (bool)actor)
		{
			PulseAt(actor.Mode, actor.transform.position + Vector3.up * 1.25f, color);
		}
	}

	public static void PulseAt(CFNanoMode mode, Vector3 point, Color color)
	{
		if ((bool)mode && (bool)mode.assets.spark)
		{
			GameObject gameObject = new GameObject("Nano source transformation / skill FX");
			gameObject.transform.SetParent(mode.transform, worldPositionStays: false);
			gameObject.transform.position = point;
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.loop = false;
			main.duration = 0.65f;
			main.startLifetime = 0.55f;
			main.startSpeed = 2.3f;
			main.startSize = 0.45f;
			main.startColor = color;
			main.maxParticles = 48;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, 24)
			});
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.5f;
			if (!material)
			{
				material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
				material.SetTexture("_BaseMap", mode.assets.spark);
				material.SetFloat("_Surface", 1f);
				material.SetFloat("_Blend", 2f);
				material.SetFloat("_SrcBlend", 5f);
				material.SetFloat("_DstBlend", 1f);
				material.SetFloat("_ZWrite", 0f);
				material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				material.renderQueue = 3000;
			}
			particleSystem.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
			particleSystem.Play();
			Object.Destroy(gameObject, 1.2f);
		}
	}
}
