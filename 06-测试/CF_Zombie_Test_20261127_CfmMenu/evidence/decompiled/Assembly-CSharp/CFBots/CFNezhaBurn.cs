using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNezhaBurn : MonoBehaviour
{
	private CFNanoActor target;

	private CFNanoActor owner;

	private float left;

	private float next;

	private CFHeroFxPlayback burnFx;

	public static void CancelOwner(CFNanoActor owner)
	{
		CFNezhaBurn[] array = Object.FindObjectsByType<CFNezhaBurn>();
		foreach (CFNezhaBurn cFNezhaBurn in array)
		{
			if (cFNezhaBurn.owner == owner)
			{
				cFNezhaBurn.enabled = false;
				Object.Destroy(cFNezhaBurn);
			}
		}
	}

	public static void Apply(CFNanoActor target, CFNanoActor owner)
	{
		CFNezhaBurn cFNezhaBurn = target.GetComponent<CFNezhaBurn>() ?? target.gameObject.AddComponent<CFNezhaBurn>();
		cFNezhaBurn.target = target;
		cFNezhaBurn.owner = owner;
		if (cFNezhaBurn.left <= 0f)
		{
			cFNezhaBurn.next = 0.1f;
		}
		cFNezhaBurn.left = 3f;
		if (!cFNezhaBurn.burnFx)
		{
			cFNezhaBurn.burnFx = CFNezhaSkills.PlayNativeWorldFx(target, "3rd_n_hero_nezha_combustion_hpdown", loop: true);
		}
	}

	private void Update()
	{
		if (PauseMenu.isPaused)
		{
			return;
		}
		if (!target || !target.Alive || !target.Zombie || !owner || !owner.Alive || (left -= Time.deltaTime) <= 0f)
		{
			Object.Destroy(this);
			return;
		}
		next -= Time.deltaTime;
		while (next <= 0f)
		{
			next += 0.1f;
			target.Hurt(50f, owner, knife: false, head: false, owner.CurrentWeapon);
		}
	}

	private void OnDisable()
	{
		if ((bool)burnFx)
		{
			burnFx.repeat = false;
			Object.Destroy(burnFx.gameObject, burnFx.timeline.duration + 0.5f);
		}
		burnFx = null;
	}
}
