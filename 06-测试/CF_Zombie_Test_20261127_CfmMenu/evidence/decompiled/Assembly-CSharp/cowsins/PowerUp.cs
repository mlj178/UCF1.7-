using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class PowerUp : Trigger
{
	[SerializeField]
	private bool reappears;

	[SerializeField]
	protected float reappearTime;

	[SerializeField]
	private Image Timer;

	[HideInInspector]
	public bool used;

	protected float timer;

	private Coroutine timerCoroutine;

	private void Start()
	{
		Timer?.gameObject.SetActive(value: false);
	}

	public override void TriggerStay(Collider other)
	{
		if (used)
		{
			return;
		}
		Interact(other.GetComponentInParent<PlayerDependencies>());
		if (!reappears)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		used = true;
		Timer?.gameObject.SetActive(value: true);
		if (timerCoroutine != null)
		{
			StopCoroutine(timerCoroutine);
		}
		timerCoroutine = StartCoroutine(StartTimerCoroutine());
	}

	private IEnumerator StartTimerCoroutine()
	{
		float timer = reappearTime;
		while (timer > 0f)
		{
			timer -= Time.deltaTime;
			if (Timer != null)
			{
				Timer.fillAmount = (reappearTime - timer) / reappearTime;
			}
			yield return null;
		}
		used = false;
		Timer?.gameObject.SetActive(value: false);
	}

	public virtual void Interact(PlayerDependencies player)
	{
	}
}
