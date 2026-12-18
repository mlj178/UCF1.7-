using UnityEngine;

namespace cowsins;

public class AddonManager : MonoBehaviour
{
	[HideInInspector]
	public bool isInventoryAddonAvailable;

	[HideInInspector]
	public bool isSaveLoadAddonAvailable;

	[HideInInspector]
	public bool isMultiplayerAddonAvailable;

	[HideInInspector]
	public bool isMirrorAddonAvailable;

	public static AddonManager instance;

	private void Awake()
	{
		instance = this;
		isInventoryAddonAvailable = false;
		isSaveLoadAddonAvailable = false;
		isMultiplayerAddonAvailable = false;
		isMirrorAddonAvailable = true;
	}
}
