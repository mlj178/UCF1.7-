using System.Collections;
using UnityEngine;

namespace cowsins;

public class SoundManager : MonoBehaviour
{
	public static SoundManager Instance;

	[SerializeField]
	private AudioSource source3D;

	private AudioSource src;

	private void Awake()
	{
		if (Instance == null)
		{
			Instance = this;
			base.transform.SetParent(null);
		}
		else
		{
			Object.Destroy(base.gameObject);
		}
		src = GetComponent<AudioSource>();
		src.spatialBlend = 0f;
		if (source3D != null && PoolManager.Instance != null)
		{
			PoolManager.Instance.RegisterPool(source3D.gameObject, 5);
		}
	}

	public void PlaySound(AudioClip clip, float delay, float pitchAdded, bool randomPitch)
	{
		StartCoroutine(Play(clip, delay, pitchAdded, randomPitch));
	}

	public void PlaySoundAtPosition(AudioClip clip, Vector3 position, float delay, float pitchAdded, bool randomPitch)
	{
		StartCoroutine(PlayAtPosition(clip, position, delay, pitchAdded, randomPitch));
	}

	private IEnumerator Play(AudioClip clip, float delay, float pitch, bool randomPitch)
	{
		if (!(clip == null))
		{
			yield return new WaitForSeconds(delay);
			float num = (randomPitch ? Random.Range(0f - pitch, pitch) : pitch);
			src.pitch = 1f + num;
			src.PlayOneShot(clip);
			yield return null;
		}
	}

	private IEnumerator PlayAtPosition(AudioClip clip, Vector3 position, float delay, float pitch, bool randomPitch)
	{
		if (!(clip == null))
		{
			yield return new WaitForSeconds(delay);
			AudioSource newSource = PoolManager.Instance.GetFromPool(source3D.gameObject, position, Quaternion.identity).GetComponent<AudioSource>();
			newSource.spatialBlend = 1f;
			newSource.volume = 1f;
			float num = (randomPitch ? Random.Range(0f - pitch, pitch) : pitch);
			newSource.pitch = 1f + num;
			newSource.clip = clip;
			newSource.Play();
			yield return new WaitForSeconds(clip.length / newSource.pitch);
			PoolManager.Instance.ReturnToPool(newSource.gameObject, source3D.gameObject);
		}
	}
}
