using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

namespace CFBots;

public sealed class CFSourceCameraJitter : MonoBehaviour
{
	private static readonly List<CFSourceCameraJitter> active = new List<CFSourceCameraJitter>();

	private static Camera applied;

	private static Vector3 restore;

	private CFHeroFxKey key;

	private Vector3 origin;

	private float strength;

	public void Initialize(CFHeroFxKey source, Vector3 position)
	{
		key = source;
		origin = position;
		if (active.Count == 0)
		{
			RenderPipelineManager.beginCameraRendering += Begin;
			RenderPipelineManager.endCameraRendering += End;
		}
		active.Add(this);
	}

	public void SetStrength(float value)
	{
		strength = Mathf.Max(0f, value) * 0.01f;
	}

	private static void Begin(ScriptableRenderContext context, Camera camera)
	{
		if (camera != Camera.main || PauseMenu.isPaused)
		{
			return;
		}
		Vector3 zero = Vector3.zero;
		float num = 0f;
		foreach (CFSourceCameraJitter item in active)
		{
			if ((bool)item && item.key.sourceCameraJitter)
			{
				float num2 = Vector3.Distance(camera.transform.position, item.origin);
				float num3 = item.key.jitterInnerRadius * 0.01f;
				float num4 = Mathf.Max(num3 + 0.01f, item.key.jitterOuterRadius * 0.01f);
				if (!(num2 >= num4))
				{
					float num5 = item.strength * ((num2 <= num3) ? 1f : (1f - (num2 - num3) / (num4 - num3)));
					float num6 = Time.time * 95f;
					zero += new Vector3(Mathf.Sin(num6 + 1.3f), Mathf.Sin(num6 * 1.27f + 2.1f), Mathf.Sin(num6 * 0.91f)) * num5;
					num = Mathf.Max(num, num5);
				}
			}
		}
		if (!(num <= 0f))
		{
			restore = camera.transform.position;
			applied = camera;
			camera.transform.position = restore + Vector3.ClampMagnitude(zero, num);
		}
	}

	private static void End(ScriptableRenderContext context, Camera camera)
	{
		if (camera == applied)
		{
			camera.transform.position = restore;
			applied = null;
		}
	}

	private void OnDisable()
	{
		active.Remove(this);
		if (active.Count == 0)
		{
			RenderPipelineManager.beginCameraRendering -= Begin;
			RenderPipelineManager.endCameraRendering -= End;
			if ((bool)applied)
			{
				applied.transform.position = restore;
			}
			applied = null;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		RenderPipelineManager.beginCameraRendering -= Begin;
		RenderPipelineManager.endCameraRendering -= End;
		active.Clear();
		applied = null;
	}
}
