using UnityEngine;

namespace CFBots;

public sealed class CFBladeHunterArt : ScriptableObject
{
	public Texture2D healIcon;

	public Texture2D healDigits;

	public static CFBladeHunterArt Load()
	{
		return Resources.Load<CFBladeHunterArt>("CFBladeHunterArt");
	}
}
