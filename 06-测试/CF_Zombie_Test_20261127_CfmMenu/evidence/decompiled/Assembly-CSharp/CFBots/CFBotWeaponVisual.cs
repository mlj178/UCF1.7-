using CFPort;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

[DefaultExecutionOrder(1100)]
public class CFBotWeaponVisual : MonoBehaviour
{
	public CFCharacterPlayer character;

	public Transform model;

	public Transform muzzle;

	public Material[] flashMaterials;

	public CFWeaponSoundSet sounds;

	public bool useSourceSocket;

	public Vector3 sourceSocketPosition;

	public Vector3 sourceSocketEuler;

	private Transform left;

	private AudioSource audioSource;

	private MeshRenderer flash;

	private Transform billboard;

	private float flashUntil;

	public Transform RightHand { get; private set; }

	public bool FlashVisible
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
		Transform[] bones = character.bones;
		foreach (Transform transform in bones)
		{
			if (transform.name == "M-bone R Hand")
			{
				RightHand = transform;
			}
			if (transform.name == "M-bone L Hand")
			{
				left = transform;
			}
		}
		if (useSourceSocket && (bool)model && (bool)RightHand)
		{
			model.SetParent(RightHand, worldPositionStays: false);
			model.localPosition = sourceSocketPosition;
			model.localRotation = Quaternion.Euler(sourceSocketEuler);
			model.localScale = Vector3.one;
		}
		audioSource = base.gameObject.AddComponent<AudioSource>();
		audioSource.spatialBlend = 1f;
		audioSource.minDistance = 3f;
		audioSource.maxDistance = 55f;
		audioSource.rolloffMode = AudioRolloffMode.Linear;
		audioSource.volume = 0.65f;
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
		gameObject.name = "CF bot muzzle flash";
		Object.Destroy(gameObject.GetComponent<Collider>());
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject.transform.localScale = Vector3.one * 0.22f;
		billboard = gameObject.transform;
		flash = gameObject.GetComponent<MeshRenderer>();
		flash.shadowCastingMode = ShadowCastingMode.Off;
		flash.receiveShadows = false;
		flash.enabled = false;
	}

	public void Fire()
	{
		if ((bool)sounds)
		{
			AudioClip audioClip = sounds.Find("Fire");
			if ((bool)audioClip)
			{
				audioSource.PlayOneShot(audioClip);
			}
		}
		if (flashMaterials != null && flashMaterials.Length != 0)
		{
			flash.sharedMaterial = flashMaterials[Random.Range(0, flashMaterials.Length)];
			flashUntil = Time.time + 1f / 15f;
		}
	}

	public void Reload()
	{
		if ((bool)sounds)
		{
			AudioClip audioClip = sounds.Find("Reload");
			if ((bool)audioClip)
			{
				audioSource.PlayOneShot(audioClip);
			}
		}
	}

	public void Silence()
	{
		if ((bool)audioSource)
		{
			audioSource.Stop();
		}
		flashUntil = 0f;
		if ((bool)flash)
		{
			flash.enabled = false;
		}
	}

	private void LateUpdate()
	{
		if (!useSourceSocket && (bool)model && (bool)RightHand && (bool)left)
		{
			Vector3 forward = left.position - RightHand.position;
			if (forward.sqrMagnitude > 0.001f)
			{
				model.SetPositionAndRotation(RightHand.position, Quaternion.LookRotation(forward, character.transform.up));
			}
		}
		if ((bool)flash)
		{
			flash.enabled = Time.time < flashUntil;
			if (flash.enabled && (bool)muzzle)
			{
				Camera main = Camera.main;
				billboard.SetPositionAndRotation(muzzle.position, main ? main.transform.rotation : base.transform.rotation);
			}
		}
	}
}
