using UnityEngine;

namespace CFBots;

public class CFNanoLauncherRound : MonoBehaviour
{
	private void OnCollisionEnter(Collision collision)
	{
		CFThrownDevice component = GetComponent<CFThrownDevice>();
		if ((bool)component && !component.Activated)
		{
			component.Activate();
		}
	}

	private void OnDestroy()
	{
		Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if ((bool)renderer.sharedMaterial && renderer.sharedMaterial.name == "Nano generated 40mm material")
			{
				Object.Destroy(renderer.sharedMaterial);
			}
		}
	}
}
