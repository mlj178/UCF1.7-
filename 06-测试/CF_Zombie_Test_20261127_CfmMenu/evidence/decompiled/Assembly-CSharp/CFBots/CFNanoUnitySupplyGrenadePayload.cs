using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFNanoUnitySupplyGrenadePayload : MonoBehaviour
{
	public bool stun;

	public GameObject explosion;

	private CFThrownDevice device;

	private float explodeAt;

	private bool fired;

	private IEnumerator Start()
	{
		yield return null;
		device = GetComponentInParent<CFThrownDevice>();
		if (!device)
		{
			base.enabled = false;
			yield break;
		}
		device.CancelInvoke();
		explodeAt = Time.time + 1.8f;
		Rigidbody component = device.GetComponent<Rigidbody>();
		if ((bool)component)
		{
			Vector3 vector = Vector3.RotateTowards((component.linearVelocity - Vector3.up * 3f).normalized, Vector3.up, MathF.PI * 4f / 45f, 0f);
			component.linearVelocity = vector * 26.5f;
			component.useGravity = false;
		}
	}

	private void FixedUpdate()
	{
		if ((bool)device && !fired && device.TryGetComponent<Rigidbody>(out var component))
		{
			component.AddForce(Physics.gravity * 0.3f, ForceMode.Acceleration);
		}
	}

	private void Update()
	{
		if (!device || fired || Time.time < explodeAt)
		{
			return;
		}
		fired = true;
		CFNanoActor cFNanoActor = (device.owner ? device.owner.GetComponent<CFNanoActor>() : null);
		CFNanoMode cFNanoMode = (cFNanoActor ? cFNanoActor.Mode : null);
		if ((bool)cFNanoMode)
		{
			foreach (CFNanoActor item in cFNanoMode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie))
			{
				float num = Vector3.Distance(device.transform.position, item.AimPoint);
				float num2 = (stun ? 14 : 13);
				if (!(num > num2) && !Physics.Linecast(device.transform.position, item.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					if (stun)
					{
						item.FrozenUntil = Mathf.Max(item.FrozenUntil, Time.time + 2f);
					}
					item.Hurt((float)(stun ? 100 : 2000) * Mathf.Clamp01(1f - num * 0.0983f), cFNanoActor, knife: false, head: false, device.damageWeapon);
				}
			}
		}
		if ((bool)explosion)
		{
			UnityEngine.Object.Destroy(UnityEngine.Object.Instantiate(explosion, device.transform.position, Quaternion.identity), 6f);
		}
		CFThrownDevice.PlaySoundAt(device.explosionSound, device.transform.position);
		UnityEngine.Object.Destroy(device.gameObject);
	}
}
