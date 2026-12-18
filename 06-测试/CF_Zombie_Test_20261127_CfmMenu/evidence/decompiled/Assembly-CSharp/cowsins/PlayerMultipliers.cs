using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

public class PlayerMultipliers : MonoBehaviour, IPlayerMultipliers
{
	public class TemporaryModifierData
	{
		public ModifiableStat Stat;

		public StatModifier Modifier;

		public float ExpirationTime;
	}

	private List<TemporaryModifierData> activeTemporaryModifiers = new List<TemporaryModifierData>();

	private ModifiableStat damageMultiplier = new ModifiableStat(1f);

	private ModifiableStat healMultiplier = new ModifiableStat(1f);

	private ModifiableStat playerWeightMultiplier = new ModifiableStat(1f);

	private ModifiableStat damageTakenMultiplier = new ModifiableStat(1f);

	public IReadOnlyList<TemporaryModifierData> ActiveTemporaryModifiers => activeTemporaryModifiers;

	public ModifiableStat DamageMultiplier => damageMultiplier;

	public ModifiableStat HealMultiplier => healMultiplier;

	public ModifiableStat WeightMultiplier => playerWeightMultiplier;

	public ModifiableStat DamageTakenMultiplier => damageTakenMultiplier;

	private void Awake()
	{
		damageMultiplier = new ModifiableStat(1f);
		healMultiplier = new ModifiableStat(1f);
		playerWeightMultiplier = new ModifiableStat(1f);
		damageTakenMultiplier = new ModifiableStat(1f);
	}

	public void AddTemporaryModifier(ModifiableStat stat, StatModifier modifier, float duration)
	{
		float expirationTime = Time.time + duration;
		foreach (TemporaryModifierData activeTemporaryModifier in activeTemporaryModifiers)
		{
			if (activeTemporaryModifier.Modifier.Source == modifier.Source)
			{
				activeTemporaryModifier.ExpirationTime = expirationTime;
				return;
			}
		}
		stat.AddModifier(modifier);
		activeTemporaryModifiers.Add(new TemporaryModifierData
		{
			Stat = stat,
			Modifier = modifier,
			ExpirationTime = expirationTime
		});
	}

	public void RemoveModifierFromSource(object source)
	{
		for (int num = activeTemporaryModifiers.Count - 1; num >= 0; num--)
		{
			if (activeTemporaryModifiers[num].Modifier.Source == source)
			{
				activeTemporaryModifiers[num].Stat.RemoveModifierFromSource(source);
				activeTemporaryModifiers.RemoveAt(num);
			}
		}
	}

	private void Update()
	{
		if (activeTemporaryModifiers.Count == 0)
		{
			return;
		}
		for (int num = activeTemporaryModifiers.Count - 1; num >= 0; num--)
		{
			if (!(Time.time < activeTemporaryModifiers[num].ExpirationTime))
			{
				activeTemporaryModifiers[num].Stat.RemoveModifierFromSource(activeTemporaryModifiers[num].Modifier.Source);
				activeTemporaryModifiers.RemoveAt(num);
			}
		}
	}
}
