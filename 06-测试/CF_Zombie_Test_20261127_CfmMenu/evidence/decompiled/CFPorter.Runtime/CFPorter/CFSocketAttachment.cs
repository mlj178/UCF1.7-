using System;

namespace CFPorter;

[Serializable]
public class CFSocketAttachment
{
	public string name;

	public string socketName;

	public CFModelPartSpec model;

	public float[] localPos;

	public float[] localRotQuat;

	public string[] attachFxNames;
}
