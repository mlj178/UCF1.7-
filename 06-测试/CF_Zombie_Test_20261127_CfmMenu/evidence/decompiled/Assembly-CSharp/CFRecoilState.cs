using UnityEngine;

public sealed class CFRecoilState
{
	public readonly CFRecoilProfile profile;

	public float yaw;

	public float pitch;

	public float yawTarget;

	public float pitchTarget;

	public float circle;

	public float shotCircle;

	public float lastTarget;

	public int shots;

	public int direction;

	public int shortTaps;

	public int longTaps;

	private int previousCircleShots;

	private int previousCircleTaps;

	private bool mirror;

	private float triggerTime;

	private float previousTriggerTime;

	private float lastShot = -100f;

	public Vector2 Degrees => new Vector2(pitch, yaw) * 57.29578f;

	public CFRecoilState(CFRecoilProfile profile)
	{
		this.profile = profile;
	}

	public void BeginTrigger(float time)
	{
		triggerTime = time;
	}

	public void EndTrigger()
	{
		shots = 0;
	}

	public void Reset()
	{
		yaw = (pitch = (yawTarget = (pitchTarget = (circle = (shotCircle = (lastTarget = 0f))))));
		shots = (direction = (shortTaps = (longTaps = (previousCircleShots = (previousCircleTaps = 0)))));
		lastShot = -100f;
		triggerTime = (previousTriggerTime = 0f);
	}

	public void Fire(float time, int posture, float mirrorRandom, float directionRandom)
	{
		shots++;
		float num = time - lastShot;
		if (triggerTime == previousTriggerTime)
		{
			shortTaps = (longTaps = 0);
		}
		else if (num <= profile.tapMin)
		{
			shots = ++shortTaps;
		}
		else if (num < profile.tapMax)
		{
			shots = ++longTaps;
		}
		else
		{
			shortTaps = (longTaps = 0);
		}
		lastShot = time;
		previousTriggerTime = triggerTime;
		float num2 = ((circle > 0f) ? circle : (1f - profile.Value(profile.detailPerturbShot, posture)));
		if (shots == 1)
		{
			mirror = mirrorRandom <= profile.mirrorProbability;
		}
		CFRecoilProfile.DirectionRow directionRow = profile.directions[profile.directions.Length - 1];
		CFRecoilProfile.DirectionRow[] directions = profile.directions;
		for (int i = 0; i < directions.Length; i++)
		{
			CFRecoilProfile.DirectionRow directionRow2 = directions[i];
			if (shots <= directionRow2.ammo)
			{
				directionRow = directionRow2;
				break;
			}
		}
		direction = ((directionRandom < directionRow.left) ? (-1) : ((!(directionRandom < directionRow.left + directionRow.center)) ? 1 : 0));
		if (mirror)
		{
			direction = -direction;
		}
		yawTarget = yaw - (float)direction * (num2 + 0.15f) * profile.Value(profile.detailReactYawShot, posture);
		pitchTarget = pitch - (num2 + 0.15f) * profile.Value(profile.detailReactPitchShot, posture);
	}

	private static void Axis(ref float current, ref float target, float limit, float dt, CFRecoilProfile.RecoverRow rate, bool horizontal)
	{
		if ((horizontal ? (0f - Mathf.Abs(current)) : current) < limit)
		{
			target = 0f;
		}
		if (target != 0f)
		{
			current = Mathf.MoveTowards(current, target, dt * rate.decay * 100f);
			if (current == target)
			{
				target = 0f;
			}
		}
		else
		{
			current = Mathf.MoveTowards(current, 0f, dt * rate.recover * 100f);
		}
	}

	public void Tick(float dt, int posture)
	{
		while (dt > 0f)
		{
			float num = Mathf.Min(dt, 0.004166667f);
			Step(num, posture);
			dt -= num;
		}
	}

	private void Step(float dt, int posture)
	{
		Axis(ref yaw, ref yawTarget, profile.Value(profile.fullReactYaw, posture), dt, profile.Rate(profile.yaw, shots), horizontal: true);
		Axis(ref pitch, ref pitchTarget, profile.Value(profile.fullReactPitch, posture), dt, profile.Rate(profile.pitch, shots), horizontal: false);
		lastTarget = shotCircle;
		float num = 1f - profile.Value(profile.detailPerturbShot, posture);
		if (circle < num)
		{
			circle = (shotCircle = (lastTarget = num));
		}
		float num2 = circle;
		if (longTaps >= 1 && longTaps <= profile.tapShotCount && longTaps != previousCircleTaps)
		{
			shotCircle = num;
			num2 += (float)longTaps * profile.increaseOneshot;
		}
		else
		{
			if (longTaps > profile.tapShotCount && longTaps != previousCircleTaps)
			{
				num2 = num2 + num2 + (float)longTaps * profile.increaseOneshotOver;
			}
			else if (shots >= 1 && shots != previousCircleShots)
			{
				num2 = num2 + num2 + profile.increaseRepeat;
			}
			else if (num2 != num)
			{
				num2 -= dt * profile.decreaseSpeed;
			}
			shotCircle = num2;
		}
		circle = Mathf.Clamp(num2, 0f, profile.circleMax);
		shotCircle = Mathf.Clamp(shotCircle, 0f, profile.circleMax);
		previousCircleShots = shots;
		previousCircleTaps = longTaps;
	}

	public float Spread(int posture)
	{
		return Mathf.Lerp(profile.Value(profile.perturbMin, posture), profile.Value(profile.perturbMax, posture), Mathf.Clamp01(lastTarget));
	}
}
