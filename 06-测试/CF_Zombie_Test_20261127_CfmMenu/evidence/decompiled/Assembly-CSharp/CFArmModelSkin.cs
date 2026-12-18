using System;
using UnityEngine;

public sealed class CFArmModelSkin : ScriptableObject
{
	[Serializable]
	public sealed class Part
	{
		public bool hand;

		public Mesh mesh;

		public string[] boneNames;
	}

	public string source;

	public Part[] parts;
}
