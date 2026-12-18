using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNezhaWave : MonoBehaviour
{
	public CFNanoActor owner;

	public Vector3 direction;

	public float width = 1.5f;

	internal bool DiagnosticsNoDamage;

	private float distance;

	private float elapsed;

	private readonly Dictionary<CFNanoActor, float> nextHit = new Dictionary<CFNanoActor, float>();

	private void Update()
	{
		if (!PauseMenu.isPaused)
		{
			AdvanceWave(Time.deltaTime);
		}
	}

	public void AdvanceWave(float seconds)
	{
		if (!owner || !owner.Alive || !owner.Mode.Fighting)
		{
			EndWave();
			return;
		}
		elapsed += Mathf.Max(0f, seconds);
		float num = Mathf.Min(30f - distance, 7f * Mathf.Max(0f, seconds));
		if (Physics.Raycast(base.transform.position + Vector3.up * 0.5f, direction, out var hitInfo, num, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			Impact(hitInfo.point);
			EndWave();
			return;
		}
		base.transform.position += direction * num;
		distance += num;
		foreach (CFNanoActor item in (from c in Physics.OverlapBox(base.transform.position + Vector3.up * 0.5f, new Vector3(width * 0.5f, 1f, 4f), base.transform.rotation, -1, QueryTriggerInteraction.Ignore)
			select c.GetComponent<CFNanoHitbox>()?.actor into t
			where (bool)t && t.Alive && t.Zombie
			select t).Distinct())
		{
			if (!DiagnosticsNoDamage && (!nextHit.TryGetValue(item, out var value) || !(elapsed < value)))
			{
				nextHit[item] = elapsed + 1f;
				item.Hurt(1000f, owner, knife: false, head: false, owner.CurrentWeapon);
				if (Random.value < 0.5f)
				{
					CFNezhaBurn.Apply(item, owner);
				}
			}
		}
		if (distance >= 30f)
		{
			Impact(base.transform.position);
			EndWave();
		}
	}

	private void EndWave()
	{
		CFHeroFxPlayback[] componentsInChildren = GetComponentsInChildren<CFHeroFxPlayback>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].Finish();
		}
		Object.Destroy(base.gameObject);
	}

	private void Impact(Vector3 point)
	{
		GameObject gameObject = new GameObject("CF Nezha wave original impact");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		if (Physics.Raycast(point + Vector3.up * 2f, Vector3.down, out var hitInfo, 6f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			point.y = hitInfo.point.y + 0.5f;
		}
		gameObject.transform.position = point;
		CFHeroFxPlayback.Play(CFHeroFxLibrary.Load()?.Find("3rd_n_hero_nezha_blazewave_hit"), gameObject.transform);
		Object.Destroy(gameObject, 5f);
		CFNezhaSkillAssets cFNezhaSkillAssets = CFNezhaSkillAssets.Load();
		if ((bool)cFNezhaSkillAssets)
		{
			owner.PlaySound(cFNezhaSkillAssets.waveImpact, 0.8f);
		}
	}
}
