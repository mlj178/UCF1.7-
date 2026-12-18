using System;

namespace CFPorter;

[Serializable]
public class CFFxBinding
{
	public string fxName;

	public string socketOrIndicator;

	public string explicitSocket;

	public int loopMode = 1;

	public bool isLoop = true;

	public string trigger = "always";
}
