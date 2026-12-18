using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNanoAssets : ScriptableObject
{
	public GameObject[] red;

	public GameObject[] hulk;

	public GameObject[] nurses;

	public GameObject nurse;

	public GameObject terminator;

	public GameObject master;

	public GameObject heroBody;

	public GameObject nanoHands;

	public GameObject heroHands;

	public GameObject terminatorHands;

	public GameObject masterHands;

	public GameObject hulkHands;

	public GameObject nurseHands;

	public GameObject grenadeRound;

	public GameObject[] redStageHands;

	public GameObject[] hulkStageHands;

	public GameObject[] nurseStageHands;

	public Texture2D spark;

	public Texture2D fireball;

	public Texture2D[] shieldFrames;

	public Sprite[] hud;

	public Weapon_SO claws;

	public Weapon_SO blades;

	public Weapon_SO gatling;

	public Weapon_SO launcher;

	public AudioClip hitSound;

	public AudioClip alarm;

	public AudioClip meleeHit;

	public AudioClip heroSelect;

	public AudioClip nanoSelect;

	public AudioClip terminatorAppear;

	public AudioClip heroReady;

	public AudioClip terminatorDeath;

	public AudioClip fireballSound;

	public AudioClip launcherShot;

	public AudioClip roar;

	public AudioClip[] clawSwings;

	public AudioClip[] heroSwings;

	[NonSerialized]
	private Dictionary<string, Sprite> screenSprites;

	public GameObject Hands(CFNanoRole role, int level, int species)
	{
		switch (role)
		{
		case CFNanoRole.Hero:
			return heroHands;
		case CFNanoRole.Terminator:
			return terminatorHands;
		case CFNanoRole.MasterTerminator:
			return masterHands;
		default:
		{
			GameObject[] array = species switch
			{
				2 => nurseStageHands, 
				1 => hulkStageHands, 
				_ => redStageHands, 
			};
			if (array == null || array.Length != 3 || !array[Mathf.Clamp(level - 1, 0, 2)])
			{
				return species switch
				{
					2 => nurseHands, 
					1 => hulkHands, 
					_ => nanoHands, 
				};
			}
			return array[Mathf.Clamp(level - 1, 0, 2)];
		}
		}
	}

	public Sprite Icon(string name)
	{
		return hud.FirstOrDefault((Sprite s) => (bool)s && s.name == name);
	}

	public Sprite ScreenOverlay(string name)
	{
		Sprite sprite = Icon(name);
		if (!sprite || sprite.rect.width != 1024f || sprite.rect.height != 1024f)
		{
			return sprite;
		}
		if (screenSprites == null)
		{
			screenSprites = new Dictionary<string, Sprite>();
		}
		if (!screenSprites.TryGetValue(name, out var value) || !value)
		{
			value = Sprite.Create(sprite.texture, new Rect(sprite.rect.x, sprite.rect.y + 424f, 800f, 600f), new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
			value.name = name + " viewport 800x600";
			value.hideFlags = HideFlags.DontSave;
			screenSprites[name] = value;
		}
		return value;
	}

	private void OnDisable()
	{
		if (screenSprites == null)
		{
			return;
		}
		foreach (Sprite value in screenSprites.Values)
		{
			if ((bool)value)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(value);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
		}
		screenSprites.Clear();
	}

	public GameObject Body(CFNanoRole role, int level, int species)
	{
		switch (role)
		{
		default:
			if (species != 2)
			{
				return ((species == 1) ? hulk : red)[Mathf.Clamp(level - 1, 0, 2)];
			}
			if (nurses == null || nurses.Length < 3)
			{
				return nurse;
			}
			return nurses[Mathf.Clamp(level - 1, 0, 2)];
		case CFNanoRole.Hero:
			return heroBody;
		case CFNanoRole.Terminator:
			return terminator;
		case CFNanoRole.MasterTerminator:
			return master;
		}
	}

	public static CFNanoAssets Load()
	{
		return Resources.Load<CFNanoAssets>("CFNano4Assets");
	}
}
