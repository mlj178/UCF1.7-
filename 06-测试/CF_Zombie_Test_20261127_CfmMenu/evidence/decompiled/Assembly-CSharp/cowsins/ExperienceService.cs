using System;
using UnityEngine;

namespace cowsins;

[Serializable]
public class ExperienceService
{
	private ProgressionManager manager;

	private float totalExperience;

	public int playerLevel { get; private set; }

	public float TotalExperience => totalExperience;

	public ExperienceService(ProgressionManager manager)
	{
		this.manager = manager;
	}

	public void AddExperience(float amount)
	{
		totalExperience += amount;
		CheckForLevelUp();
		manager.Events.OnExperienceCollected?.Invoke(obj: true);
	}

	public void RemoveExperience(float amount)
	{
		totalExperience = Mathf.Max(totalExperience - amount, 0f);
		CheckForLevelDown();
		manager.Events.OnExperienceCollected?.Invoke(obj: true);
	}

	public void ResetExperience()
	{
		totalExperience = 0f;
		manager.Events.OnExperienceCollected?.Invoke(obj: false);
	}

	public void SetExperience(float newAmount)
	{
		totalExperience = Mathf.Max(0f, newAmount);
		CheckForLevelUp();
		CheckForLevelDown();
		manager.Events.OnExperienceCollected?.Invoke(obj: true);
	}

	private void CheckForLevelUp()
	{
		while (playerLevel < manager.ExperienceRequirements.Length - 1 && totalExperience >= (float)manager.ExperienceRequirements[playerLevel])
		{
			playerLevel++;
		}
	}

	private void CheckForLevelDown()
	{
		while (playerLevel > 0 && totalExperience < (float)manager.ExperienceRequirements[playerLevel])
		{
			playerLevel--;
		}
	}

	public int GetPlayerLevel()
	{
		return playerLevel + 1;
	}

	public float GetCurrentExperience()
	{
		float num = ((playerLevel > 0) ? manager.ExperienceRequirements[playerLevel - 1] : 0);
		return totalExperience - num;
	}
}
