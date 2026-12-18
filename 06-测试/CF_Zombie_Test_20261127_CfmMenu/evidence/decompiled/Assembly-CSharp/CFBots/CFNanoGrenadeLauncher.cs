using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

public class CFNanoGrenadeLauncher : MonoBehaviour
{
	public int rounds = 6;

	private WeaponController controller;

	private CFNanoActor actor;

	private CFNativeWeaponPlayer native;

	private CFEngineWeaponBridge bridge;

	private CFWeaponSoundPlayer sound;

	private float ready;

	private float busyUntil;

	private bool suspended;

	private static readonly Dictionary<CFNanoActor, float> botReady = new Dictionary<CFNanoActor, float>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		botReady.Clear();
	}

	private void Start()
	{
		controller = CFArsenalUtility.Owner(base.transform);
		if ((bool)controller)
		{
			actor = controller.GetComponent<CFNanoActor>();
			native = GetComponentInChildren<CFNativeWeaponPlayer>();
			bridge = GetComponent<CFEngineWeaponBridge>();
			sound = GetComponentInChildren<CFWeaponSoundPlayer>();
		}
	}

	private void Update()
	{
		if (!actor && (bool)controller)
		{
			actor = controller.GetComponent<CFNanoActor>();
		}
		if (suspended && Time.time >= busyUntil)
		{
			Restore();
		}
		if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Soldier && actor.Mode.Fighting && !PauseMenu.isPaused && (bool)controller.Id && !(controller.Id.gameObject != base.gameObject) && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame && controller.GetComponent<PlayerControl>().CameraControllable)
		{
			Fire();
		}
	}

	public bool Fire()
	{
		if (!actor || !actor.Alive || actor.Role != CFNanoRole.Soldier || !actor.Mode.Fighting || Time.time < ready || controller.IsReloading || !bridge || !bridge.DrawComplete || (rounds <= 0 && Time.time >= actor.InfiniteAmmoUntil))
		{
			return false;
		}
		ready = Time.time + 1.25f;
		if (Time.time >= actor.InfiniteAmmoUntil)
		{
			rounds--;
		}
		Transform transform = controller.MainCamera.transform;
		Vector3 start = ((controller.Id.FirePoint != null && controller.Id.FirePoint.Length != 0) ? controller.Id.FirePoint[0].position : (transform.position + transform.forward * 0.5f));
		Spawn(actor, start, transform.forward);
		if ((bool)native && (bool)bridge)
		{
			string text = new string[6] { "fire_A", "fire_1", "fire_2", "fire2", "grenade", "fire" }.FirstOrDefault((string n) => native.motion.animations.Any((CFSourceAnimation a) => a.name == n));
			if (text != null)
			{
				if ((bool)sound)
				{
					sound.enabled = false;
				}
				bridge.PlayExternalAction(text, 0.8f);
				busyUntil = Time.time + 0.8f;
				suspended = true;
				controller.GetComponent<PlayerControl>().LoseShootingControl();
			}
		}
		return true;
	}

	private void Restore()
	{
		suspended = false;
		if ((bool)sound)
		{
			sound.enabled = true;
		}
		if ((bool)controller && (bool)actor && actor.Alive && actor.Role == CFNanoRole.Soldier && controller.GetComponent<PlayerControl>().IsControllable && !PauseMenu.isPaused && !CFViewmodelTuner.IsAnyOpen)
		{
			controller.GetComponent<PlayerControl>().GrantShootingControl();
		}
	}

	private void OnDisable()
	{
		if (suspended)
		{
			Restore();
		}
	}

	public static bool FireBot(CFNanoActor actor, CFNanoActor target)
	{
		if (!CFNanoBotControls.AttacksAllowed(actor))
		{
			return false;
		}
		if (!actor || !target || !actor.Alive || !target.Alive || (botReady.TryGetValue(actor, out var value) && Time.time < value))
		{
			return false;
		}
		botReady[actor] = Time.time + 7f;
		Vector3 vector = (((bool)actor.Bot && (bool)actor.Bot.weaponVisual.muzzle) ? actor.Bot.weaponVisual.muzzle.position : actor.Eye);
		Spawn(actor, vector, (target.AimPoint - vector).normalized);
		return true;
	}

	private static void Spawn(CFNanoActor actor, Vector3 start, Vector3 direction)
	{
		GameObject gameObject = new GameObject("CF FAL CAMO 40mm grenade");
		gameObject.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(start + direction * 0.12f, Quaternion.LookRotation(direction));
		SphereCollider sphereCollider = gameObject.AddComponent<SphereCollider>();
		sphereCollider.radius = 0.065f;
		Rigidbody rigidbody = gameObject.AddComponent<Rigidbody>();
		rigidbody.mass = 0.18f;
		rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
		Collider[] componentsInChildren = actor.GetComponentsInChildren<Collider>();
		foreach (Collider collider in componentsInChildren)
		{
			if ((bool)collider)
			{
				Physics.IgnoreCollision(sphereCollider, collider, ignore: true);
			}
		}
		if ((bool)actor.Mode.assets.grenadeRound)
		{
			Object.Instantiate(actor.Mode.assets.grenadeRound, gameObject.transform);
		}
		else
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			Object.Destroy(obj.GetComponent<Collider>());
			obj.name = "40mm round";
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
			obj.transform.localScale = new Vector3(0.07f, 0.075f, 0.07f);
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
			{
				name = "Nano generated 40mm material",
				color = new Color(0.6f, 0.4f, 0.12f)
			};
			obj.GetComponent<Renderer>().material = material;
		}
		rigidbody.linearVelocity = direction * 35f + Vector3.up * 1.5f;
		CFThrownDevice cFThrownDevice = gameObject.AddComponent<CFThrownDevice>();
		cFThrownDevice.owner = actor.transform;
		cFThrownDevice.damageWeapon = actor.CurrentWeapon;
		cFThrownDevice.kind = CFSpecialKind.Grenade;
		cFThrownDevice.damage = 1800f;
		cFThrownDevice.fuse = 4f;
		gameObject.AddComponent<CFNanoLauncherRound>();
		actor.PlaySound(actor.Mode.assets.launcherShot, 0.9f);
	}
}
