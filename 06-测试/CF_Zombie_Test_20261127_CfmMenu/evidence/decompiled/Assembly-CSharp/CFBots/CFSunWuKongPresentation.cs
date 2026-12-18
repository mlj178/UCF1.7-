using System.Linq;
using CFM.BioGame.MonkeyKing;
using UnityEngine;

namespace CFBots;

public sealed class CFSunWuKongPresentation : MonoBehaviour
{
	private CFNanoActor actor;

	private MonkeyKingConfigSO config;

	private MonkeyKingVFXController fx;

	private MonkeyKingSoundController sound;

	private GameObject host;

	private CFNativeWeaponPlayer view;

	private CFNanoVisual visual;

	private bool firstPerson;

	private bool bound;

	private bool charging;

	private bool dying;

	public int Swings { get; private set; }

	public int Slams { get; private set; }

	public int SkillStarts { get; private set; }

	public string LastSound { get; private set; }

	public void Initialize(CFNanoActor owner)
	{
		Clear();
		actor = owner;
		config = Resources.Load<MonkeyKingConfigSO>("MonkeyKingConfig");
	}

	private Transform Find(Transform root, string name)
	{
		if (!root)
		{
			return null;
		}
		return root.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => t.name == name);
	}

	private void Bind()
	{
		CFNativeWeaponPlayer cFNativeWeaponPlayer = ((!actor.IsPlayer) ? null : actor.GetComponent<CFNanoHands>()?.Native);
		CFNanoVisual cFNanoVisual = actor.Visual;
		if (bound && cFNativeWeaponPlayer == view && cFNanoVisual == visual)
		{
			return;
		}
		Clear();
		view = cFNativeWeaponPlayer;
		visual = cFNanoVisual;
		if ((bool)visual && (!actor.IsPlayer || (bool)view))
		{
			host = new GameObject("Sun Wukong presentation");
			host.transform.SetParent(base.transform, worldPositionStays: false);
			Transform transform = visual.transform;
			Transform transform2 = (view ? view.transform : null);
			MonkeyKingRigFactory.BuiltRigRefs rig = new MonkeyKingRigFactory.BuiltRigRefs
			{
				Avatar1PRoot = transform2,
				Root1P = (Find(transform2, "Root") ?? transform2),
				Staff1P_L = Find(transform2, "EffectSocket_L"),
				Staff1P_R = Find(transform2, "EffectSocket_R"),
				Staff1P_M = Find(transform2, "EffectSocket_M"),
				Avatar3PRoot = transform,
				Root3P = (Find(transform, "b_Root") ?? transform),
				Head3P = Find(transform, "b_Head"),
				SpineBase3P = Find(transform, "b_Spine"),
				Staff3P_L = Find(transform, "L"),
				Staff3P_R = Find(transform, "R"),
				Staff3P_M = Find(transform, "Weapon_Root")
			};
			fx = host.AddComponent<MonkeyKingVFXController>();
			fx.Initialize(null, config, rig);
			sound = host.AddComponent<MonkeyKingSoundController>();
			sound.Initialize(null, config);
			sound.OnWwiseEvent += delegate(MonkeyKingSoundID _, string name, bool _)
			{
				LastSound = name;
			};
			bound = true;
			RefreshView(newEffects: true);
			sound.PlayHeroBornAudio(firstPerson);
		}
	}

	private void RefreshView(bool newEffects = false)
	{
		bool flag = firstPerson;
		firstPerson = actor.IsPlayer && !CFZombieThirdPerson.IsViewing(actor);
		fx.OnRefreshBySpectatorViewChanged((!firstPerson) ? MonkeyKingViewMode.ThirdPerson : MonkeyKingViewMode.FirstPerson, actor.Alive, charging);
		if ((bool)view && (newEffects || flag != firstPerson))
		{
			Transform[] componentsInChildren = view.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].gameObject.layer = 6;
			}
		}
	}

	private void LateUpdate()
	{
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SunWuKong)
			{
				if (!actor.Alive)
				{
					if ((bool)fx)
					{
						fx.CleanupAllEffects();
					}
					return;
				}
				Bind();
				if ((bool)fx)
				{
					RefreshView();
				}
				return;
			}
		}
		Clear();
	}

	public void BeginAttack(bool heavy, int combo)
	{
		Bind();
		if ((bool)fx)
		{
			sound.PlayAttackAudio(combo, heavy, firstPerson);
			if (heavy && firstPerson)
			{
				fx.PlayMeleeSwingEffect(MonkeyKingAssetID.FX_1P_SunWuKong_FireHeavy, is1P: true);
			}
			RefreshView(newEffects: true);
		}
	}

	public void Strike(bool heavy, int combo)
	{
		Bind();
		if (!fx)
		{
			return;
		}
		Swings++;
		MonkeyKingAssetID vfxId = ((!heavy) ? ((combo % 2 == 1) ? MonkeyKingAssetID.FX_1P_SunWuKong_FireFirst : MonkeyKingAssetID.FX_1P_SunWuKong_FireSecond) : (firstPerson ? MonkeyKingAssetID.FX_1P_SunWuKong_AttackHeavy : MonkeyKingAssetID.FX_3P_SunWuKong_AttackHeavy));
		fx.PlayMeleeSwingEffect(vfxId, firstPerson);
		if (heavy)
		{
			if (firstPerson)
			{
				fx.PlayHeavyAttackGround1PEffect();
			}
			else
			{
				fx.PlayHeavyAttack3PEffect();
			}
		}
		RefreshView(newEffects: true);
	}

	public void BeginSkill()
	{
		Bind();
		charging = true;
		SkillStarts++;
		if ((bool)fx)
		{
			sound.PlaySkillAudio(firstPerson);
			RefreshView(newEffects: true);
		}
	}

	public void Slam(Vector3 ground)
	{
		charging = false;
		Slams++;
		if ((bool)fx)
		{
			if (firstPerson)
			{
				fx.PlaySkillEffect1p(ground);
			}
			else
			{
				fx.PlaySkillEffect3p(ground);
			}
			RefreshView(newEffects: true);
		}
	}

	public void StopSkill()
	{
		charging = false;
		if ((bool)fx)
		{
			RefreshView();
		}
	}

	public void Hurt(bool dead)
	{
		if ((bool)sound && (bool)fx)
		{
			if (dead)
			{
				dying = true;
				sound.PlayDeathAudio(killedByBaiGuJing: false);
				fx.PlayDieEffect();
				fx.CleanupAllEffects();
			}
			else
			{
				sound.PlayHurtAudio(firstPerson);
			}
		}
	}

	public void Clear()
	{
		bound = false;
		charging = false;
		if ((bool)fx)
		{
			fx.CleanupAllEffects();
		}
		if ((bool)host)
		{
			if (dying)
			{
				host.transform.SetParent(null, worldPositionStays: true);
				Object.Destroy(host, 3f);
			}
			else
			{
				host.SetActive(value: false);
				Object.Destroy(host);
			}
		}
		dying = false;
		host = null;
		fx = null;
		sound = null;
		view = null;
		visual = null;
	}

	private void OnDisable()
	{
		Clear();
	}
}
