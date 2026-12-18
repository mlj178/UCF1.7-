using System;

namespace CFPorter;

[Serializable]
public class CFCameraSpec
{
	public float fov = 45f;

	public float verticalFovDeg = 73.74f;

	public float aspect = 1.2f;

	public float[] pos = new float[3];

	public float[] rot = new float[3];

	public float[] pvPosLT = new float[3] { 0.49f, -0.13f, 0f };

	public float[] pvPosMeters = new float[3] { 0.0049f, -0.0013f, 0f };

	public float[] pvRotRad = new float[3] { -0.027f, 0.02f, 0f };

	public float[] pvRotDeg = new float[3] { -1.547f, 1.1459f, 0f };

	public bool flipEffect;
}
