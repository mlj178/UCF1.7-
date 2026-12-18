using UnityEngine;

namespace CFZombiePort;

[CreateAssetMenu(menuName = "CF/Motion Library")]
public class CFMotionLibrary : ScriptableObject
{
	public string source;

	public string[] clipNames;

	public TextAsset[] clips;

	public string[] boneNames;
}
