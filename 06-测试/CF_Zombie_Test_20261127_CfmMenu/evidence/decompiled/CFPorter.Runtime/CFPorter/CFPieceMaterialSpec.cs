using System;

namespace CFPorter;

[Serializable]
public class CFPieceMaterialSpec
{
	public string pieceName;

	public string materialName;

	public string albedoTexRelPath;

	public string specularTexRelPath;

	public string normalTexRelPath;

	public string alphaTexRelPath;

	public string envCubeTexRelPath;

	public string overlayTexRelPath;

	public string overlayMaskTexRelPath;

	public string blendMode = "Opaque";

	public bool twoSided;

	public bool unlit;

	public bool uvClamp;

	public bool hasVipShader;

	public float lightBrightness = 1f;

	public float diffuseBoost;

	public float ambientLight = 0.15f;

	public float specularPower = 6f;

	public float specularScale = 1f;

	public bool specularBacklight = true;

	public float specularLength;

	public float envCubeBrightness;

	public float halfLambertPower = 2f;

	public float halfLambertBase = 0.5f;

	public float reflectionIndex = 0.5f;

	public float refractionIndex = 0.4f;

	public float cubeRotYDeg;

	public float uvPanSpeedU;

	public float uvPanSpeedV;

	public float tileX = 1f;

	public float tileY = 1f;
}
