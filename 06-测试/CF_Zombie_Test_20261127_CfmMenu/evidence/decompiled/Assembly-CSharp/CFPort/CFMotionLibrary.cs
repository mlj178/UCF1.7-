using UnityEngine;

namespace CFPort;

[CreateAssetMenu(menuName = "CF/Motion Library")]
public class CFMotionLibrary : ScriptableObject
{
	public string source;

	public string[] clipNames;

	public TextAsset[] clips;
}
