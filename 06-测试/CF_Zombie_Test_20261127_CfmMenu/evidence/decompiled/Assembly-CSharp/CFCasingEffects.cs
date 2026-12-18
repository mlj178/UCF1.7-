using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

public sealed class CFCasingEffects : MonoBehaviour
{
	private sealed class Case
	{
		public Rigidbody body;

		public float until;
	}

	private const int Capacity = 96;

	private static CFCasingEffects instance;

	private readonly Case[] cases = new Case[96];

	private int cursor;

	private CFCombatFXAssets assets;

	public static int Spawned { get; private set; }

	public static Vector3 LastStart { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		instance = null;
		Spawned = 0;
	}

	public static bool Emit(WeaponIdentification id, Camera camera, Transform owner)
	{
		if (!id || !id.weapon || !id.GetComponent<CFRecoil>() || !id.weapon.showBulletShells)
		{
			return false;
		}
		if (!instance)
		{
			CFCombatFXAssets cFCombatFXAssets = Resources.Load<CFCombatFXAssets>("CFCombatFXAssets");
			if (!cFCombatFXAssets || !cFCombatFXAssets.casingMesh || !cFCombatFXAssets.casingBrass)
			{
				return false;
			}
			instance = new GameObject("CF ejected brass casings").AddComponent<CFCasingEffects>();
			instance.assets = cFCombatFXAssets;
		}
		Transform shellEjectPoint = id.shellEjectPoint;
		if (!shellEjectPoint)
		{
			return true;
		}
		Camera camera2 = null;
		Camera[] componentsInChildren = camera.GetComponentsInChildren<Camera>();
		foreach (Camera camera3 in componentsInChildren)
		{
			if (camera3 != camera && (camera3.cullingMask & (1 << id.gameObject.layer)) != 0)
			{
				camera2 = camera3;
			}
		}
		Vector3 vector = shellEjectPoint.position;
		if ((bool)camera2)
		{
			Vector3 vector2 = camera2.WorldToViewportPoint(vector);
			if (vector2.z > 0f)
			{
				vector = camera.ViewportToWorldPoint(new Vector3(vector2.x, vector2.y, 0.38f));
			}
		}
		if (Physics.Linecast(camera.transform.position, vector, out var hitInfo, ~(4 | (1 << id.gameObject.layer)), QueryTriggerInteraction.Ignore) && !hitInfo.collider.transform.IsChildOf(owner))
		{
			vector = hitInfo.point + hitInfo.normal * 0.015f;
		}
		instance.Launch(id, camera, owner, vector);
		return true;
	}

	private void Launch(WeaponIdentification id, Camera camera, Transform owner, Vector3 start)
	{
		int num = cursor++ % 96;
		Case obj = cases[num];
		if (obj == null)
		{
			GameObject gameObject = new GameObject("CF ejected casing");
			gameObject.layer = 2;
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = assets.casingMesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterials = new Material[2] { assets.casingBrass, assets.casingInside };
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
			capsuleCollider.direction = 2;
			capsuleCollider.radius = 0.006f;
			capsuleCollider.height = 0.046f;
			Rigidbody rigidbody = gameObject.AddComponent<Rigidbody>();
			rigidbody.mass = 0.008f;
			rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
			rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			obj = new Case
			{
				body = rigidbody
			};
			cases[num] = obj;
			Collider[] componentsInChildren = owner.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				Physics.IgnoreCollision(capsuleCollider, collider, ignore: true);
			}
		}
		CFArsenalItem component = id.GetComponent<CFArsenalItem>();
		float num2 = (((bool)component && component.category == "Shotgun") ? 1.25f : (((bool)component && component.category == "Pistol") ? 0.8f : 1f));
		obj.body.gameObject.SetActive(value: true);
		obj.body.transform.localScale = Vector3.one * num2;
		obj.body.position = start;
		obj.body.rotation = Quaternion.LookRotation(-camera.transform.forward + camera.transform.up * 0.25f, camera.transform.up) * Quaternion.Euler(0f, 0f, Random.Range(0, 360));
		obj.body.linearVelocity = camera.transform.right * Random.Range(0.2f, 0.35f) + camera.transform.up * Random.Range(1.65f, 1.9f) - camera.transform.forward * 0.1f;
		obj.body.angularVelocity = camera.transform.up * Random.Range(9f, 14f) + camera.transform.right * Random.Range(-7f, 7f);
		obj.body.WakeUp();
		obj.until = Time.time + 2.5f;
		LastStart = start;
		Spawned++;
	}

	private void Update()
	{
		Case[] array = cases;
		foreach (Case obj in array)
		{
			if (obj != null && obj.body.gameObject.activeSelf && Time.time > obj.until)
			{
				obj.body.gameObject.SetActive(value: false);
			}
		}
	}
}
