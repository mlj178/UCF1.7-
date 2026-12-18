using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

[RequireComponent(typeof(Collider))]
public class MonkeyKingBioTransportPortal : MonoBehaviour
{
	public Transform DestinationPoint;

	public float ReEnterCooldown = 1.2f;

	private float _nextAllowedTime;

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
		if (!(Time.time < _nextAllowedTime) && !(DestinationPoint == null))
		{
			MonkeyKingHeroPawn componentInParent = other.GetComponentInParent<MonkeyKingHeroPawn>();
			if (!(componentInParent == null) && componentInParent.IsAlive)
			{
				_nextAllowedTime = Time.time + ReEnterCooldown;
				componentInParent.EnterBioTransportVolume(DestinationPoint.position, DestinationPoint.rotation);
			}
		}
	}
}
