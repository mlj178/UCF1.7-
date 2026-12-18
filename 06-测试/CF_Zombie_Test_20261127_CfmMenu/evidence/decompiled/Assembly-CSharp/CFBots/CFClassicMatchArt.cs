using UnityEngine;

namespace CFBots;

public class CFClassicMatchArt : ScriptableObject
{
	public Texture2D goalsGR;

	public Texture2D goalsBL;

	public Texture2D middleWhite;

	public Texture2D middleGray;

	public Texture2D smallGray;

	public Texture2D spectateMain;

	public Texture2D spectateUnder;

	public Sprite skull;

	public Sprite headshot;

	public Sprite bodyHit;

	public Sprite knifeHit;

	public Rect[] middleUV;

	public Rect[] smallUV;

	public static CFClassicMatchArt Load()
	{
		return Resources.Load<CFClassicMatchArt>("CFClassicMatchPresentation");
	}
}
