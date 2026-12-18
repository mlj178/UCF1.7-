namespace cowsins;

public interface IDamageRouter
{
	void RequestDamage(IDamageable target, float damage, bool isHeadshot);
}
