using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

[RequireComponent(typeof(Collider))]
public class MonkeyKingSlideOrFanVolume : MonoBehaviour
{
	public bool IsFanFlyVolume = true;

	public Vector3 UpdraftVelocity = new Vector3(0f, 10f, 0f);

	private void Reset()
	{
		Collider component = GetComponent<Collider>();
		if (component != null)
		{
			component.isTrigger = true;
		}
	}

	private void OnTriggerEnter(Collider other)
	{
		MonkeyKingHeroPawn componentInParent = other.GetComponentInParent<MonkeyKingHeroPawn>();
		if (!(componentInParent == null))
		{
			if (IsFanFlyVolume)
			{
				componentInParent.SetInFanFlyVolume(inside: true);
			}
			else
			{
				componentInParent.SetInSlideVolume(inside: true);
			}
		}
	}

	private void OnTriggerStay(Collider other)
	{
		if (IsFanFlyVolume)
		{
			MonkeyKingHeroPawn componentInParent = other.GetComponentInParent<MonkeyKingHeroPawn>();
			if (componentInParent != null && componentInParent.IsAlive)
			{
				componentInParent.AddExternalImpulse(UpdraftVelocity * Time.deltaTime);
			}
		}
	}

	private void OnTriggerExit(Collider other)
	{
		MonkeyKingHeroPawn componentInParent = other.GetComponentInParent<MonkeyKingHeroPawn>();
		if (!(componentInParent == null))
		{
			if (IsFanFlyVolume)
			{
				componentInParent.SetInFanFlyVolume(inside: false);
			}
			else
			{
				componentInParent.SetInSlideVolume(inside: false);
			}
		}
	}
}
