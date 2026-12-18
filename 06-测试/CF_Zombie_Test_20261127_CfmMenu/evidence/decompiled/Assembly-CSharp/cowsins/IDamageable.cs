namespace cowsins;

public interface IDamageable
{
	float Health { get; }

	float Shield { get; }

	bool IsDead { get; }

	void Damage(float damage, bool isHeadshot);
}
