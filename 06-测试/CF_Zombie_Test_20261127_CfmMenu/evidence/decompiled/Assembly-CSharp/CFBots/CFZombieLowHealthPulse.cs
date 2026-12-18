using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(2050)]
public sealed class CFZombieLowHealthPulse : MonoBehaviour
{
	public CFNanoActor actor;

	private Renderer[] surfaces;

	private MaterialPropertyBlock block;

	private bool applied;

	public bool Pulsing
	{
		get
		{
			if ((bool)actor && actor.Alive && actor.Zombie && actor.MaxHP > 0f && actor.HP / actor.MaxHP <= 0.2f)
			{
				return !actor.Hidden;
			}
			return false;
		}
	}

	public float Strength { get; private set; }

	private void Start()
	{
		surfaces = GetComponentsInChildren<Renderer>(includeInactive: true);
		block = new MaterialPropertyBlock();
	}

	private void LateUpdate()
	{
		if (surfaces == null)
		{
			return;
		}
		bool flag = Pulsing && CFNanoUnityRules.ViewAlpha(actor, firstPerson: false) >= 0.99f;
		if (!flag && !applied)
		{
			return;
		}
		Strength = (flag ? ((1f + Mathf.Sin(Time.time * 12f)) * 0.5f) : 0f);
		Renderer[] array = surfaces;
		foreach (Renderer renderer in array)
		{
			if (!renderer || renderer is ParticleSystemRenderer || renderer is TrailRenderer)
			{
				continue;
			}
			Material[] sharedMaterials = renderer.sharedMaterials;
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				Material material = sharedMaterials[j];
				if (!material)
				{
					continue;
				}
				int num = (material.HasProperty("_BaseColor") ? Shader.PropertyToID("_BaseColor") : (material.HasProperty("_Color") ? Shader.PropertyToID("_Color") : (-1)));
				if (num >= 0)
				{
					if (!flag)
					{
						renderer.SetPropertyBlock(null, j);
						continue;
					}
					renderer.GetPropertyBlock(block);
					Color color = material.GetColor(num);
					Color b = new Color(2.2f, 0.08f, 0.04f, color.a);
					block.SetColor(num, Color.Lerp(color, b, Strength * 0.85f));
					renderer.SetPropertyBlock(block, j);
				}
			}
		}
		applied = flag;
	}

	private void OnDisable()
	{
		if (!applied || surfaces == null)
		{
			return;
		}
		Renderer[] array = surfaces;
		foreach (Renderer renderer in array)
		{
			if ((bool)renderer)
			{
				for (int j = 0; j < renderer.sharedMaterials.Length; j++)
				{
					renderer.SetPropertyBlock(null, j);
				}
			}
		}
		applied = false;
	}
}
