using System;

namespace CFPorter;

[Serializable]
public class CFAnimEventSpec
{
	public float timeSec;

	public int frame;

	public string command;

	public string parsedType;

	public string parsedArg;

	public string parsedSocket;
}
