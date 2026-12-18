using System;
using UnityEngine;

namespace CFBots;

[Serializable]
public class CFHeroFxKey
{
	public bool projectGroundFire;

	public bool sourceSpriteDimensions;

	public bool sourceParticleGeometry;

	public bool sourceAttachmentFallback;

	public bool sourceCameraJitter;

	public float jitterInnerRadius;

	public float jitterOuterRadius;

	public bool sourceSocketOrientation;

	public bool sourceModelTransform;

	public bool syncModelToKey;

	public bool syncKeyToModel;

	public bool overrideModelLength;

	public string modelAnimation;

	public float modelAnimationLength;

	public Vector3 modelNormal = Vector3.forward;

	public bool nativeParticles;

	public bool particlesMoveWithSystem;

	public bool smoothShutdown;

	public bool rotateParticles;

	public int particleShape;

	public int particleVelocityMode;

	public float innerRadius;

	public float minAngularVelocity;

	public float maxAngularVelocity;

	public Vector3 emissionPlane = Vector3.up;

	public Vector3 additionalAcceleration;

	public string kind;

	public string attach;

	public float fps = 15f;

	public float start;

	public float end;

	public float interval = 0.03f;

	public float lifeMin = 0.1f;

	public float lifeMax = 0.2f;

	public float radius;

	public float gravity;

	public float scale = 1f;

	public int count = 1;

	public int facing;

	public int positionMode;

	public bool follow = true;

	public Vector3 offset;

	public Vector3 rotation;

	public Vector3 velocityMin;

	public Vector3 velocityMax;

	public GameObject model;

	public Material material;

	public Material[] materials = Array.Empty<Material>();

	public Texture2D[] frames = Array.Empty<Texture2D>();

	public AnimationCurve sizes = AnimationCurve.Constant(0f, 1f, 1f);

	public Gradient colors = new Gradient();

	public CFHeroFxKey PresentationCopy()
	{
		return (CFHeroFxKey)MemberwiseClone();
	}
}
