using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class Hitmarker : MonoBehaviour
{
	[SerializeField]
	private AudioClip hitmarkerSoundEffect;

	[SerializeField]
	private Animator animator;

	[SerializeField]
	private Image image;

	public void Play(bool headshot)
	{
		SoundManager.Instance.PlaySound(hitmarkerSoundEffect, 0.08f, 0.15f, randomPitch: true);
		animator.SetTrigger("hit");
		image.color = (headshot ? new Color(1f, 0f, 0f) : new Color(1f, 1f, 1f));
	}
}
