using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFZombieParasite : MonoBehaviour
{
	private CFNanoActor owner;

	private CFNanoActor target;

	private GameObject effect;

	private AudioSource heartbeat;

	private int round;

	private float expires;

	public float Remaining => Mathf.Max(0f, expires - Time.time);

	public static CFZombieParasite Infect(CFNanoActor source, CFNanoActor victim)
	{
		CFZombieParasite component = victim.GetComponent<CFZombieParasite>();
		if ((bool)component)
		{
			return component;
		}
		CFZombieParasite cFZombieParasite = victim.gameObject.AddComponent<CFZombieParasite>();
		cFZombieParasite.owner = source;
		cFZombieParasite.target = victim;
		cFZombieParasite.round = source.Mode.Round;
		cFZombieParasite.expires = Time.time + 5f;
		cFZombieParasite.effect = CFZombieWorldFx.Play(source, "3rd_n_parasitebomb_infection", victim.transform.position, 5f, repeat: true, victim.transform);
		cFZombieParasite.PlayHeartbeat();
		return cFZombieParasite;
	}

	private void PlayHeartbeat()
	{
		if (target.IsPlayer)
		{
			AudioClip audioClip = CFNanoCombatAudio.Load()?.parasiteHeartbeat;
			if ((bool)audioClip)
			{
				heartbeat = base.gameObject.AddComponent<AudioSource>();
				heartbeat.playOnAwake = false;
				heartbeat.spatialBlend = 0f;
				heartbeat.clip = audioClip;
				heartbeat.volume = 0.65f;
				heartbeat.Play();
			}
		}
	}

	private void StopHeartbeat()
	{
		if ((bool)heartbeat)
		{
			heartbeat.Stop();
			Object.Destroy(heartbeat);
			heartbeat = null;
		}
	}

	public void Cure()
	{
		StopHeartbeat();
		if ((bool)target && (bool)target.Mode)
		{
			CFZombieWorldFx.Play(target, "3rd_n_parasitebomb_clear", target.transform.position);
		}
		if ((bool)effect)
		{
			Object.Destroy(effect);
		}
		Object.Destroy(this);
	}

	private void Update()
	{
		if (!owner || !target || !target.Alive || target.Zombie || target.Role == CFNanoRole.Hero || !target.Mode.Fighting || target.Mode.Round != round)
		{
			Cure();
		}
		else if (!PauseMenu.isPaused && Time.time >= expires)
		{
			target.NanoArmor = false;
			target.InvulnerableUntil = Mathf.Min(target.InvulnerableUntil, Time.time);
			owner.Mode.Infection(owner, target);
			Cure();
		}
	}

	private void OnDisable()
	{
		StopHeartbeat();
		if ((bool)effect)
		{
			Object.Destroy(effect);
		}
	}
}
