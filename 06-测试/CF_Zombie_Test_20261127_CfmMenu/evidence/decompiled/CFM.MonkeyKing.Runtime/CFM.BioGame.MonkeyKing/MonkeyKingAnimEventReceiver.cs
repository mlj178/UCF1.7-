using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public class MonkeyKingAnimEventReceiver : MonoBehaviour
{
	private MonkeyKingHeroPawn _pawn;

	public void Bind(MonkeyKingHeroPawn pawn)
	{
		_pawn = pawn;
	}

	public void OnMonkeyFireAnimation_Heavy_3P()
	{
		if (_pawn == null)
		{
			_pawn = GetComponentInParent<MonkeyKingHeroPawn>();
		}
		if (_pawn != null)
		{
			_pawn.OnMonkeyFireAnimation_Heavy_3P();
		}
	}

	public void PlayRaiseSound()
	{
	}

	public void PlayFirstAttackSound()
	{
	}

	public void PlaySecondAttackSound()
	{
	}

	public void PlayStabSound()
	{
	}

	public void PlaySecondaryAttackSound()
	{
	}

	public void _PlayOneShot()
	{
	}
}
