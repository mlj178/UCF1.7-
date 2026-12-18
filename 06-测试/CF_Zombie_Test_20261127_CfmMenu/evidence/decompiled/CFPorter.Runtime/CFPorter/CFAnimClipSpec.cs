using System;

namespace CFPorter;

[Serializable]
public class CFAnimClipSpec
{
	public string name;

	public float fps = 30f;

	public int frameCount;

	public float durationSec;

	public bool isLoop;

	public CFAnimEventSpec[] events;
}
