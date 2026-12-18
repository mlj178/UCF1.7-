using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public interface IMonkeyKingDamageable
{
	Transform TargetTransform { get; }

	bool IsAlive { get; }

	bool IsWhiteBoneDemon { get; }

	MonkeyKingSurfaceType SurfaceType { get; }

	bool ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitDirection, MonkeyKingHeroPawn attacker);

	void ApplyMonkeyJumpRepulse(Vector3 monkeyPosition, float radius, float repulseDuration, float peakSpeed);
}
