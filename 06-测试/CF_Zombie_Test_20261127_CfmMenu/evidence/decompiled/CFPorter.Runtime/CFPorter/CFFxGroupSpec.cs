using System;

namespace CFPorter;

[Serializable]
public class CFFxGroupSpec
{
	public string name;

	public float phaseLengthSec;

	public CFFxEmitterSpec[] emitters;
}
