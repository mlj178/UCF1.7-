using System;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

public sealed class CFShotVisuals : MonoBehaviour
{
	private sealed class Bullet
	{
		public Transform transform;

		public MeshRenderer renderer;

		public Camera camera;

		public float size;

		public Vector3 start;

		public Vector3 end;

		public float distance;

		public float travel;

		public float age;

		public float speed;

		public float born;

		public int frame;
	}

	private const int Capacity = 192;

	private static CFShotVisuals instance;

	private CFCombatFXAssets assets;

	private readonly Bullet[] bullets = new Bullet[192];

	private int cursor;

	public static int Spawned { get; private set; }

	public static int SmokeBursts { get; private set; }

	public static Vector3 LastStart { get; private set; }

	public static Vector3 LastEnd { get; private set; }

	public static int ActiveCount
	{
		get
		{
			if (!instance)
			{
				return 0;
			}
			int num = 0;
			Bullet[] array = instance.bullets;
			foreach (Bullet bullet in array)
			{
				if (bullet != null && bullet.renderer.enabled)
				{
					num++;
				}
			}
			return num;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		instance = null;
		Spawned = (SmokeBursts = 0);
	}

	public static void Emit(WeaponIdentification id, Camera camera, Vector3 direction, Vector3 end, bool smokeShot)
	{
		if (!id || !camera)
		{
			return;
		}
		if (!instance)
		{
			CFCombatFXAssets cFCombatFXAssets = Resources.Load<CFCombatFXAssets>("CFCombatFXAssets");
			if (!cFCombatFXAssets || !cFCombatFXAssets.bulletMesh || !cFCombatFXAssets.bulletMaterial)
			{
				return;
			}
			instance = new GameObject("CF visible 3D bullets").AddComponent<CFShotVisuals>();
			instance.assets = cFCombatFXAssets;
		}
		CFMuzzleFlash componentInChildren = id.GetComponentInChildren<CFMuzzleFlash>(includeInactive: true);
		Transform transform = (((bool)componentInChildren && (bool)componentInChildren.muzzle) ? componentInChildren.muzzle : ((id.FirePoint != null && id.FirePoint.Length != 0) ? id.FirePoint[0] : id.transform));
		Vector3 vector = (transform ? transform.position : (camera.transform.position + camera.transform.forward * 0.4f));
		Camera camera2 = null;
		Camera[] componentsInChildren = camera.GetComponentsInChildren<Camera>();
		foreach (Camera camera3 in componentsInChildren)
		{
			if (camera3 != camera && (camera3.cullingMask & (1 << id.gameObject.layer)) != 0)
			{
				camera2 = camera3;
			}
		}
		if ((bool)camera2 && (bool)transform)
		{
			Vector3 vector2 = camera2.WorldToViewportPoint(transform.position);
			if (vector2.z > 0f)
			{
				vector = camera.ViewportToWorldPoint(new Vector3(vector2.x, vector2.y, Mathf.Min(0.55f, Mathf.Max(0.03f, Vector3.Dot(end - camera.transform.position, camera.transform.forward) * 0.5f))));
			}
		}
		LastStart = vector;
		LastEnd = end;
		instance.Launch(vector, end, id.weapon, camera);
	}

	public static bool EmitHero(CFNativeWeaponPlayer native, Weapon_SO weapon, Camera camera, Vector3 direction, Vector3 end, bool smokeShot)
	{
		if (!native || !camera)
		{
			return false;
		}
		Transform transform = Array.Find(native.GetComponentsInChildren<Transform>(), (Transform t) => t.name.Equals("Socket_gunfire", StringComparison.OrdinalIgnoreCase) || t.name.Equals("gunfire", StringComparison.OrdinalIgnoreCase));
		if (!transform)
		{
			return false;
		}
		if (!instance)
		{
			CFCombatFXAssets cFCombatFXAssets = Resources.Load<CFCombatFXAssets>("CFCombatFXAssets");
			if (!cFCombatFXAssets || !cFCombatFXAssets.bulletMesh || !cFCombatFXAssets.bulletMaterial)
			{
				return false;
			}
			instance = new GameObject("CF visible 3D bullets").AddComponent<CFShotVisuals>();
			instance.assets = cFCombatFXAssets;
		}
		Camera componentInParent = native.GetComponentInParent<Camera>();
		Vector3 vector = transform.position;
		if ((bool)componentInParent)
		{
			Vector3 vector2 = componentInParent.WorldToViewportPoint(vector);
			if (vector2.z <= 0f)
			{
				return false;
			}
			vector = camera.ViewportToWorldPoint(new Vector3(vector2.x, vector2.y, Mathf.Min(0.55f, Mathf.Max(0.03f, Vector3.Dot(end - camera.transform.position, camera.transform.forward) * 0.5f))));
		}
		LastStart = vector;
		LastEnd = end;
		instance.Launch(vector, end, weapon, camera);
		return true;
	}

	private void Launch(Vector3 start, Vector3 end, Weapon_SO weapon, Camera camera)
	{
		int num = cursor++ % 192;
		Bullet bullet = bullets[num];
		if (bullet == null)
		{
			GameObject gameObject = new GameObject("CF flying bullet 3D");
			gameObject.layer = 2;
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = assets.bulletMesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = assets.bulletMaterial;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			bullet = new Bullet
			{
				transform = gameObject.transform,
				renderer = meshRenderer
			};
			bullets[num] = bullet;
		}
		bullet.start = start;
		bullet.end = end;
		bullet.distance = Vector3.Distance(start, end);
		bullet.travel = (bullet.age = 0f);
		bullet.born = Time.time;
		bullet.frame = Time.frameCount;
		bullet.camera = camera;
		CFArsenalItem cFArsenalItem = (((bool)weapon && (bool)weapon.weaponObject) ? weapon.weaponObject.GetComponent<CFArsenalItem>() : null);
		bullet.size = (((bool)cFArsenalItem && cFArsenalItem.category == "Sniper") ? 1.3f : (((bool)cFArsenalItem && cFArsenalItem.category == "Shotgun") ? 0.65f : 1f));
		bullet.speed = (((bool)cFArsenalItem && cFArsenalItem.category == "Sniper") ? 360 : (((bool)cFArsenalItem && cFArsenalItem.category == "Shotgun") ? 200 : 280));
		bullet.transform.SetPositionAndRotation(start, Quaternion.LookRotation(((end - start).sqrMagnitude > 0.0001f) ? (end - start) : Vector3.forward));
		bullet.transform.localScale = Vector3.one * bullet.size;
		bullet.renderer.enabled = bullet.distance > 0.25f;
		Spawned++;
	}

	private void LateUpdate()
	{
		Bullet[] array = bullets;
		foreach (Bullet bullet in array)
		{
			if (bullet != null && bullet.renderer.enabled)
			{
				bullet.age = Time.time - bullet.born;
				bullet.travel = bullet.speed * bullet.age;
				if (bullet.travel >= bullet.distance || bullet.age > 0.85f)
				{
					bullet.renderer.enabled = false;
					continue;
				}
				bullet.transform.position = bullet.start + (bullet.end - bullet.start) * (bullet.travel / bullet.distance);
				bullet.transform.localScale = Vector3.one * bullet.size;
			}
		}
	}
}
