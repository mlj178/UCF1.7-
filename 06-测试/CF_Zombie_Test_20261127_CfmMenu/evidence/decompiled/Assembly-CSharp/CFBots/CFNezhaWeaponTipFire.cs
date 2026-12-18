using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1610)]
public sealed class CFNezhaWeaponTipFire : MonoBehaviour
{
	private CFHeroFxPlayback flame;

	private CFHeroFxKey visualKey;

	private ParticleSystem particles;

	private float peakSize;

	public CFHeroFxPlayback Flame => flame;

	private void OnEnable()
	{
		if ((bool)flame)
		{
			return;
		}
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find("pv_n_hero_nezha_spear_fire_idle");
		if (cFHeroFxTimeline == null)
		{
			return;
		}
		CFHeroFxKey cFHeroFxKey = CFNezhaFxPresentation.Adapt(cFHeroFxTimeline).keys.FirstOrDefault((CFHeroFxKey k) => k.kind == "ParticleSystem" && (bool)k.material && (bool)k.material.GetTexture("_BaseMap") && k.material.GetTexture("_BaseMap").name.IndexOf("fire_21", StringComparison.OrdinalIgnoreCase) >= 0);
		if (cFHeroFxKey != null)
		{
			CFHeroFxKey cFHeroFxKey2 = cFHeroFxKey.PresentationCopy();
			cFHeroFxKey2.start = 0f;
			cFHeroFxKey2.end = 86400f;
			cFHeroFxKey2.count = 1;
			cFHeroFxKey2.interval = 0.08f;
			cFHeroFxKey2.radius = 0.18f;
			cFHeroFxKey2.innerRadius = 0.04f;
			cFHeroFxKey2.offset = Vector3.zero;
			cFHeroFxKey2.lifeMin = 0.22f;
			cFHeroFxKey2.lifeMax = 0.3f;
			cFHeroFxKey2.particlesMoveWithSystem = true;
			cFHeroFxKey2.follow = true;
			Keyframe[] keys = cFHeroFxKey2.sizes.keys;
			for (int num = 0; num < keys.Length; num++)
			{
				Keyframe keyframe = keys[num];
				keyframe.value *= 1f;
				keyframe.inTangent *= 1f;
				keyframe.outTangent *= 1f;
				keys[num] = keyframe;
			}
			cFHeroFxKey2.sizes = new AnimationCurve(keys);
			visualKey = cFHeroFxKey2;
			peakSize = Mathf.Max(0.001f, keys.Max((Keyframe k) => k.value));
			flame = CFHeroFxPlayback.Play(new CFHeroFxTimeline
			{
				name = "CF Nezha spear-head flame",
				duration = 86400f,
				presentationAdapted = true,
				keys = new CFHeroFxKey[1] { cFHeroFxKey2 }
			}, base.transform);
			particles = flame.GetComponentInChildren<ParticleSystem>();
		}
	}

	private void LateUpdate()
	{
		if ((bool)flame)
		{
			flame.Advance(0f);
			Camera componentInParent = GetComponentInParent<Camera>();
			if ((bool)componentInParent && (bool)particles)
			{
				float num = Mathf.Max(0.001f, componentInParent.transform.InverseTransformPoint(particles.transform.position).z);
				float num2 = 2f * num * Mathf.Tan(componentInParent.fieldOfView * (MathF.PI / 180f) * 0.5f) * 0.08f;
				ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
				sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(Mathf.Min(1f, num2 / (0.04f * peakSize)), visualKey.sizes);
			}
		}
	}

	private void OnDisable()
	{
		if ((bool)flame)
		{
			flame.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(flame.gameObject);
		}
		flame = null;
	}
}
