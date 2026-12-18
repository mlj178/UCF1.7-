using System;
using UnityEngine;

namespace cowsins;

[Serializable]
public class CoinService
{
	private ProgressionManager manager;

	public int coins { get; private set; }

	public CoinService(ProgressionManager manager)
	{
		this.manager = manager;
		coins = manager.InitialCoins;
	}

	public void AddCoins(int amount)
	{
		AddCoins(amount, updateCoinsPanel: false);
	}

	public void AddCoins(int amount, bool updateCoinsPanel)
	{
		coins += Mathf.Abs(amount);
		manager.Events.OnCoinsChange?.Invoke(coins, updateCoinsPanel);
	}

	public void RemoveCoins(int amount, bool updateCoinsPanel)
	{
		coins -= Mathf.Abs(amount);
		if (coins <= 0)
		{
			coins = 0;
		}
		manager.Events.OnCoinsChange?.Invoke(coins, updateCoinsPanel);
	}

	public bool CheckIfEnoughCoins(int amount)
	{
		return coins >= amount;
	}

	public bool CheckIfEnoughCoinsAndPurchase(int amount, bool updateCoinsPanel)
	{
		if (coins >= amount)
		{
			RemoveCoins(amount, updateCoinsPanel);
			return true;
		}
		return false;
	}

	public void ResetCoins()
	{
		coins = manager.InitialCoins;
		manager.Events.OnCoinsChange?.Invoke(coins, arg2: false);
	}

	public void SetCoins(int newAmount)
	{
		coins = Mathf.Max(0, newAmount);
		manager.Events.OnCoinsChange?.Invoke(coins, arg2: true);
	}
}
