using UnityEngine;

namespace cowsins;

public class Flashlight : Attachment
{
	[Title("FLASHLIGHT", true, 0f)]
	[Tooltip("Light for the flashlight")]
	[SerializeField]
	private Light lightSource;

	[Tooltip("SFX for turning on and off.")]
	[SerializeField]
	private AudioClip turnOnSFX;

	[Tooltip("SFX for turning on and off.")]
	[SerializeField]
	private AudioClip turnOffSFX;

	private bool turnedOn;

	public bool TurnedOn => turnedOn;

	private void Start()
	{
		turnedOn = false;
	}

	public override void AttachmentAction()
	{
		bool flag = !lightSource.gameObject.activeSelf;
		EnableFlashLight(flag);
		CheckIfCanTurnOn(flag);
		SoundManager.Instance.PlaySound(flag ? turnOnSFX : turnOffSFX, 0f, 0f, randomPitch: true);
	}

	private void CheckIfCanTurnOn(bool cond)
	{
		if (cond)
		{
			turnedOn = false;
		}
		else
		{
			turnedOn = true;
		}
	}

	private void EnableFlashLight(bool cond)
	{
		if (cond)
		{
			lightSource.gameObject.SetActive(value: true);
			return;
		}
		turnedOn = false;
		lightSource.gameObject.SetActive(value: false);
	}
}
