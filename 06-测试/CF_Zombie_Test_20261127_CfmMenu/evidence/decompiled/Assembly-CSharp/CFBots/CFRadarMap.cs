using UnityEngine;

namespace CFBots;

public class CFRadarMap : ScriptableObject
{
	public Texture2D texture;

	public Vector3 center;

	public float worldSpan = 100f;
}
