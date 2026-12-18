using System;
using UnityEngine;

namespace CFBots;

[Serializable]
public sealed class CFCampRecord
{
	public string id;

	public string label;

	public Vector3 position;

	public Vector3 forward = Vector3.forward;

	public float radius = 3f;

	public int maxBots = 16;

	public bool available = true;

	public bool deleted;
}
