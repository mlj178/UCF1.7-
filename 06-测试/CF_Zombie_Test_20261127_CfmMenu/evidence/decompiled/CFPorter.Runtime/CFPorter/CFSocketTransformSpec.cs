using System;

namespace CFPorter;

[Serializable]
public class CFSocketTransformSpec
{
	public string name;

	public string boneName;

	public float[] localPos;

	public float[] localRotQuat;

	public float[] localScale;
}
