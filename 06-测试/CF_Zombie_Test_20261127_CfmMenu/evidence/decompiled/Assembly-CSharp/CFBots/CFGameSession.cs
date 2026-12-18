using UnityEngine;

namespace CFBots;

public static class CFGameSession
{
	public const string Menu = "Assets/CFGame/Scenes/CF_MainMenu.unity";

	public const string Pyramid = "Assets/CFGame/Scenes/CF_Pyramid20_TDM.unity";

	public const string Training = "Assets/CFBots/Scenes/CF_Bot_Training.unity";

	public static string CharacterGR = "default";

	public static string CharacterBL = "default";

	public static int Map;

	public static int Mode;

	public static int GR = 3;

	public static int BL = 4;

	public static int Goal = 100;

	public static int Minutes = 10;

	public static CFTeam Team = CFTeam.GR;

	public static float Difficulty = 0.5f;

	public static bool Pending;

	public static readonly string[] MapPaths = new string[7] { "Assets/CFGame/Scenes/CF_Pyramid20_TDM.unity", "Assets/CFGame/Scenes/CF_TransportShip20_TDM.unity", "Assets/CFGame/Scenes/CF_BootCamp_TDM.unity", "Assets/CFGame/Scenes/CF_SubmarineBay_TDM.unity", "Assets/CFGame/Scenes/CF_Fortress_TDM.unity", "Assets/CFGame/Scenes/CF_KhuVuc13_TDM.unity", "Assets/CFGame/Scenes/CF_TruongBinh_TDM.unity" };

	public static readonly string[] MapTitles = new string[7] { "KIM TỰ THÁP 2.0", "TÀU CHỞ HÀNG 2.0", "BOOTCAMP", "SUBMARINE BAY", "FORTRESS", "KHU VỰC 13 · WORKSHOP", "TRẬN TRƯỜNG BÌNH · WORKSHOP" };

	public static string SelectedMapPath => MapPaths[Mathf.Clamp(Map, 0, MapPaths.Length - 1)];

	public static string MapTitle => MapTitles[Mathf.Clamp(Map, 0, MapTitles.Length - 1)];

	public static void Read()
	{
		Map = PlayerPrefs.GetInt("CF.Map", 0);
		CharacterGR = PlayerPrefs.GetString("CF.Character.GR", "default");
		CharacterBL = PlayerPrefs.GetString("CF.Character.BL", "default");
		Mode = PlayerPrefs.GetInt("CF.Mode", 0);
		GR = PlayerPrefs.GetInt("CF.GR", 3);
		BL = PlayerPrefs.GetInt("CF.BL", 4);
		Team = (CFTeam)Mathf.Clamp(PlayerPrefs.GetInt("CF.Team", 0), 0, 1);
		Goal = PlayerPrefs.GetInt("CF.Goal", 100);
		Minutes = PlayerPrefs.GetInt("CF.Minutes", 10);
		Difficulty = PlayerPrefs.GetFloat("CF.Difficulty", 0.5f);
		Clamp();
	}

	public static void Clamp()
	{
		Map = Mathf.Clamp(Map, 0, MapPaths.Length - 1);
		Mode = Mathf.Clamp(Mode, 0, 2);
		GR = Mathf.Clamp(GR, 0, 64);
		BL = Mathf.Clamp(BL, 0, 64 - GR);
		Goal = Mathf.Clamp(Goal, 1, 500);
		Minutes = Mathf.Clamp(Minutes, 1, 60);
	}

	public static void Save()
	{
		Clamp();
		PlayerPrefs.SetInt("CF.Map", Map);
		PlayerPrefs.SetString("CF.Character.GR", CharacterGR);
		PlayerPrefs.SetString("CF.Character.BL", CharacterBL);
		PlayerPrefs.SetInt("CF.Mode", Mode);
		PlayerPrefs.SetInt("CF.GR", GR);
		PlayerPrefs.SetInt("CF.BL", BL);
		PlayerPrefs.SetInt("CF.Team", (int)Team);
		PlayerPrefs.SetInt("CF.Goal", Goal);
		PlayerPrefs.SetInt("CF.Minutes", Minutes);
		PlayerPrefs.SetFloat("CF.Difficulty", Difficulty);
		PlayerPrefs.Save();
	}

	public static void Apply(CFBotMatch match)
	{
		if (Pending)
		{
			Clamp();
			match.grCount = GR;
			match.blCount = BL;
			match.playerTeam = Team;
			match.ability = Difficulty;
			Pending = false;
		}
	}
}
