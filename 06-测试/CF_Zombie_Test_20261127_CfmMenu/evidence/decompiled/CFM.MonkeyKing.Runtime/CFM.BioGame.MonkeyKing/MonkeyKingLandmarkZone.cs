using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

[RequireComponent(typeof(Collider))]
public class MonkeyKingLandmarkZone : MonoBehaviour
{
	public MonkeyKingSoundID LandmarkSoundID = MonkeyKingSoundID.Interact_LianHuaTai;

	public string LandmarkDisplayName = "LianHuaTai (Đài Sen)";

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
		if (componentInParent != null && componentInParent.IsAlive && componentInParent.SoundController != null)
		{
			componentInParent.SoundController.TryPlayLandmarkAudio(LandmarkSoundID);
		}
	}
}
