using System;
using UnityEngine;

namespace cowsins;

[CreateAssetMenu(fileName = "NewProceduralShot", menuName = "COWSINS/FPS ENGINE/New Procedural Shot Effect", order = 2)]
public class ProceduralShot_SO : ScriptableObject
{
	[Serializable]
	public struct Translation
	{
		[Tooltip("Translation on the X axis. The movement follows this Animation Curves from 0 to 1")]
		public AnimationCurve xTranslation;

		[Tooltip("Translation on the Y axis. The movement follows this Animation Curves from 0 to 1")]
		public AnimationCurve yTranslation;

		[Tooltip("Translation on the Z axis. The movement follows this Animation Curves from 0 to 1")]
		public AnimationCurve zTranslation;
	}

	[Serializable]
	public struct Rotation
	{
		[Tooltip("Rotation on the X axis. The movement follows this Animation Curves from 0 to 1")]
		public AnimationCurve xRotation;

		[Tooltip("Rotation on the Y axis. The movement follows this Animation Curves from 0 to 1")]
		public AnimationCurve yRotation;

		[Tooltip("Rotation on the Z axis. The movement follows this Animation Curves from 0 to 1")]
		public AnimationCurve zRotation;
	}

	[Range(0f, 2f)]
	public float playSpeed;

	public Translation translation;

	[Min(0f)]
	public Vector3 translationDistance;

	[Range(0f, 1f)]
	public float aimingTranslationMultiplier;

	public Rotation rotation;

	[Min(0f)]
	public Vector3 rotationDistance;

	[Range(0f, 1f)]
	public float aimingRotationMultiplier;
}
