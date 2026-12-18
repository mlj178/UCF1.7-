using UnityEngine;

namespace cowsins;

public class CrosshairShape : MonoBehaviour
{
	[SerializeField]
	private CrosshairParts defaultCrosshairParts;

	private CrosshairParts currentCrosshairParts;

	public string presetName;

	public CrosshairParts DefaultCrosshairParts => defaultCrosshairParts;

	public CrosshairParts CurrentCrosshairParts => currentCrosshairParts;

	private void Awake()
	{
		SetCrosshair(defaultCrosshairParts);
	}

	public void SetCrosshair(CrosshairParts parts)
	{
		if (parts == null)
		{
			ResetCrosshairToDefault();
		}
		else
		{
			currentCrosshairParts = parts;
		}
	}

	public void ResetCrosshairToDefault()
	{
		currentCrosshairParts = defaultCrosshairParts;
	}
}
