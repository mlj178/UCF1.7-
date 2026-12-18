using System;
using UnityEngine;

[Serializable]
public class CFSourceNode
{
	public string name;

	public int parent;

	public int flags;

	public Matrix4x4 globalBind;
}
