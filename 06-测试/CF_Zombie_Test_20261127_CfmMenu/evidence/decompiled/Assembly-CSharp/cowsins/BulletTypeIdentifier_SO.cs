using UnityEngine;

namespace cowsins;

[CreateAssetMenu(fileName = "newBulletsInventoryItem", menuName = "COWSINS/FPS ENGINE/New Bullet Identifier", order = 1)]
public class BulletTypeIdentifier_SO : Item_SO
{
	public enum BulletType
	{
		Custom,
		Universal
	}

	public BulletType bulletType;

	public static bool IsCompatibleWith(BulletTypeIdentifier_SO a, BulletTypeIdentifier_SO b)
	{
		if (IsUniversal(a) && IsUniversal(b))
		{
			return true;
		}
		if (IsUniversal(a) || IsUniversal(b))
		{
			return false;
		}
		return a == b;
		static bool IsUniversal(BulletTypeIdentifier_SO id)
		{
			if (!(id == null))
			{
				return id.bulletType == BulletType.Universal;
			}
			return true;
		}
	}
}
