using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFSourceParticleEmitter : MonoBehaviour
{
	private CFHeroFxKey key;

	private ParticleSystem particles;

	private ParticleSystemRenderer view;

	private MaterialPropertyBlock textureBlock;

	private Vector3 plane;

	private Vector3 perp1;

	private Vector3 perp2;

	private Vector3 point;

	private float elapsed;

	private float age;

	private bool emitting;

	private float fittedCylinderLength;

	private Vector3 previousWorldPoint;

	public int GroundedBirths { get; private set; }

	public int EmittedParticles { get; private set; }

	public bool Emitting => emitting;

	public CFHeroFxKey SourceKey => key;

	public CFNanoMode Scope { get; private set; }

	private static float RandomBetween(float a, float b)
	{
		return Random.Range(Mathf.Min(a, b), Mathf.Max(a, b));
	}

	private static Vector3 Cube()
	{
		return new Vector3(RandomBetween(-1f, 1f), RandomBetween(-1f, 1f), RandomBetween(-1f, 1f));
	}

	public void Initialize(CFHeroFxKey source, ParticleSystem system)
	{
		key = source;
		particles = system;
		view = system.GetComponent<ParticleSystemRenderer>();
		Scope = CFNanoMode.Active;
		textureBlock = new MaterialPropertyBlock();
		plane = ((key.emissionPlane.sqrMagnitude > 1E-05f) ? key.emissionPlane.normalized : Vector3.up);
		perp1 = Vector3.Cross(plane, (Mathf.Abs(plane.y) > 0.9f) ? Vector3.right : Vector3.up).normalized;
		perp2 = Vector3.Cross(plane, perp1).normalized;
		point = Cube().normalized * RandomBetween(key.innerRadius, key.radius);
		emitting = true;
		previousWorldPoint = base.transform.position;
		Burst(previousWorldPoint);
	}

	private Vector3 Position()
	{
		Vector3 normalized = (perp1 * RandomBetween(-1f, 1f) + perp2 * RandomBetween(-1f, 1f)).normalized;
		switch (key.particleShape)
		{
		case 1:
			return point;
		case 2:
			return normalized * RandomBetween(key.innerRadius, key.radius);
		case 3:
		{
			float num = key.radius - Mathf.Pow(RandomBetween(0f, Mathf.Sqrt(Mathf.Max(0f, key.radius))), 2f);
			return normalized * RandomBetween(0f, (key.radius > 0f) ? (key.innerRadius * num / key.radius) : 0f) + plane * num;
		}
		case 4:
			return normalized * RandomBetween(0f, key.innerRadius) + plane * RandomBetween(0f, (fittedCylinderLength > 0f) ? fittedCylinderLength : key.radius);
		default:
			return Cube().normalized * RandomBetween(key.innerRadius, key.radius);
		}
	}

	public void FitVisibleCylinder(Vector3 start, Vector3 end)
	{
		if (key != null && key.particleShape == 4 && key.particlesMoveWithSystem)
		{
			Vector3 vector = end - start;
			if (!(vector.sqrMagnitude < 1E-06f))
			{
				fittedCylinderLength = vector.magnitude * 100f;
				base.transform.position = start;
				base.transform.rotation = Quaternion.FromToRotation(plane, vector.normalized);
			}
		}
	}

	private void Burst(Vector3 origin)
	{
		if (!particles || !emitting)
		{
			return;
		}
		for (int i = 0; i < Mathf.Max(0, key.count); i++)
		{
			Vector3 vector = Position();
			Vector3 vector2 = ((key.particleVelocityMode != 1) ? new Vector3(RandomBetween(key.velocityMin.x, key.velocityMax.x), RandomBetween(key.velocityMin.y, key.velocityMax.y), RandomBetween(key.velocityMin.z, key.velocityMax.z)) : ((vector.sqrMagnitude > 1E-06f) ? (vector.normalized * RandomBetween(key.velocityMin.x, key.velocityMax.x)) : Vector3.zero));
			ParticleSystem.EmitParams emitParams = default(ParticleSystem.EmitParams);
			if (key.particlesMoveWithSystem)
			{
				emitParams.position = vector * 0.01f;
				emitParams.velocity = vector2 * 0.01f;
			}
			else
			{
				emitParams.position = origin + vector * 0.01f;
				if (key.projectGroundFire && Physics.Raycast(emitParams.position + Vector3.up * 1.5f, Vector3.down, out var hitInfo, 4f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.normal.y > 0.5f)
				{
					emitParams.position = new Vector3(emitParams.position.x, hitInfo.point.y + 0.5f, emitParams.position.z);
					GroundedBirths++;
				}
				emitParams.velocity = base.transform.TransformDirection(vector2 * 0.01f);
			}
			if (key.sourceParticleGeometry)
			{
				emitParams.randomSeed = (uint)(EmittedParticles + 1);
			}
			particles.Emit(emitParams, 1);
			EmittedParticles++;
		}
	}

	public void Advance(float seconds)
	{
		if (key == null)
		{
			return;
		}
		age += Mathf.Max(0f, seconds);
		if (emitting && key.interval > 0f)
		{
			elapsed += Mathf.Max(0f, seconds);
			float num = Mathf.Floor(elapsed / key.interval);
			int num2 = Mathf.Clamp((particles ? particles.main.maxParticles : 96) / Mathf.Max(1, key.count), 1, 4096);
			int num3 = (int)Mathf.Min(num, Mathf.Min(num2, Mathf.Ceil(Mathf.Max(0f, key.lifeMax) / key.interval) + 1f));
			elapsed = ((num > (float)num2) ? (Mathf.Repeat(elapsed, key.interval) + (float)num3 * key.interval) : Mathf.Min(elapsed, (float)num3 * key.interval + Mathf.Repeat(elapsed, key.interval)));
			for (int i = 0; i < num3; i++)
			{
				elapsed -= key.interval;
				if (elapsed < key.lifeMax + key.interval)
				{
					float t = ((seconds > 1E-06f) ? Mathf.Clamp01(1f - elapsed / seconds) : 1f);
					Burst(Vector3.Lerp(previousWorldPoint, base.transform.position, t));
				}
			}
		}
		if (seconds > 0f)
		{
			previousWorldPoint = base.transform.position;
		}
		AnimateSprite();
	}

	private void AnimateSprite()
	{
		if ((bool)view && key?.frames != null && key.frames.Length != 0)
		{
			view.GetPropertyBlock(textureBlock);
			textureBlock.SetTexture("_BaseMap", key.frames[Mathf.Min(key.frames.Length - 1, (int)(age * Mathf.Max(1f, key.fps)) % key.frames.Length)]);
			view.SetPropertyBlock(textureBlock);
		}
	}

	public void Retire()
	{
		if ((bool)particles && emitting)
		{
			emitting = false;
			particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
			base.transform.SetParent(null, worldPositionStays: true);
			Object.Destroy(base.gameObject, Mathf.Max(0.01f, key.lifeMax) + 0.05f);
		}
	}

	private void Update()
	{
		if (!emitting && !PauseMenu.isPaused)
		{
			age += Time.deltaTime;
			AnimateSprite();
		}
	}

	public static void Clear(CFNanoMode mode)
	{
		CFSourceParticleEmitter[] array = Object.FindObjectsByType<CFSourceParticleEmitter>();
		foreach (CFSourceParticleEmitter cFSourceParticleEmitter in array)
		{
			if (cFSourceParticleEmitter.Scope == mode && !cFSourceParticleEmitter.Emitting)
			{
				Object.Destroy(cFSourceParticleEmitter.gameObject);
			}
		}
	}
}
