using UnityEngine;
using cowsins;

public class CFThrownDevice : MonoBehaviour
{
	public Weapon_SO damageWeapon;

	public CFSpecialKind kind;

	public float fuse = 3f;

	public float damage = 100f;

	public Transform owner;

	public AudioClip explosionSound;

	private static Texture2D smokeTexture;

	private static Material smokeMaterial;

	public bool Activated { get; private set; }

	private void Start()
	{
		Invoke("Activate", fuse);
	}

	public void Activate()
	{
		if (Activated)
		{
			return;
		}
		Activated = true;
		PlaySoundAt(explosionSound, base.transform.position);
		if (kind == CFSpecialKind.Smoke)
		{
			Smoke(base.transform.position);
		}
		else if (kind == CFSpecialKind.Flash)
		{
			Camera main = Camera.main;
			if ((bool)main)
			{
				Vector3 vector = base.transform.position - main.transform.position;
				float magnitude = vector.magnitude;
				RaycastHit hitInfo;
				bool flag = Physics.Linecast(main.transform.position, base.transform.position, out hitInfo, LayerMask.GetMask("Default", "Ground")) && hitInfo.collider.gameObject != base.gameObject;
				if (magnitude < 20f && !flag)
				{
					float num = Vector3.Dot(main.transform.forward, vector.normalized);
					CFArsenalMenu.Flash(Mathf.Clamp01(1f - magnitude / 20f) * ((num > 0f) ? 0.95f : 0.25f));
				}
			}
			ExplosionVisual(base.transform.position, 0.25f);
		}
		else
		{
			CFArsenalUtility.Blast(base.transform.position, 7f, damage, owner, damageWeapon);
			ExplosionVisual(base.transform.position);
		}
		Object.Destroy(base.gameObject);
	}

	public static void PlaySoundAt(AudioClip clip, Vector3 point)
	{
		if ((bool)clip)
		{
			GameObject obj = new GameObject("CF source effect sound");
			obj.transform.position = point;
			AudioSource audioSource = obj.AddComponent<AudioSource>();
			audioSource.spatialBlend = 1f;
			audioSource.minDistance = 2f;
			audioSource.maxDistance = 35f;
			audioSource.clip = clip;
			audioSource.Play();
			Object.Destroy(obj, clip.length + 0.2f);
		}
	}

	public static void ExplosionVisual(Vector3 point, float scale = 1f)
	{
		GameObject gameObject = new GameObject("CF explosion flash");
		gameObject.transform.position = point;
		Light light = gameObject.AddComponent<Light>();
		light.color = new Color(1f, 0.55f, 0.15f);
		light.intensity = 5f * scale;
		light.range = 6f * scale;
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = false;
		main.duration = 0.25f;
		main.startLifetime = 0.3f;
		main.startSpeed = 5f * scale;
		main.startSize = 0.2f * scale;
		main.startColor = new Color(1f, 0.65f, 0.15f, 0.8f);
		main.maxParticles = 35;
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new ParticleSystem.Burst[1]
		{
			new ParticleSystem.Burst(0f, 25)
		});
		SetMaterial(particleSystem);
		particleSystem.Play();
		Object.Destroy(gameObject, 1f);
	}

	private static void SetMaterial(ParticleSystem system)
	{
		if (!smokeMaterial)
		{
			smokeTexture = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false);
			Color[] array = new Color[4096];
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = Vector2.Distance(new Vector2(j, i), new Vector2(31.5f, 31.5f)) / 31.5f;
					array[i * 64 + j] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - num), 1.5f));
				}
			}
			smokeTexture.SetPixels(array);
			smokeTexture.Apply();
			smokeMaterial = new Material(Resources.Load<Material>("CF_URP_Smoke"));
			smokeMaterial.mainTexture = smokeTexture;
		}
		system.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;
	}

	public static void Smoke(Vector3 point)
	{
		GameObject gameObject = new GameObject("CF smoke cloud");
		gameObject.transform.position = point + Vector3.up * 0.3f;
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = false;
		main.duration = 15f;
		main.startLifetime = 7f;
		main.startSpeed = 0.35f;
		main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
		main.startColor = new Color(0.6f, 0.63f, 0.65f, 0.45f);
		main.maxParticles = 400;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.rateOverTime = 30f;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.shapeType = ParticleSystemShapeType.Sphere;
		shape.radius = 1.4f;
		ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
		colorOverLifetime.enabled = true;
		Gradient gradient = new Gradient();
		gradient.SetKeys(new GradientColorKey[2]
		{
			new GradientColorKey(Color.white, 0f),
			new GradientColorKey(Color.white, 1f)
		}, new GradientAlphaKey[4]
		{
			new GradientAlphaKey(0f, 0f),
			new GradientAlphaKey(0.75f, 0.15f),
			new GradientAlphaKey(0.75f, 0.7f),
			new GradientAlphaKey(0f, 1f)
		});
		colorOverLifetime.color = gradient;
		SetMaterial(particleSystem);
		particleSystem.Play();
		Object.Destroy(gameObject, 23f);
	}
}
