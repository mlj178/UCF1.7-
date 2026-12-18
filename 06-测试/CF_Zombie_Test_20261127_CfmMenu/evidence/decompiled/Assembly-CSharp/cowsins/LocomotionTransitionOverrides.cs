using System;
using UnityEngine;

namespace cowsins;

[Serializable]
public class LocomotionTransitionOverrides
{
	public bool overrideTransitions;

	[Range(0.1f, 10f)]
	public float idleToWalkSpeed = 2f;

	[Range(0.1f, 10f)]
	public float walkToIdleSpeed = 2f;

	[Range(0.1f, 10f)]
	public float walkToRunSpeed = 2f;

	[Range(0.1f, 10f)]
	public float runToWalkSpeed = 2f;
}
