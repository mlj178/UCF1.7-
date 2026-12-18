using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

public sealed class CFHeroGrenadeTrail : MonoBehaviour
{
	private TrailRenderer ribbon;

	private static Material material;

	public static CFHeroGrenadeTrail Add(GameObject projectile, bool cold = false)
	{
		CFHeroGrenadeTrail cFHeroGrenadeTrail = projectile.AddComponent<CFHeroGrenadeTrail>();
		cFHeroGrenadeTrail.Build(cold);
		return cFHeroGrenadeTrail;
	}

	private void Build(bool cold)
	{
		if (!material)
		{
			material = new Material(Shader.Find("CF/Nano/ProjectileTrail"))
			{
				name = "CF Hero grenade vapour trail"
			};
			material.renderQueue = 3000;
		}
		GameObject gameObject = new GameObject("CF visible grenade flight trail");
		gameObject.layer = 0;
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		ribbon = gameObject.AddComponent<TrailRenderer>();
		ribbon.sharedMaterial = material;
		ribbon.time = (cold ? 0.9f : 0.65f);
		ribbon.minVertexDistance = 0.025f;
		ribbon.startWidth = (cold ? 0.12f : 0.08f);
		ribbon.endWidth = 0f;
		ribbon.alignment = LineAlignment.View;
		ribbon.shadowCastingMode = ShadowCastingMode.Off;
		Color col = (cold ? new Color(0.5f, 0.82f, 1f, 0.95f) : new Color(0.92f, 0.92f, 0.88f, 0.9f));
		Gradient gradient = new Gradient();
		gradient.SetKeys(new GradientColorKey[2]
		{
			new GradientColorKey(col, 0f),
			new GradientColorKey(col, 1f)
		}, new GradientAlphaKey[2]
		{
			new GradientAlphaKey(col.a, 0f),
			new GradientAlphaKey(0f, 1f)
		});
		ribbon.colorGradient = gradient;
		ribbon.AddPosition(base.transform.position - base.transform.forward * 0.15f);
		ribbon.AddPosition(base.transform.position);
	}

	public void Finish()
	{
		if ((bool)ribbon)
		{
			ribbon.emitting = false;
			if (Application.isPlaying && base.gameObject.scene.isLoaded)
			{
				ribbon.transform.SetParent(null, worldPositionStays: true);
				Object.Destroy(ribbon.gameObject, ribbon.time + 0.05f);
			}
			ribbon = null;
		}
	}

	private void OnDestroy()
	{
		Finish();
	}
}
