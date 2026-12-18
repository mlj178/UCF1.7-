using System;

namespace cowsins;

public interface IPlayerStatsProvider
{
	float Health { get; }

	float MaxHealth { get; }

	float Shield { get; }

	float MaxShield { get; }

	bool IsDead { get; }

	bool FreezePlayerOnDeath { get; }

	void Heal(float amount);

	bool IsFullyHealed();

	void AddOnDieListener(Action callback);

	void RemoveOnDieListener(Action callback);
}
