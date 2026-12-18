using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNanoRoleAudio : MonoBehaviour
{
	private CFNanoActor actor;

	private AudioSource breath;

	private bool airborne;

	private float nextJump;

	private void LateUpdate()
	{
		if (!actor)
		{
			actor = GetComponent<CFNanoActor>();
		}
		if (!actor || !actor.Mode || !actor.Mode.Native)
		{
			return;
		}
		CFNanoNativeAssets native = actor.Mode.Native;
		if (!actor.IsPlayer)
		{
			return;
		}
		PlayerMovement component = actor.GetComponent<PlayerMovement>();
		bool flag = actor.Alive && actor.Zombie && (bool)component && !component.Grounded && actor.GetComponent<Rigidbody>().linearVelocity.y > 0.5f;
		if (flag && !airborne && Time.time > nextJump && (actor.Role == CFNanoRole.Terminator || actor.Role == CFNanoRole.MasterTerminator))
		{
			nextJump = Time.time + 0.6f;
			actor.PlaySound(native.termJump, 0.45f);
		}
		airborne = flag;
		if (actor.Alive && actor.Zombie && actor.Mode.Fighting && !PauseMenu.isPaused)
		{
			AudioClip audioClip = ((actor.Species == 2) ? native.femaleBreath : native.maleBreath);
			if (!breath)
			{
				breath = base.gameObject.AddComponent<AudioSource>();
				breath.playOnAwake = false;
				breath.loop = true;
				breath.spatialBlend = 0f;
			}
			if (breath.clip != audioClip)
			{
				breath.Stop();
				breath.clip = audioClip;
			}
			breath.volume = ((actor.HP / Mathf.Max(1f, actor.MaxHP) < 0.35f) ? 0.24f : 0.1f);
			if ((bool)audioClip && !breath.isPlaying)
			{
				breath.Play();
			}
		}
		else if ((bool)breath && breath.isPlaying)
		{
			breath.Stop();
		}
	}

	private void OnDisable()
	{
		if ((bool)breath)
		{
			breath.Stop();
		}
	}
}
