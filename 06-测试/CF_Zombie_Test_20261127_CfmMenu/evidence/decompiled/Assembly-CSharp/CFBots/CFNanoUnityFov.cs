using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1980)]
public sealed class CFNanoUnityFov : MonoBehaviour
{
	private CFNanoActor actor;

	private CFNanoRole role;

	private int nanoType;

	private Camera camera;

	private CameraFOVManager manager;

	private float baseline;

	private float start;

	private float duration;

	private float target;

	private bool active;

	public void Begin(CFNanoActor owner, float value, float seconds)
	{
		Restore();
		if ((bool)owner && owner.IsPlayer)
		{
			actor = owner;
			role = owner.Role;
			nanoType = owner.NanoType;
			camera = owner.Player.GetComponent<WeaponController>().MainCamera;
			manager = camera.GetComponent<CameraFOVManager>();
			baseline = camera.fieldOfView;
			target = value;
			duration = seconds;
			start = Time.time;
			active = true;
		}
	}

	private void LateUpdate()
	{
		if (!active)
		{
			return;
		}
		if (!actor || !actor.Alive || !actor.Mode.Fighting || actor.Role != role || actor.NanoType != nanoType)
		{
			Restore();
			return;
		}
		float num = Time.time - start;
		if (num >= duration)
		{
			Restore();
			return;
		}
		float num2 = ((num < 0.5f) ? Mathf.Lerp(baseline, target, num / 0.5f) : ((num > duration - 0.25f) ? Mathf.Lerp(target, baseline, (num - duration + 0.25f) / 0.25f) : target));
		if ((bool)manager)
		{
			manager.SetImmediate(num2);
		}
		else
		{
			camera.fieldOfView = num2;
		}
	}

	public void Restore()
	{
		if (active && (bool)camera)
		{
			if ((bool)manager)
			{
				manager.SetImmediate(baseline);
			}
			else
			{
				camera.fieldOfView = baseline;
			}
		}
		active = false;
	}

	private void OnDisable()
	{
		Restore();
	}
}
