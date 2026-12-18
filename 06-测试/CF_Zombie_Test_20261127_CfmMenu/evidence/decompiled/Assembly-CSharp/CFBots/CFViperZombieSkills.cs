using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1900)]
public sealed class CFViperZombieSkills : MonoBehaviour
{
	public CFNanoActor Actor;

	private GameObject flowFx;

	private GameObject screenFx;

	private float expires;

	private float previousInvulnerable;

	private float ownedInvulnerable;

	private bool airJump;

	private readonly Dictionary<Renderer, bool> hiddenHumans = new Dictionary<Renderer, bool>();

	private readonly List<CFViperFakeBox> boxes = new List<CFViperFakeBox>();

	private int boxType = -1;

	private int boxCharges;

	private float boxRechargeAt;

	public bool Burrowing { get; private set; }

	public bool DaggerActive { get; private set; }

	public GameObject DaggerHands => Resources.Load<CFZombieCatalog>("CFZombieUtilities")?.Get(6752)?.hands;

	public CFViperWeakpoint Hole { get; private set; }

	public CFViperWeakpoint Statue { get; private set; }

	public Vector3 Anchor { get; private set; }

	public Vector3 BurrowDestination { get; private set; }

	public float MovementMultiplier
	{
		get
		{
			if (!Burrowing)
			{
				return 1f;
			}
			return 1.2f;
		}
	}

	private CFNanoHands Hands => Actor.GetComponent<CFNanoHands>();

	public int BoxMaxCharges
	{
		get
		{
			if ((bool)Actor)
			{
				CFZombieStage zombieStage = Actor.ZombieStage;
				if (zombieStage != null && zombieStage.nanoType == 81)
				{
					return 2;
				}
			}
			return 1;
		}
	}

	public int BoxCharges
	{
		get
		{
			UpdateBoxCharges();
			return boxCharges;
		}
	}

	public float BoxCooldown
	{
		get
		{
			UpdateBoxCharges();
			if (boxCharges <= 0)
			{
				return Mathf.Max(0f, boxRechargeAt - Time.time);
			}
			return 0f;
		}
	}

	public int PlacedBoxCount => boxes.Count((CFViperFakeBox b) => b);

	private void UpdateBoxCharges()
	{
		if (!Actor)
		{
			return;
		}
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage == null || zombieStage.skillId != 121)
		{
			return;
		}
		int nanoType = Actor.NanoType;
		if (boxType != nanoType)
		{
			bool flag = boxType < 0;
			boxType = nanoType;
			boxCharges = (flag ? BoxMaxCharges : Mathf.Min(boxCharges, BoxMaxCharges));
			if (boxCharges < BoxMaxCharges && boxRechargeAt <= Time.time)
			{
				boxRechargeAt = Time.time + 9f;
			}
		}
		while (boxCharges < BoxMaxCharges && Time.time >= boxRechargeAt)
		{
			boxCharges++;
			boxRechargeAt += 9f;
		}
	}

	private void ConsumeBoxCharge()
	{
		UpdateBoxCharges();
		if (boxCharges == BoxMaxCharges)
		{
			boxRechargeAt = Time.time + 9f;
		}
		boxCharges = Mathf.Max(0, boxCharges - 1);
		Actor.ZombieRuntime.SetCooldown(0, (boxCharges > 0) ? 0f : Mathf.Max(0f, boxRechargeAt - Time.time));
	}

	public bool Supports(int slot)
	{
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage == null)
		{
			return false;
		}
		return zombieStage.skillId == 121;
	}

	public bool StartSkill(int slot)
	{
		if (!Actor.ZombieRuntime.CanAct || Actor.HP <= (float)CFNanoUnityRules.SkillCost(Actor))
		{
			return false;
		}
		if (slot == 0)
		{
			if (BoxCharges <= 0)
			{
				return false;
			}
			if (Burrowing || DaggerActive)
			{
				return false;
			}
			boxes.RemoveAll((CFViperFakeBox b) => !b);
			int num = 10;
			if (boxes.Count >= num || !Physics.Raycast(Actor.transform.position + Vector3.up, Vector3.down, out var hitInfo, 4f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			CFViperFakeBox cFViperFakeBox = CFViperFakeBox.Spawn(Actor, hitInfo.point + Actor.transform.forward * 0.8f);
			if (!cFViperFakeBox)
			{
				return false;
			}
			boxes.Add(cFViperFakeBox);
			ConsumeBoxCharge();
			return true;
		}
		if (Burrowing || DaggerActive || !DaggerHands)
		{
			return false;
		}
		Anchor = Actor.transform.position;
		Hole = CFViperWeakpoint.Spawn(this, statue: false, Anchor);
		if (!Hole)
		{
			return false;
		}
		previousInvulnerable = Actor.InvulnerableUntil;
		ownedInvulnerable = Time.time + 20f;
		Actor.InvulnerableUntil = ownedInvulnerable;
		BurrowDestination = (Actor.Brain?.Target ? Actor.Brain.Target.transform.position : (Actor.transform.position + Actor.transform.forward * 8f));
		Burrowing = true;
		Actor.Visual?.PlayZombieClip("Skill1_1");
		expires = Time.time + 9f;
		Actor.HiddenUntil = expires;
		Actor.ZombieRuntime.CommitSkill(1, 10f);
		if ((bool)Hands)
		{
			Hands.Scope(show: true);
		}
		flowFx = CFZombieWorldFx.Play(Actor, "3rd_n_viper_terminator_brattack_flow", Actor.transform.position, 9f, repeat: true, Actor.transform);
		if (Actor.IsPlayer && (bool)Hands?.ViewCamera)
		{
			CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find("pv_n_viper_terminator_brattack_ghost_ui");
			if (cFHeroFxTimeline != null)
			{
				screenFx = new GameObject("CF Viper native spirit screen");
				screenFx.layer = 6;
				screenFx.transform.SetParent(Hands.ViewCamera.transform, worldPositionStays: false);
				CFHeroFxPlayback.Play(cFHeroFxTimeline, screenFx.transform, loop: true);
			}
		}
		CFZombieWorldFx.Play(Actor, "3rd_n_viper_terminator_brattack_cast", Anchor);
		return true;
	}

	public bool Solidify()
	{
		if (!Burrowing || !Actor.ZombieRuntime.CanAct)
		{
			return false;
		}
		Burrowing = false;
		ClearSpiritEffects();
		RestoreHumans();
		Statue = CFViperWeakpoint.Spawn(this, statue: true, Actor.transform.position);
		if (!Statue)
		{
			Cancel();
			return false;
		}
		DaggerActive = true;
		Actor.Visual?.PlayZombieClip("Skill1_3");
		expires = Time.time + (float)((Actor.ZombieStage.nanoType == 81) ? 10 : 8);
		Actor.HiddenUntil = expires;
		ownedInvulnerable = expires;
		Actor.InvulnerableUntil = ownedInvulnerable;
		if ((bool)Hands)
		{
			Hands.SkipNextDraw = true;
			Hands.SetRole(DaggerHands);
		}
		CFZombieWorldFx.Play(Actor, "3rd_n_viper_terminator_brattack_shape_exp", Actor.transform.position);
		return true;
	}

	public int Attack(bool heavy)
	{
		if (Burrowing)
		{
			if (!heavy)
			{
				return Solidify() ? 1 : 0;
			}
			return 0;
		}
		return -1;
	}

	public void OnContact(CFNanoActor target)
	{
		if (DaggerActive && (bool)target && target.Alive && !target.Zombie)
		{
			target.FrozenUntil = Mathf.Max(target.FrozenUntil, Time.time + ((Actor.ZombieStage.nanoType == 81) ? 0.5f : 0.3f));
		}
	}

	public void WeakpointBroken(bool statue)
	{
		if (statue)
		{
			ReturnToAnchor();
			Cancel();
			return;
		}
		Actor.FrozenUntil = Mathf.Max(Actor.FrozenUntil, Time.time + 1.5f);
		Actor.HP = Mathf.Max(1f, Actor.HP - Actor.MaxHP * 0.5f);
		Actor.SyncHealth();
		Cancel();
	}

	private void ReturnToAnchor()
	{
		if ((bool)Actor.Player)
		{
			Rigidbody component = Actor.GetComponent<Rigidbody>();
			component.position = Anchor;
			Actor.transform.position = Anchor;
			component.linearVelocity = Vector3.zero;
		}
		else if ((bool)Actor.Agent && Actor.Agent.enabled && Actor.Agent.isOnNavMesh)
		{
			Actor.Agent.Warp(Anchor);
		}
	}

	public void BotUse(CFNanoActor target)
	{
		if (!Actor.ZombieRuntime.CanAct)
		{
			return;
		}
		if (Burrowing)
		{
			if (Vector3.Distance(Actor.transform.position, BurrowDestination) < 2f || expires - Time.time < 7f)
			{
				Solidify();
			}
		}
		else if (!DaggerActive)
		{
			Actor.ZombieRuntime.TrySkill(0);
			if (Vector3.Distance(Actor.transform.position, target.transform.position) < 25f)
			{
				Actor.ZombieRuntime.TrySkill(1);
			}
		}
	}

	private void Update()
	{
		if ((bool)Actor && Actor.Alive && Actor.Zombie && Actor.Mode.Fighting)
		{
			CFZombieStage zombieStage = Actor.ZombieStage;
			if (zombieStage != null && zombieStage.skillId == 121)
			{
				if (PauseMenu.isPaused)
				{
					return;
				}
				if ((Burrowing || DaggerActive) && Time.time >= expires)
				{
					Cancel();
				}
				else
				{
					if (!Burrowing)
					{
						return;
					}
					Actor.HiddenUntil = expires;
					if (!Actor.Player)
					{
						return;
					}
					PlayerMovement component = Actor.Player.GetComponent<PlayerMovement>();
					if (component.Grounded)
					{
						airJump = false;
					}
					else if (!airJump)
					{
						Keyboard current = Keyboard.current;
						if (current != null && current.spaceKey.wasPressedThisFrame)
						{
							Rigidbody component2 = Actor.GetComponent<Rigidbody>();
							component2.linearVelocity = new Vector3(component2.linearVelocity.x, component.playerSettings.jumpForce, component2.linearVelocity.z);
							airJump = true;
						}
					}
				}
				return;
			}
		}
		Cancel();
	}

	private void LateUpdate()
	{
		if (!Burrowing || !Actor.IsPlayer)
		{
			return;
		}
		foreach (CFNanoActor item in Actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie))
		{
			Renderer[] componentsInChildren = (item.Visual ? item.Visual.gameObject : item.gameObject).GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!hiddenHumans.ContainsKey(renderer))
				{
					hiddenHumans[renderer] = renderer.enabled;
				}
				renderer.enabled = false;
			}
		}
	}

	private void RestoreHumans()
	{
		foreach (KeyValuePair<Renderer, bool> hiddenHuman in hiddenHumans)
		{
			if ((bool)hiddenHuman.Key)
			{
				hiddenHuman.Key.enabled = hiddenHuman.Value;
			}
		}
		hiddenHumans.Clear();
	}

	private void ClearSpiritEffects()
	{
		if ((bool)flowFx)
		{
			Object.Destroy(flowFx);
		}
		if ((bool)screenFx)
		{
			Object.Destroy(screenFx);
		}
		flowFx = (screenFx = null);
	}

	public void Cancel()
	{
		ClearSpiritEffects();
		bool flag = Burrowing || DaggerActive;
		bool burrowing = (DaggerActive = false);
		Burrowing = burrowing;
		RestoreHumans();
		if ((bool)Hole)
		{
			Object.Destroy(Hole.gameObject);
		}
		if ((bool)Statue)
		{
			Object.Destroy(Statue.gameObject);
		}
		CFViperWeakpoint hole = (Statue = null);
		Hole = hole;
		if ((bool)Actor && flag)
		{
			Actor.HiddenUntil = 0f;
			if (Actor.InvulnerableUntil <= ownedInvulnerable + 0.01f)
			{
				Actor.InvulnerableUntil = previousInvulnerable;
			}
			if ((bool)Hands && Actor.Alive && Actor.Zombie)
			{
				Hands.Scope(show: false);
				Hands.SkipNextDraw = true;
				Hands.SetRole();
			}
		}
	}

	public void ResetRole(bool clearBoxes = true)
	{
		Cancel();
		boxType = -1;
		boxCharges = 0;
		boxRechargeAt = 0f;
		if (!clearBoxes)
		{
			return;
		}
		foreach (CFViperFakeBox box in boxes)
		{
			if ((bool)box)
			{
				Object.Destroy(box.gameObject);
			}
		}
		boxes.Clear();
	}

	private void OnDisable()
	{
		ResetRole();
	}
}
