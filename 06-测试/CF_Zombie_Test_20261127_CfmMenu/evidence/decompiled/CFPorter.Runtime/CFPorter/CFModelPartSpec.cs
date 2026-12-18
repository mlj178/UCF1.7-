using System;

namespace CFPorter;

[Serializable]
public class CFModelPartSpec
{
	public string name;

	public string sourceVfsPath;

	public string fbxRelPath;

	public float scale = 1f;

	public CFPieceMaterialSpec[] materials;

	public CFSocketTransformSpec[] sockets;

	public CFAnimClipSpec[] animations;
}
