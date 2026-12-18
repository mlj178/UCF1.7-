using System;
using UnityEngine;

[CreateAssetMenu(menuName = "CF/Recoil profile")]
public class CFRecoilProfile : ScriptableObject
{
	[Serializable]
	public struct RecoverRow
	{
		public int ammo;

		public float recover;

		public float decay;
	}

	[Serializable]
	public struct DirectionRow
	{
		public int ammo;

		public float left;

		public float center;

		public float right;
	}

	[Tooltip("Static reconstruction of UnityCrossFire 1.7.2; not verified VTC source.")]
	public string source = "UnityCrossFire 1.7.2 / WeaponData_Gun";

	public float[] perturbMin;

	public float[] perturbMax;

	public float[] detailPerturbShot;

	public float[] detailReactYawShot;

	public float[] detailReactPitchShot;

	public float[] fullReactYaw;

	public float[] fullReactPitch;

	public RecoverRow[] yaw;

	public RecoverRow[] pitch;

	public DirectionRow[] directions;

	public float mirrorProbability = 0.5f;

	public float visualMultiplier = 0.75f;

	public float decreaseSpeed;

	public float increaseRepeat;

	public float increaseOneshot;

	public float increaseOneshotOver;

	public float circleMax;

	public float tapMin;

	public float tapMax;

	public int tapShotCount;

	public float shotsPerMinute;

	public float Value(float[] values, int posture)
	{
		return values[Mathf.Clamp(posture, 0, 4)];
	}

	public RecoverRow Rate(RecoverRow[] rows, int shots)
	{
		for (int i = 0; i < rows.Length; i++)
		{
			RecoverRow result = rows[i];
			if (shots <= result.ammo)
			{
				return result;
			}
		}
		return rows[^1];
	}
}
