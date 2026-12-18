using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(-250)]
public sealed class CFHeroGunRecoil : MonoBehaviour
{
	private CFNanoActor actor;

	private Vector2 kick;

	private int shots;

	private float lastShot = -100f;

	private CFRecoilProfile profile;

	public CFRecoilState State { get; private set; }

	public bool Active
	{
		get
		{
			if ((bool)actor && actor.IsPlayer && actor.Alive && (bool)actor.HeroRuntime && actor.HeroRuntime.UsesGun)
			{
				return actor.Mode.Fighting;
			}
			return false;
		}
	}

	public Vector2 CameraDegrees => ((State != null) ? (State.Degrees * profile.visualMultiplier) : Vector2.zero) + kick;

	public int Shots => shots;

	private int Posture
	{
		get
		{
			if (!actor)
			{
				return 0;
			}
			PlayerMovement component = actor.GetComponent<PlayerMovement>();
			Rigidbody component2 = actor.GetComponent<Rigidbody>();
			bool flag = (bool)component2 && Vector3.ProjectOnPlane(component2.linearVelocity, Vector3.up).sqrMagnitude > 0.04f;
			if (!component || component.Grounded)
			{
				if (!component || !component.IsCrouching)
				{
					if (!flag)
					{
						return 0;
					}
					return 2;
				}
				if (!flag)
				{
					return 1;
				}
				return 3;
			}
			return 4;
		}
	}

	public void Initialize(CFNanoActor value)
	{
		actor = value;
		kick = Vector2.zero;
		shots = 0;
		lastShot = -100f;
		profile = null;
		State = null;
		Weapon_SO weapon_SO = value?.HeroProfile?.weapon;
		if ((bool)weapon_SO && (bool)weapon_SO.weaponObject)
		{
			profile = weapon_SO.weaponObject.GetComponent<CFRecoil>()?.profile;
		}
		if ((bool)profile)
		{
			State = new CFRecoilState(profile);
		}
	}

	public void Shot(bool launcher = false)
	{
		if (!Active)
		{
			return;
		}
		shots++;
		float time = Time.time;
		if (State != null && !launcher)
		{
			if (time - lastShot > Mathf.Max(0.15f, actor.HeroProfile.fireInterval * 1.6f))
			{
				State.EndTrigger();
				State.BeginTrigger(time);
			}
			State.Fire(time, Posture, Random.value, Random.value);
			Vector2 vector = new Vector2(State.pitchTarget - State.pitch, State.yawTarget - State.yaw) * 57.29578f;
			vector.x = Mathf.Clamp(vector.x, -2.5f, 0f);
			vector.y = Mathf.Clamp(vector.y, -1.5f, 1.5f);
			kick += vector * ((Posture == 1 || Posture == 3) ? 0.24f : 0.3f);
		}
		else
		{
			float num = (launcher ? 2f : ((actor.HeroProfile.kind != CFNanoHeroKind.TopMasterHero) ? 0.7f : ((actor.HeroRuntime.FormIndex > 0) ? 2f : 1.5f)));
			kick += new Vector2(0f - num, (float)((shots % 4 < 2) ? 1 : (-1)) * num * 0.17f);
		}
		kick = new Vector2(Mathf.Max(-3f, kick.x), Mathf.Clamp(kick.y, -0.7f, 0.7f));
		lastShot = time;
	}

	private void Update()
	{
		if (!Active)
		{
			kick = Vector2.zero;
			State?.Reset();
		}
		else if (!PauseMenu.isPaused)
		{
			State?.Tick(Time.deltaTime, Posture);
			kick *= Mathf.Exp(-24f * Time.deltaTime);
			if (kick.sqrMagnitude < 1E-06f)
			{
				kick = Vector2.zero;
			}
			if (State != null && Time.time - lastShot > Mathf.Max(0.15f, actor.HeroProfile.fireInterval * 1.6f))
			{
				State.EndTrigger();
			}
		}
	}
}
