using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class Experience : Trigger
{
	[SerializeField]
	private float minXp;

	[SerializeField]
	private float maxXp;

	[SerializeField]
	[Tooltip("Sound on picking up ")]
	private AudioClip pickUpSFX;

	public UnityEvent onCollect;

	[SerializeField]
	private Transform graphics;

	[Tooltip("Apply the selected effect")]
	public bool rotates;

	[Tooltip("Apply the selected effect")]
	public bool translates;

	[Tooltip("Change the speed of the selected effect")]
	[SerializeField]
	private float rotationSpeed;

	[Tooltip("Change the speed of the selected effect")]
	[SerializeField]
	private float translationSpeed;

	private float timer;

	public override void TriggerEnter(Collider other)
	{
		PlayerDependencies componentInParent = other.GetComponentInParent<PlayerDependencies>();
		if (!(componentInParent == null) && componentInParent.ProgressionManager.UseExperience)
		{
			onCollect?.Invoke();
			float amount = Random.Range(minXp, maxXp);
			componentInParent.ProgressionManager.experienceService.AddExperience(amount);
			SoundManager.Instance.PlaySound(pickUpSFX, 0f, 0f, randomPitch: false);
			SpawnService.Despawn(base.gameObject);
		}
	}

	private void Update()
	{
		Movement();
	}

	private void Movement()
	{
		if (rotates || translates)
		{
			if (rotates)
			{
				graphics.Rotate(Vector3.up * rotationSpeed * Time.deltaTime);
			}
			if (translates)
			{
				timer += Time.deltaTime * translationSpeed;
				float num = Mathf.Sin(timer) / 2000f;
				graphics.transform.localPosition = new Vector3(graphics.transform.localPosition.x, graphics.transform.localPosition.y + num, graphics.transform.localPosition.z);
			}
		}
	}
}
