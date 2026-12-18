using System;

namespace cowsins;

public interface IShootStyle
{
	event Action onShoot;

	void Shoot(float spread, float damageMultiplier, float shakeMultiplier);
}
