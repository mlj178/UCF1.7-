using UnityEngine;

[PreferBinarySerialization]
public class CFAllModelGeometry : ScriptableObject
{
	public string sourceResource;

	public string sha256;

	public Mesh[] meshes;
}
