using UnityEngine;

namespace CFPorter;

public class CFFxEventRelay : MonoBehaviour
{
	private CFFxPlayer _player;

	public void OnCFAnimEvent(string payload)
	{
		if (_player == null)
		{
			_player = GetComponentInParent<CFFxPlayer>();
		}
		if (_player != null)
		{
			_player.OnCFAnimEvent(payload);
		}
	}
}
