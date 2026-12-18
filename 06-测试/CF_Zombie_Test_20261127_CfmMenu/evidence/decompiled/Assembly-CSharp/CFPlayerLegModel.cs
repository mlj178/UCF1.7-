using System;
using CFBots;
using UnityEngine;

public sealed class CFPlayerLegModel : MonoBehaviour
{
	public CFBotAnimation animationPlayer;

	public float referenceHeight = 2f;

	public float soleOffset;

	public Transform[] soles;

	[NonSerialized]
	public Renderer[] firstPersonRenderers;

	[NonSerialized]
	public Vector3[] rootAnchors;

	[NonSerialized]
	public Quaternion[] rootRotations;

	[NonSerialized]
	public Transform pelvis;

	[NonSerialized]
	public Transform[] knees;
}
