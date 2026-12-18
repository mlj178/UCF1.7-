using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class CFAllLibraryViewer : MonoBehaviour
{
	public CFAllWeaponDefinition[] weapons;

	public int weaponIndex;

	public int animationIndex;

	public bool blackList;

	public string currentWeapon;

	public string currentAnimation;

	private GameObject active;

	private CFNativeWeaponPlayer player;

	private int shown = -1;

	private int shownAnimation = -1;

	private bool shownSide;

	private static bool Down(KeyCode key)
	{
		Keyboard current = Keyboard.current;
		if (current == null)
		{
			return false;
		}
		return key switch
		{
			KeyCode.DownArrow => current.downArrowKey.wasPressedThisFrame, 
			KeyCode.UpArrow => current.upArrowKey.wasPressedThisFrame, 
			KeyCode.LeftArrow => current.leftArrowKey.wasPressedThisFrame, 
			KeyCode.RightArrow => current.rightArrowKey.wasPressedThisFrame, 
			KeyCode.Tab => current.tabKey.wasPressedThisFrame, 
			KeyCode.R => current.rKey.wasPressedThisFrame, 
			KeyCode.I => current.iKey.wasPressedThisFrame, 
			KeyCode.Space => current.spaceKey.wasPressedThisFrame, 
			_ => false, 
		};
	}

	private static bool Primary()
	{
		return Mouse.current?.leftButton.wasPressedThisFrame ?? false;
	}

	private void Show()
	{
		if ((bool)active)
		{
			UnityEngine.Object.Destroy(active);
		}
		if (weapons != null && weapons.Length != 0)
		{
			weaponIndex = (weaponIndex % weapons.Length + weapons.Length) % weapons.Length;
			CFAllWeaponDefinition cFAllWeaponDefinition = weapons[weaponIndex];
			CFWeaponRole cFWeaponRole = Array.Find(cFAllWeaponDefinition.models, (CFWeaponRole r) => r.role == "FirstPerson" && r.side == (blackList ? "BL" : "GR"));
			if (cFWeaponRole != null && cFWeaponRole.variants.Length != 0)
			{
				active = UnityEngine.Object.Instantiate(cFWeaponRole.variants[0], base.transform, worldPositionStays: false);
				player = active.GetComponent<CFNativeWeaponPlayer>();
				currentWeapon = cFAllWeaponDefinition.displayName;
				shown = weaponIndex;
				shownSide = blackList;
				animationIndex = 0;
				shownAnimation = -1;
			}
		}
	}

	private void Play()
	{
		if ((bool)player && (bool)player.motion && player.motion.animations.Length != 0)
		{
			animationIndex = (animationIndex % player.motion.animations.Length + player.motion.animations.Length) % player.motion.animations.Length;
			currentAnimation = player.motion.animations[animationIndex].name;
			player.Play(currentAnimation, repeat: true);
			shownAnimation = animationIndex;
		}
	}

	private void Named(string prefix)
	{
		if ((bool)player && (bool)player.motion)
		{
			int num = Array.FindIndex(player.motion.animations, (CFSourceAnimation a) => a.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
			if (num >= 0)
			{
				animationIndex = num;
			}
		}
	}

	private void Update()
	{
		if (Down(KeyCode.DownArrow))
		{
			weaponIndex++;
		}
		if (Down(KeyCode.UpArrow))
		{
			weaponIndex--;
		}
		if (Down(KeyCode.Tab))
		{
			blackList = !blackList;
		}
		if (shown != weaponIndex || shownSide != blackList)
		{
			Show();
		}
		if (Down(KeyCode.RightArrow))
		{
			animationIndex++;
		}
		if (Down(KeyCode.LeftArrow))
		{
			animationIndex--;
		}
		if (Down(KeyCode.R))
		{
			Named("reload");
		}
		if (Primary())
		{
			Named("fire");
		}
		if (Down(KeyCode.Space))
		{
			Named("select");
		}
		if (Down(KeyCode.I))
		{
			Named("idle");
		}
		if (shownAnimation != animationIndex)
		{
			Play();
		}
	}
}
