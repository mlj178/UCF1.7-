using System;
using cowsins;

public class CFSpecialShootStyle : IShootStyle
{
	private readonly CFSpecialWeapon special;

	private readonly PlayerDependencies player;

	public event Action onShoot;

	public CFSpecialShootStyle(CFSpecialWeapon special, PlayerDependencies player)
	{
		this.special = special;
		this.player = player;
	}

	public void Shoot(float spread, float damageMultiplier, float shakeMultiplier)
	{
		if (special.TryFire(damageMultiplier))
		{
			if (!special.IsMelee && special.kind == CFSpecialKind.C4)
			{
				player.WeaponEvents.Events.OnReduceAmmo.Invoke();
			}
			this.onShoot?.Invoke();
		}
	}

	public void SetOnShootEvent(Action callback)
	{
		this.onShoot = callback;
	}
}
