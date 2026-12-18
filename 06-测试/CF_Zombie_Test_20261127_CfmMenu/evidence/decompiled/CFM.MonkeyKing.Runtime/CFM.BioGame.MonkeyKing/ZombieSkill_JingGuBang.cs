namespace CFM.BioGame.MonkeyKing;

public class ZombieSkill_JingGuBang
{
	private readonly MonkeyKingHeroPawn _ownerPawn;

	public int SkillID => 10022;

	public uint SkillEffect1PID => 0u;

	public uint SkillEffect3PID => 0u;

	public bool IsActive { get; private set; }

	public ZombieSkill_JingGuBang(MonkeyKingHeroPawn ownerPawn)
	{
		_ownerPawn = ownerPawn;
	}

	public void StartSkill(bool isFirstPerson)
	{
		IsActive = true;
		if (isFirstPerson)
		{
			Start1PEffect();
		}
		else
		{
			Start3PEffect();
		}
	}

	public void StopSkill(bool isFirstPerson)
	{
		if (IsActive)
		{
			IsActive = false;
			if (isFirstPerson)
			{
				StopEffect1P();
			}
			else
			{
				StopEffect3P();
			}
		}
	}

	public void Start1PEffect()
	{
		if (_ownerPawn != null)
		{
			_ownerPawn.IsMonkeyJump = true;
		}
	}

	public void StopEffect1P()
	{
	}

	public void Start3PEffect()
	{
		if (_ownerPawn != null)
		{
			_ownerPawn.IsMonkeyJump = true;
		}
	}

	public void StopEffect3P()
	{
	}
}
