using System.Collections.Generic;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFTeamMember : MonoBehaviour
{
	public CFTeam team;

	public PlayerStats player;

	public CFBotAgent bot;

	public static readonly HashSet<CFTeamMember> All = new HashSet<CFTeamMember>();

	public bool Alive
	{
		get
		{
			CFNanoActor component = GetComponent<CFNanoActor>();
			if ((object)component == null || !component.Mode)
			{
				if (!player)
				{
					if ((bool)bot)
					{
						return !bot.IsDead;
					}
					return false;
				}
				return !player.IsDead;
			}
			return component.Alive;
		}
	}

	public Vector3 AimPoint
	{
		get
		{
			CFNanoActor component = GetComponent<CFNanoActor>();
			if ((object)component == null || !component.Mode)
			{
				if (!player)
				{
					if (!bot)
					{
						return base.transform.position + Vector3.up * 1.25f;
					}
					return bot.ChestPoint;
				}
				return player.transform.position + Vector3.up * 0.45f;
			}
			return component.AimPoint;
		}
	}

	public Vector3 Eye
	{
		get
		{
			CFNanoActor component = GetComponent<CFNanoActor>();
			if ((object)component == null || !component.Mode)
			{
				if (!player)
				{
					if (!bot)
					{
						return base.transform.position + Vector3.up * 1.65f;
					}
					return bot.EyePoint;
				}
				return player.GetComponent<WeaponController>().MainCamera.transform.position;
			}
			return component.Eye;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetRegistry()
	{
		All.Clear();
	}

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
	}
}
