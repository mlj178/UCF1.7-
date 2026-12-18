using UnityEngine;
using UnityEngine.SceneManagement;

namespace CFBots;

public class CFMapInfo : MonoBehaviour
{
	public string displayName;

	public string sourceMap;

	public float mapScale = 2f;

	public float[] grYaw = new float[0];

	public float[] blYaw = new float[0];

	public static string CurrentTitle
	{
		get
		{
			CFMapInfo cFMapInfo = Object.FindAnyObjectByType<CFMapInfo>();
			if (!cFMapInfo)
			{
				if (!(SceneManager.GetActiveScene().path == "Assets/CFGame/Scenes/CF_Pyramid20_TDM.unity"))
				{
					return "Training Range";
				}
				return "Kim Tự Tháp 2.0";
			}
			return cFMapInfo.displayName;
		}
	}

	public static Quaternion Facing(CFBotMatch match, CFTeam team, Vector3 position)
	{
		CFMapInfo component = match.GetComponent<CFMapInfo>();
		Vector3[] array = ((team == CFTeam.GR) ? match.grSpawns : match.blSpawns);
		float[] array2 = ((!component) ? null : ((team == CFTeam.GR) ? component.grYaw : component.blYaw));
		float y = ((team != CFTeam.GR) ? 180 : 0);
		if (array != null && array2 != null && array.Length == array2.Length && array.Length != 0)
		{
			int num = 0;
			float num2 = float.MaxValue;
			for (int i = 0; i < array.Length; i++)
			{
				float sqrMagnitude = new Vector2(array[i].x - position.x, array[i].z - position.z).sqrMagnitude;
				if (sqrMagnitude < num2)
				{
					num2 = sqrMagnitude;
					num = i;
				}
			}
			y = array2[num];
		}
		return Quaternion.Euler(0f, y, 0f);
	}
}
