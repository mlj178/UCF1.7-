using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public class CFNanoOriginalHudArt : ScriptableObject
{
	[Serializable]
	public class Entry
	{
		public CFNanoHeroKind kind;

		public int characterType;

		public Texture2D hpBackground;

		public Texture2D hpLine;

		public Texture2D scoreIcon;

		public Sprite hpEffect;

		public Sprite portrait;

		public Sprite selectionCard;
	}

	[Serializable]
	public class ExtraAsset
	{
		public string name;

		public Sprite sprite;
	}

	public Texture2D damage100;

	public Texture2D damage500;

	public Texture2D damageStar;

	public Texture2D damageCollect;

	public Texture2D damagePopup;

	public AudioClip damage1000Sound;

	public Entry[] heroes = Array.Empty<Entry>();

	public Sprite selectBackground;

	public Sprite slotBackground;

	public Sprite slotCover;

	public Sprite topBoard;

	public Sprite topBoardZombie;

	public Sprite numberDisabled;

	public Sprite[] numberBadges = Array.Empty<Sprite>();

	public Texture2D topScoreDigits;

	public Texture2D topTimeDigits;

	public Texture2D topSmallDigits;

	public Texture2D topMiddleDigits;

	public Texture2D topMiddleWhiteDigits;

	public Texture2D topPips;

	public Vector2 topBoardSize = new Vector2(256f, 64f);

	public Vector2 topScoreGlyphSize = new Vector2(21f, 32f);

	public Vector2 topTimeGlyphSize = new Vector2(22f, 32f);

	public ExtraAsset[] extras = Array.Empty<ExtraAsset>();

	private static CFNanoOriginalHudArt cached;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetCache()
	{
		cached = null;
	}

	public static CFNanoOriginalHudArt Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFNanoOriginalHudArt>("CFNanoOriginalHudArt");
		}
		return cached;
	}

	public Entry Hero(CFNanoHeroKind kind)
	{
		return heroes.FirstOrDefault((Entry x) => x.kind == kind);
	}

	public Sprite Extra(string name)
	{
		return extras.FirstOrDefault((ExtraAsset x) => string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase))?.sprite;
	}
}
