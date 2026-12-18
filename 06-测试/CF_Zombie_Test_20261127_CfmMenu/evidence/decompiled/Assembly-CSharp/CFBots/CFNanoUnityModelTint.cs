using System.Linq;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1980)]
public sealed class CFNanoUnityModelTint : MonoBehaviour
{
	public CFNanoActor actor;

	public bool pulse;

	private Renderer[] renderers;

	private Color[] bases;

	private MaterialPropertyBlock block;

	private void Start()
	{
		renderers = (from r in GetComponentsInChildren<Renderer>(includeInactive: true)
			where !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !r.GetComponentInParent<CFNanoUnityEffectTag>() && !r.GetComponentInParent<CFHeroFxPlayback>()
			select r).ToArray();
		bases = renderers.Select((Renderer r) => (!r.sharedMaterial || !r.sharedMaterial.HasProperty("_BaseColor")) ? ((!r.sharedMaterial || !r.sharedMaterial.HasProperty("_Color")) ? Color.white : r.sharedMaterial.GetColor("_Color")) : r.sharedMaterial.GetColor("_BaseColor")).ToArray();
		block = new MaterialPropertyBlock();
	}

	private void LateUpdate()
	{
		if (renderers == null)
		{
			return;
		}
		bool flag = !pulse || ((bool)actor && (actor.Mode.GetComponent<CFNanoUnityAbsorb>()?.Busy(actor) ?? false));
		float num = ((!flag) ? 1f : (pulse ? (1f - (Mathf.Sin(Time.time * 4f) + 1f) * 0.5f) : (8f / 51f)));
		for (int i = 0; i < renderers.Length; i++)
		{
			Renderer renderer = renderers[i];
			if ((bool)renderer)
			{
				renderer.GetPropertyBlock(block);
				Color value = bases[i];
				value.r *= num;
				value.g *= num;
				value.b *= num;
				value.a *= CFNanoUnityRules.ViewAlpha(actor, pulse);
				block.SetColor("_BaseColor", value);
				block.SetColor("_Color", value);
				renderer.SetPropertyBlock(block);
			}
		}
		if (pulse && !flag)
		{
			Object.Destroy(this);
		}
	}
}
