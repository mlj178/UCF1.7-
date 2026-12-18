using System;
using CFBots;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(1100)]
public class CFMuzzleFlash : MonoBehaviour
{
	public CFNativeWeaponPlayer native;

	public Transform muzzle;

	public Material[] variants;

	public float size = 0.035f;

	public float duration = 1f / 15f;

	private MeshRenderer flash;

	private Transform billboard;

	private Camera view;

	private float until;

	private float angle;

	public bool IsVisible
	{
		get
		{
			if ((bool)flash)
			{
				return flash.enabled;
			}
			return false;
		}
	}

	private void Awake()
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
		gameObject.name = "CF source muzzle sprite";
		gameObject.layer = base.gameObject.layer;
		UnityEngine.Object.Destroy(gameObject.GetComponent<Collider>());
		billboard = gameObject.transform;
		billboard.SetParent(base.transform, worldPositionStays: false);
		billboard.localScale = Vector3.one * size;
		flash = gameObject.GetComponent<MeshRenderer>();
		flash.shadowCastingMode = ShadowCastingMode.Off;
		flash.receiveShadows = false;
		flash.enabled = false;
		native.AnimationCycleStarted += OnCycle;
	}

	private void Start()
	{
		view = Camera.main;
	}

	private void OnCycle(string name)
	{
		if (!GetComponent<CFHeroWeaponEffects>() && base.isActiveAndEnabled && (name.StartsWith("fire", StringComparison.OrdinalIgnoreCase) || name.StartsWith("prefire", StringComparison.OrdinalIgnoreCase)) && (bool)muzzle && variants != null && variants.Length != 0)
		{
			flash.sharedMaterial = variants[UnityEngine.Random.Range(0, variants.Length)];
			angle = UnityEngine.Random.Range(0f, 360f);
			until = Time.time + duration;
			flash.enabled = true;
		}
	}

	public void EmitHeroShot()
	{
		if (base.isActiveAndEnabled && (bool)muzzle && variants != null && variants.Length != 0 && (bool)flash)
		{
			flash.sharedMaterial = variants[UnityEngine.Random.Range(0, variants.Length)];
			angle = UnityEngine.Random.Range(0f, 360f);
			until = Time.time + duration;
			flash.enabled = true;
		}
	}

	private void LateUpdate()
	{
		if (!flash.enabled)
		{
			return;
		}
		if (Time.time >= until)
		{
			flash.enabled = false;
			return;
		}
		if (!view)
		{
			view = Camera.main;
		}
		billboard.SetPositionAndRotation(muzzle.position, (view ? view.transform.rotation : base.transform.rotation) * Quaternion.Euler(0f, 0f, angle));
	}

	private void OnDisable()
	{
		if ((bool)flash)
		{
			flash.enabled = false;
		}
	}

	private void OnDestroy()
	{
		if ((bool)native)
		{
			native.AnimationCycleStarted -= OnCycle;
		}
	}
}
