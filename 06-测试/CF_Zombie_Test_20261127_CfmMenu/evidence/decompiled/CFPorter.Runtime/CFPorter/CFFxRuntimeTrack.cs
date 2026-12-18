using System;
using UnityEngine;

namespace CFPorter;

[Serializable]
public class CFFxRuntimeTrack
{
	public string groupName;

	public string fxType;

	public string trigger = "always";

	public string indicator = "";

	public int loopMode = 1;

	public GameObject targetObject;

	public ParticleSystem particleSys;

	public TrailRenderer trailRenderer;

	public Light pointLight;

	public Animator modelAnimator;

	public Renderer[] modelRenderers;

	public string modelAnimState;

	public float phaseLengthSec = 1f;

	public float startTime;

	public float endTime = 1f;

	public bool continualLoop = true;

	public bool isAdditive = true;

	public Vector3 baseScale = Vector3.one;

	public Vector3 rotateVelDegPerSec = Vector3.zero;

	public int spriteCols = 1;

	public int spriteRows = 1;

	public int spriteFrames = 1;

	public float spriteFps = 15f;

	public CFColorKeySpec[] colorKeys;

	public CFScaleKeySpec[] scaleKeys;

	[NonSerialized]
	public bool isPlaying;

	[NonSerialized]
	public bool hasEnteredWindow;

	[NonSerialized]
	public float elapsed;
}
