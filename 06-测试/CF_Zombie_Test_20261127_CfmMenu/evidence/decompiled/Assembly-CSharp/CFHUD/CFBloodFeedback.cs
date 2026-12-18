using System;
using System.Collections;
using CFBots;
using UnityEngine;
using cowsins;

namespace CFHUD;

[DefaultExecutionOrder(1120)]
public class CFBloodFeedback : MonoBehaviour
{
	public ParticleSystem bloodPrefab;

	public AudioClip[] hitSounds;

	public int poolSize = 24;

	[Range(0f, 1f)]
	public float hitSoundVolume = 1f;

	[Range(0f, 0.15f)]
	public float hitSoundDelay = 0.045f;

	public AudioClip hitConfirmSound;

	[Range(0f, 1f)]
	public float hitConfirmVolume = 0.6f;

	private AudioSource confirmAudio;

	private static CFBloodFeedback active;

	private ParticleSystem[] pool;

	private GameObject poolRoot;

	private CFClassicHUD hud;

	private AudioSource hitAudio;

	private int next;

	private float[] hitGains;

	private float lastHitSound = -100f;

	private void Start()
	{
		hud = GetComponent<CFClassicHUD>();
		hitAudio = base.gameObject.AddComponent<AudioSource>();
		hitAudio.playOnAwake = false;
		hitAudio.spatialBlend = 0f;
		hitAudio.volume = hitSoundVolume;
		hitAudio.priority = 16;
		if ((bool)SoundManager.Instance)
		{
			AudioSource component = SoundManager.Instance.GetComponent<AudioSource>();
			if ((bool)component)
			{
				hitAudio.outputAudioMixerGroup = component.outputAudioMixerGroup;
			}
		}
		GameObject gameObject = new GameObject("CF hit confirmation audio");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		confirmAudio = gameObject.AddComponent<AudioSource>();
		confirmAudio.playOnAwake = false;
		confirmAudio.spatialBlend = 0f;
		confirmAudio.priority = 8;
		confirmAudio.volume = hitConfirmVolume;
		confirmAudio.outputAudioMixerGroup = hitAudio.outputAudioMixerGroup;
		hitGains = new float[hitSounds.Length];
		for (int i = 0; i < hitSounds.Length; i++)
		{
			AudioClip audioClip = hitSounds[i];
			hitGains[i] = 1f;
			if (!audioClip)
			{
				continue;
			}
			float[] array = new float[audioClip.samples * audioClip.channels];
			if (audioClip.GetData(array, 0))
			{
				float num = 0f;
				float[] array2 = array;
				foreach (float f in array2)
				{
					num = Mathf.Max(num, Mathf.Abs(f));
				}
				if (num > 0.001f)
				{
					hitGains[i] = Mathf.Min(2.5f, 0.85f / num);
				}
			}
		}
		poolRoot = new GameObject("CF Blood Pool");
		pool = new ParticleSystem[Mathf.Max(1, poolSize)];
		for (int k = 0; k < pool.Length; k++)
		{
			pool[k] = UnityEngine.Object.Instantiate(bloodPrefab, poolRoot.transform);
			pool[k].Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		}
		hud.weapons.Events.OnHit.AddListener(OnWeaponHit);
		UIEvents.onEnemyHit = (Action<bool, bool, Vector3, float, bool>)Delegate.Combine(UIEvents.onEnemyHit, new Action<bool, bool, Vector3, float, bool>(OnConfirmedHit));
		active = this;
	}

	private void OnDestroy()
	{
		if ((bool)hud && (bool)hud.weapons)
		{
			hud.weapons.Events.OnHit.RemoveListener(OnWeaponHit);
		}
		UIEvents.onEnemyHit = (Action<bool, bool, Vector3, float, bool>)Delegate.Remove(UIEvents.onEnemyHit, new Action<bool, bool, Vector3, float, bool>(OnConfirmedHit));
		if (active == this)
		{
			active = null;
		}
		if ((bool)poolRoot)
		{
			UnityEngine.Object.Destroy(poolRoot);
		}
	}

	private void OnConfirmedHit(bool head, bool popup, Vector3 position, float damage, bool shield)
	{
		if (base.isActiveAndEnabled && !(damage <= 0f) && (bool)hud && !hud.player.IsDead && hitSounds != null && hitSounds.Length != 0 && !(Time.unscaledTime - lastHitSound < 0.045f))
		{
			lastHitSound = Time.unscaledTime;
			int index = UnityEngine.Random.Range(0, hitSounds.Length);
			StartCoroutine(PlayHitSound(index));
		}
	}

	private IEnumerator PlayHitSound(int index)
	{
		if (hitSoundDelay > 0f)
		{
			yield return new WaitForSeconds(hitSoundDelay);
		}
		if ((bool)hitAudio && base.isActiveAndEnabled)
		{
			hitAudio.volume = hitSoundVolume;
			hitAudio.PlayOneShot(hitSounds[index], hitGains[index]);
			if ((bool)hitConfirmSound)
			{
				confirmAudio.volume = hitConfirmVolume;
				confirmAudio.PlayOneShot(hitConfirmSound);
			}
		}
	}

	private void OnWeaponHit(int layer, float damage, RaycastHit hit, bool damageTarget)
	{
		if (base.isActiveAndEnabled && damageTarget && !(damage <= 0f) && (bool)hit.collider)
		{
			CFBotAgent componentInParent = hit.collider.GetComponentInParent<CFBotAgent>();
			CFTeamMember component = hud.player.GetComponent<CFTeamMember>();
			if ((bool)componentInParent && (!component || component.team != componentInParent.member.team) && componentInParent.LastDamageFrame == Time.frameCount && !(componentInParent.LastDamage <= 0f))
			{
				Emit(componentInParent, hit.point, hit.normal, (hit.point - hud.weapons.MainCamera.transform.position).normalized);
			}
		}
	}

	private void Emit(CFBotAgent victim, Vector3 position, Vector3 normal, Vector3 travelDirection = default(Vector3), float intensity = 1f)
	{
		CFBloodSurfaces.Impact(position, normal, travelDirection, intensity);
		if (pool != null && pool.Length != 0)
		{
			ParticleSystem obj = pool[next++ % pool.Length];
			obj.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			float f = (((bool)victim && (bool)victim.animationPlayer) ? victim.animationPlayer.native.transform.lossyScale.x : 1f);
			obj.transform.SetPositionAndRotation(position + normal * 0.015f, Quaternion.LookRotation((normal.sqrMagnitude > 0.001f) ? normal : Vector3.forward));
			obj.transform.localScale = Vector3.one * Mathf.Abs(f) * Mathf.Sqrt(intensity);
			obj.Play(withChildren: true);
		}
	}

	public static void EmitCharacterImpact(Vector3 position, Vector3 normal, Vector3 travelDirection = default(Vector3), float intensity = 1f)
	{
		if ((bool)active && active.isActiveAndEnabled)
		{
			active.Emit(null, position, normal, travelDirection, intensity);
		}
	}

	public static void EmitBotImpact(CFBotAgent victim, Vector3 position, Vector3 normal, Vector3 travelDirection = default(Vector3))
	{
		if ((bool)active && active.isActiveAndEnabled)
		{
			active.Emit(victim, position, normal, travelDirection);
		}
	}
}
