using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityAbsorb : MonoBehaviour
{
	private sealed class Channel
	{
		public CFZombieCorpse corpse;

		public int checks;

		public int round;

		public float next;

		public float began;
	}

	public CFNanoMode mode;

	private readonly Dictionary<CFNanoActor, Channel> channels = new Dictionary<CFNanoActor, Channel>();

	private GameObject gauge;

	private RectTransform progress;

	private RectTransform light;

	private float fullWidth;

	public float Progress(CFNanoActor a)
	{
		if (!channels.TryGetValue(a, out var value))
		{
			return 0f;
		}
		return Mathf.Clamp01((Time.time - value.began) / 1f);
	}

	public bool Busy(CFNanoActor a)
	{
		return channels.ContainsKey(a);
	}

	private bool Eligible(CFNanoActor a)
	{
		if ((bool)a && a.Alive && a.Zombie && a.Level < 3)
		{
			return Time.time >= a.FrozenUntil;
		}
		return false;
	}

	private CFZombieCorpse Target(CFNanoActor a)
	{
		Vector3 origin = (a.IsPlayer ? a.Player.GetComponent<WeaponController>().MainCamera.transform.position : a.Eye);
		Vector3 direction = (a.IsPlayer ? a.Player.GetComponent<WeaponController>().MainCamera.transform.forward : a.transform.forward);
		foreach (RaycastHit item in from h in Physics.RaycastAll(origin, direction, 3f, -1, QueryTriggerInteraction.Collide)
			orderby h.distance
			select h)
		{
			if (!item.transform.IsChildOf(a.transform))
			{
				CFZombieCorpse componentInParent = item.collider.GetComponentInParent<CFZombieCorpse>();
				if ((bool)componentInParent && !componentInParent.Consumed && (bool)componentInParent.actor && componentInParent.actor.Dead && componentInParent.actor.Deaths == componentInParent.death && componentInParent.round == mode.Round)
				{
					return componentInParent;
				}
				if (!item.collider.isTrigger)
				{
					return null;
				}
			}
		}
		return null;
	}

	public bool Begin(CFNanoActor a)
	{
		if (!mode || !mode.Fighting || !CFNanoUnityRules.Enabled(a) || !Eligible(a) || Busy(a))
		{
			return false;
		}
		CFZombieCorpse cFZombieCorpse = Target(a);
		if (!cFZombieCorpse)
		{
			return false;
		}
		channels[a] = new Channel
		{
			corpse = cFZombieCorpse,
			round = mode.Round,
			next = Time.time + 0.2f,
			began = Time.time
		};
		if (a.IsPlayer)
		{
			CFNativeWeaponPlayer cFNativeWeaponPlayer = a.GetComponent<CFNanoHands>()?.Native;
			if ((bool)cFNativeWeaponPlayer)
			{
				CFNanoUnityModelTint obj = cFNativeWeaponPlayer.GetComponent<CFNanoUnityModelTint>() ?? cFNativeWeaponPlayer.gameObject.AddComponent<CFNanoUnityModelTint>();
				obj.actor = a;
				obj.pulse = true;
			}
		}
		Debug.Log("[Unity Nano4T] Absorb begins actor=" + a.Index);
		return true;
	}

	private void Cancel(CFNanoActor a)
	{
		channels.Remove(a);
	}

	private void Update()
	{
		if (!mode || !mode.Fighting || !mode.config.originalRules)
		{
			channels.Clear();
			if ((bool)gauge)
			{
				gauge.SetActive(value: false);
			}
			return;
		}
		if (PauseMenu.isPaused)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		int num;
		if ((bool)playerActor && (bool)playerActor.Player && playerActor.Player.GetComponent<PlayerDependencies>().InputManager.Interacting && playerActor.Player.GetComponent<PlayerControl>().CameraControllable)
		{
			CFZombieSelection component = mode.GetComponent<CFZombieSelection>();
			if ((object)component == null || !component.SuppressGameplay)
			{
				CFNanoHeroTester component2 = mode.GetComponent<CFNanoHeroTester>();
				if (((object)component2 == null || !component2.SuppressGameplay) && !mode.Match.MenuOpen)
				{
					num = ((!CFNavigationWorkshop.IsEditing(mode.Match)) ? 1 : 0);
					goto IL_0103;
				}
			}
		}
		num = 0;
		goto IL_0103;
		IL_0103:
		bool flag = (byte)num != 0;
		if (flag && !Busy(playerActor))
		{
			Begin(playerActor);
		}
		if ((bool)playerActor && !flag)
		{
			Cancel(playerActor);
		}
		KeyValuePair<CFNanoActor, Channel>[] array = channels.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			KeyValuePair<CFNanoActor, Channel> keyValuePair = array[i];
			CFNanoActor key = keyValuePair.Key;
			Channel value = keyValuePair.Value;
			if (!Eligible(key) || !value.corpse || value.corpse.Consumed || value.round != mode.Round)
			{
				Cancel(key);
				continue;
			}
			if ((bool)key.Agent && key.Agent.enabled && key.Agent.isOnNavMesh)
			{
				key.Agent.isStopped = true;
			}
			if (Time.time < value.next)
			{
				continue;
			}
			if (Target(key) != value.corpse)
			{
				Cancel(key);
				continue;
			}
			value.next += 0.2f;
			if (++value.checks >= 5)
			{
				CFZombieCorpse corpse = value.corpse;
				if ((bool)corpse.actor.Visual)
				{
					CFNanoUnityModelTint cFNanoUnityModelTint = corpse.actor.Visual.gameObject.AddComponent<CFNanoUnityModelTint>();
					cFNanoUnityModelTint.actor = corpse.actor;
					cFNanoUnityModelTint.pulse = false;
				}
				corpse.Consume();
				mode.UnityRules.GainExp(key, 1);
				mode.UnityRules.For(key).tempHP += 3000f;
				key.SyncHealth();
				Cancel(key);
				Debug.Log("[Unity Nano4T] Absorb completes actor=" + key.Index + " EXP+1 tempHP+3000");
			}
		}
		if ((bool)playerActor && Busy(playerActor))
		{
			EnsureHUD();
			if ((bool)gauge)
			{
				gauge.SetActive(value: true);
				float num2 = Progress(playerActor);
				progress.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fullWidth * num2);
				if ((bool)light)
				{
					Vector2 anchoredPosition = light.anchoredPosition;
					anchoredPosition.x = fullWidth * num2;
					light.anchoredPosition = anchoredPosition;
				}
			}
		}
		else if ((bool)gauge)
		{
			gauge.SetActive(value: false);
		}
	}

	private void EnsureHUD()
	{
		if ((bool)gauge)
		{
			return;
		}
		GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find("UnityNanoAbsorbGauge");
		if ((bool)gameObject)
		{
			Canvas canvas = CFGameUI.Canvas("Unity corpse absorb gauge", 160, new Vector2(800f, 600f));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			gauge = Object.Instantiate(gameObject, canvas.transform, worldPositionStays: false);
			progress = gauge.GetComponentsInChildren<RectTransform>(includeInactive: true).First((RectTransform t) => t.name == "Progress");
			light = gauge.GetComponentsInChildren<RectTransform>(includeInactive: true).FirstOrDefault((RectTransform t) => t.name == "Light");
			fullWidth = progress.rect.width;
			Text componentInChildren = gauge.GetComponentInChildren<Text>(includeInactive: true);
			if ((bool)componentInChildren)
			{
				componentInChildren.text = "正在吸取目标能量";
				CFL10n.Bind(componentInChildren);
			}
		}
	}

	private void OnDisable()
	{
		channels.Clear();
		if ((bool)gauge)
		{
			gauge.SetActive(value: false);
		}
	}
}
