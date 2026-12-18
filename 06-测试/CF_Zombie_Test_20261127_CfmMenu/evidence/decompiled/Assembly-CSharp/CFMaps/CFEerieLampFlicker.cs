using System;
using UnityEngine;

namespace CFMaps;

[DisallowMultipleComponent]
public sealed class CFEerieLampFlicker : MonoBehaviour
{
	public Light[] fixtures = Array.Empty<Light>();

	public float[] baseline = Array.Empty<float>();

	private float next;

	private void OnEnable()
	{
		if (baseline.Length != fixtures.Length)
		{
			baseline = new float[fixtures.Length];
			for (int i = 0; i < fixtures.Length; i++)
			{
				baseline[i] = (fixtures[i] ? fixtures[i].intensity : 0f);
			}
		}
	}

	private void Update()
	{
		if (Time.unscaledTime < next)
		{
			return;
		}
		next = Time.unscaledTime + 0.08f;
		for (int i = 0; i < fixtures.Length; i++)
		{
			Light light = fixtures[i];
			if ((bool)light)
			{
				float num = Time.time + (float)i * 4.73f;
				float t = Mathf.PerlinNoise((float)i * 2.37f, num * 0.62f);
				float num2 = ((Mathf.Repeat(num, 15.7f) < 0.45f) ? 0.7f : 1f);
				light.intensity = baseline[i] * Mathf.Lerp(0.88f, 1.04f, t) * num2;
			}
		}
	}

	private void OnDisable()
	{
		for (int i = 0; i < fixtures.Length && i < baseline.Length; i++)
		{
			if ((bool)fixtures[i])
			{
				fixtures[i].intensity = baseline[i];
			}
		}
	}
}
