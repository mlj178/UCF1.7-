using System;

namespace CFPorter;

[Serializable]
public class CFFxEmitterSpec
{
	public string fxType;

	public int fxId;

	public int linkFlags;

	public int linkedId;

	public string parentSocket;

	public string facingMode = "CameraFacing";

	public string updatePos = "Follow";

	public bool moveWithSystem = true;

	public float startTime;

	public float endTime;

	public bool continualLoop;

	public bool smoothShutdown;

	public string blendMode = "Additive";

	public string textureRelPath;

	public int spriteCols = 1;

	public int spriteRows = 1;

	public int spriteFrames = 1;

	public float spriteFps = 15f;

	public string modelFbxRelPath;

	public CFPieceMaterialSpec[] modelMaterials;

	public string animName;

	public string subFxName;

	public float[] offset;

	public float[] localRotQuat;

	public float[] rotateVel;

	public float[] minVel;

	public float[] maxVel;

	public float[] accel;

	public float friction;

	public string velocityType = "Random";

	public float emitInterval = 0.05f;

	public int particlesPerEmission = 1;

	public float minLifetime = 0.5f;

	public float maxLifetime = 1f;

	public float emitterRadius = 0.02f;

	public float trailLifespan = 0.25f;

	public float trailWidth = 0.08f;

	public float lightRadius = 3f;

	public float lightIntensity = 1.5f;

	public bool alignToVelocity;

	public bool faceCamera = true;

	public CFColorKeySpec[] colorKeys;

	public CFScaleKeySpec[] scaleKeys;
}
