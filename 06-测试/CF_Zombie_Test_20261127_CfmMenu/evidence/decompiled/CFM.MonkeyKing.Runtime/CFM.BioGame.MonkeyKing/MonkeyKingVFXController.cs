using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public class MonkeyKingVFXController : MonoBehaviour
{
	private MonkeyKingHeroPawn _pawn;

	private MonkeyKingConfigSO _config;

	private MonkeyKingRigFactory.BuiltRigRefs _rig;

	private Transform _worldFxRoot;

	private GameObject _fx1PBangL;

	private GameObject _fx1PBangR;

	private GameObject _fx1PBangM;

	private GameObject _fx3PBangR;

	private GameObject _fx3PBangL;

	private GameObject _fx3PBangM;

	private GameObject _fx3PSelfHeadBuff;

	private GameObject _fx3PSelfSpineEnergy;

	private GameObject _fx1PSpeedBuff;

	private GameObject _fx3PSkillBuff2;

	private readonly Dictionary<MonkeyKingAssetID, Queue<GameObject>> _pool = new Dictionary<MonkeyKingAssetID, Queue<GameObject>>();

	public void Initialize(MonkeyKingHeroPawn pawn, MonkeyKingConfigSO config, MonkeyKingRigFactory.BuiltRigRefs rig)
	{
		_pawn = pawn;
		_config = config;
		_rig = rig;
		if (_worldFxRoot == null)
		{
			GameObject gameObject = new GameObject("[Pool] MonkeyKing_DetachedVFX");
			_worldFxRoot = gameObject.transform;
		}
	}

	private void OnDestroy()
	{
		CleanupAllEffects();
		if (_worldFxRoot != null)
		{
			Object.Destroy(_worldFxRoot.gameObject);
		}
	}

	public void PlayJinguBang_1P_Effect()
	{
		if (_fx1PBangL == null && _rig.Staff1P_L != null)
		{
			_fx1PBangL = SpawnAttached(MonkeyKingAssetID.FX_1P_SunWuKong_Bang_L, _rig.Staff1P_L, looping: true);
		}
		if (_fx1PBangR == null && _rig.Staff1P_R != null)
		{
			_fx1PBangR = SpawnAttached(MonkeyKingAssetID.FX_1P_SunWuKong_Bang_R, _rig.Staff1P_R, looping: true);
		}
		if (_fx1PBangM == null && _rig.Staff1P_M != null)
		{
			_fx1PBangM = SpawnAttached(MonkeyKingAssetID.FX_1P_SunWuKong_Bang_M, _rig.Staff1P_M, looping: true);
		}
	}

	public void DespawnJinguBang_1P_Effect()
	{
		RecycleInstance(MonkeyKingAssetID.FX_1P_SunWuKong_Bang_L, ref _fx1PBangL);
		RecycleInstance(MonkeyKingAssetID.FX_1P_SunWuKong_Bang_R, ref _fx1PBangR);
		RecycleInstance(MonkeyKingAssetID.FX_1P_SunWuKong_Bang_M, ref _fx1PBangM);
	}

	public void PlayJinguBang_3P_Effect()
	{
		if (_fx3PBangR == null && _rig.Staff3P_R != null)
		{
			_fx3PBangR = SpawnAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Bang_R, _rig.Staff3P_R, looping: true);
		}
		if (_fx3PBangL == null && _rig.Staff3P_L != null)
		{
			_fx3PBangL = SpawnAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Bang_L, _rig.Staff3P_L, looping: true);
		}
		if (_fx3PBangM == null && _rig.Staff3P_M != null)
		{
			_fx3PBangM = SpawnAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Bang_M, _rig.Staff3P_M, looping: true);
		}
	}

	public void DespawnJinguBang_3P_Effect()
	{
		RecycleInstance(MonkeyKingAssetID.FX_3P_SunWuKong_Bang_R, ref _fx3PBangR);
		RecycleInstance(MonkeyKingAssetID.FX_3P_SunWuKong_Bang_L, ref _fx3PBangL);
		RecycleInstance(MonkeyKingAssetID.FX_3P_SunWuKong_Bang_M, ref _fx3PBangM);
	}

	public void PlaySelfEffect3p()
	{
		if (_fx3PSelfHeadBuff == null && _rig.Head3P != null)
		{
			_fx3PSelfHeadBuff = SpawnAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Buff, _rig.Head3P, looping: true);
		}
		if (_fx3PSelfSpineEnergy == null && _rig.SpineBase3P != null)
		{
			_fx3PSelfSpineEnergy = SpawnAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Energy, _rig.SpineBase3P, looping: true);
		}
	}

	public void StopSelfEffect3p()
	{
		RecycleInstance(MonkeyKingAssetID.FX_3P_SunWuKong_Buff, ref _fx3PSelfHeadBuff);
		RecycleInstance(MonkeyKingAssetID.FX_3P_SunWuKong_Energy, ref _fx3PSelfSpineEnergy);
	}

	public void RefreshAcceBuffEffect(bool hasSpeedBuff, bool is1PView)
	{
		if (hasSpeedBuff)
		{
			if (is1PView)
			{
				PlayBuff2Effect1P();
				return;
			}
			StopBuff2Effect1P();
			RefreshBuff2Effect3p(active: true);
		}
		else
		{
			StopBuff2Effect1P();
			if (_pawn == null || !_pawn.IsMonkeyJump)
			{
				RefreshBuff2Effect3p(active: false);
			}
		}
	}

	public void PlayBuff2Effect1P()
	{
		if (_fx1PSpeedBuff == null && _rig.Root1P != null)
		{
			_fx1PSpeedBuff = SpawnAttached(MonkeyKingAssetID.FX_1P_SunWuKong_Buff, _rig.Root1P, looping: true);
		}
		if (_pawn != null && _config != null)
		{
			_pawn.SmoothChangeFov(_config.AccelBuffFovFrom, _config.AccelBuffFovChangeRate);
		}
	}

	public void StopBuff2Effect1P()
	{
		RecycleInstance(MonkeyKingAssetID.FX_1P_SunWuKong_Buff, ref _fx1PSpeedBuff);
		if (_pawn != null)
		{
			_pawn.RestoreDefaultFov();
		}
	}

	public void RefreshBuff2Effect3p(bool active)
	{
		if (active)
		{
			if (_fx3PSkillBuff2 == null && _rig.Root3P != null)
			{
				_fx3PSkillBuff2 = SpawnAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Buff2, _rig.Root3P, looping: true);
			}
		}
		else
		{
			RecycleInstance(MonkeyKingAssetID.FX_3P_SunWuKong_Buff2, ref _fx3PSkillBuff2);
		}
	}

	public void PlaySkillEffect1p(Vector3 groundPoint)
	{
		if (_rig.Root1P != null)
		{
			SpawnTransientAttached(MonkeyKingAssetID.FX_1P_SunWuKong_Skill, _rig.Root1P, 1.35f);
		}
		SpawnTransientWorld(MonkeyKingAssetID.FX_1P_SunWuKong_Skill_Ground, groundPoint, Quaternion.Euler(-90f, 0f, 0f), 1.8f);
	}

	public void PlaySkillEffect3p(Vector3 groundPoint)
	{
		if (_rig.Root3P != null)
		{
			SpawnTransientAttached(MonkeyKingAssetID.FX_3P_SunWuKong_Skill, _rig.Root3P, 1.35f);
		}
		SpawnTransientWorld(MonkeyKingAssetID.FX_3P_SunWuKong_Skill_Ground, groundPoint, Quaternion.Euler(-90f, 0f, 0f), 1.8f);
	}

	public void PlayMeleeSwingEffect(MonkeyKingAssetID vfxId, bool is1P)
	{
		Transform transform = ((!is1P) ? ((_rig.Staff3P_M != null) ? _rig.Staff3P_M : _rig.Root3P) : ((_rig.Root1P != null) ? _rig.Root1P : _rig.Staff1P_M));
		if (transform != null)
		{
			SpawnTransientAttached(vfxId, transform, 0.55f);
		}
	}

	public void PlayHeavyAttackGround1PEffect()
	{
		if (!(_config != null) || !_config.SimulateLowQualitySetting)
		{
			Transform parent = ((_rig.Root1P != null) ? _rig.Root1P : base.transform);
			GameObject gameObject = AcquireInstance(MonkeyKingAssetID.FX_1P_SunWuKong_AttackHeavy_Ground, looping: false);
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = MonkeyKingConstants.HeavyGround1POffset;
			gameObject.transform.localRotation = Quaternion.Euler(MonkeyKingConstants.HeavyGround1PEuler);
			gameObject.transform.SetParent(_worldFxRoot, worldPositionStays: true);
			if (_pawn != null)
			{
				Vector3 position = gameObject.transform.position;
				position.y = ((_pawn != null) ? _pawn.transform.position.y : _rig.Root3P.position.y) + 0.04f;
				gameObject.transform.position = position;
			}
			PlayParticles(gameObject);
			float delay = ((_config != null) ? _config.HeavyAttackFxLifetime : 1.45f);
			StartCoroutine(AutoRecycleAfter(MonkeyKingAssetID.FX_1P_SunWuKong_AttackHeavy_Ground, gameObject, delay));
		}
	}

	public void PlayHeavyAttack3PEffect()
	{
		if (!(_config != null) || !_config.SimulateLowQualitySetting)
		{
			Transform transform = ((_rig.Root3P != null) ? _rig.Root3P : base.transform);
			Vector3 worldPos = transform.position + transform.forward * 1.15f + Vector3.up * 0.04f;
			float lifetime = ((_config != null) ? _config.HeavyAttackFxLifetime : 1.45f);
			SpawnTransientWorld(MonkeyKingAssetID.FX_3P_SunWuKong_AttackHeavy_Ground, worldPos, Quaternion.Euler(-90f, 0f, 0f), lifetime);
		}
	}

	public void PlayDieEffect()
	{
		Vector3 vector = ((_rig.Root3P != null) ? _rig.Root3P.position : base.transform.position);
		float lifetime = ((_config != null) ? _config.DeathFxLifetime : 3f);
		SpawnTransientWorld(MonkeyKingAssetID.FX_SunWuKong_Death, vector + Vector3.up * 0.6f, Quaternion.Euler(-90f, 0f, 0f), lifetime);
	}

	public void OnRefreshBySpectatorViewChanged(MonkeyKingViewMode viewMode, bool isAlive, bool hasSpeedBuff)
	{
		if (!isAlive)
		{
			CleanupAllEffects();
			return;
		}
		bool flag = viewMode == MonkeyKingViewMode.FirstPerson || viewMode == MonkeyKingViewMode.SpectatorFirstPerson;
		if (flag)
		{
			DespawnJinguBang_3P_Effect();
			StopSelfEffect3p();
			PlayJinguBang_1P_Effect();
		}
		else
		{
			DespawnJinguBang_1P_Effect();
			PlayJinguBang_3P_Effect();
			PlaySelfEffect3p();
		}
		RefreshAcceBuffEffect(hasSpeedBuff, flag);
	}

	public void CleanupAllEffects()
	{
		DespawnJinguBang_1P_Effect();
		DespawnJinguBang_3P_Effect();
		StopSelfEffect3p();
		StopBuff2Effect1P();
		RefreshBuff2Effect3p(active: false);
	}

	private GameObject SpawnAttached(MonkeyKingAssetID id, Transform socket, bool looping)
	{
		GameObject obj = AcquireInstance(id, looping);
		obj.transform.SetParent(socket, worldPositionStays: false);
		obj.transform.localPosition = Vector3.zero;
		obj.transform.localRotation = Quaternion.identity;
		PlayParticles(obj);
		return obj;
	}

	private void SpawnTransientAttached(MonkeyKingAssetID id, Transform socket, float lifetime)
	{
		GameObject instance = SpawnAttached(id, socket, looping: false);
		StartCoroutine(AutoRecycleAfter(id, instance, lifetime));
	}

	private void SpawnTransientWorld(MonkeyKingAssetID id, Vector3 worldPos, Quaternion worldRot, float lifetime)
	{
		GameObject gameObject = AcquireInstance(id, looping: false);
		gameObject.transform.SetParent(_worldFxRoot, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(worldPos, worldRot);
		PlayParticles(gameObject);
		StartCoroutine(AutoRecycleAfter(id, gameObject, lifetime));
	}

	private IEnumerator AutoRecycleAfter(MonkeyKingAssetID id, GameObject instance, float delay)
	{
		yield return new WaitForSeconds(delay);
		if (instance != null)
		{
			GameObject instance2 = instance;
			RecycleInstance(id, ref instance2);
		}
	}

	private GameObject AcquireInstance(MonkeyKingAssetID id, bool looping)
	{
		if (_pool.TryGetValue(id, out var value))
		{
			while (value.Count > 0)
			{
				GameObject gameObject = value.Dequeue();
				if (gameObject != null)
				{
					gameObject.SetActive(value: true);
					return gameObject;
				}
			}
		}
		GameObject gameObject2 = ((_config != null) ? _config.GetVfxPrefab(id) : null);
		if (gameObject2 != null)
		{
			GameObject obj = Object.Instantiate(gameObject2);
			obj.name = $"[CFM_VFX] {id}";
			return obj;
		}
		return BuildProceduralVfx(id, looping);
	}

	private void RecycleInstance(MonkeyKingAssetID id, ref GameObject instance)
	{
		if (!(instance == null))
		{
			ParticleSystem[] componentsInChildren = instance.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			}
			instance.SetActive(value: false);
			if (_worldFxRoot != null)
			{
				instance.transform.SetParent(_worldFxRoot, worldPositionStays: false);
			}
			if (!_pool.TryGetValue(id, out var value))
			{
				value = new Queue<GameObject>();
				_pool[id] = value;
			}
			value.Enqueue(instance);
			instance = null;
		}
	}

	private static void PlayParticles(GameObject go)
	{
		ParticleSystem[] componentsInChildren = go.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].Clear(withChildren: true);
			componentsInChildren[i].Play(withChildren: true);
		}
	}

	private static GameObject BuildProceduralVfx(MonkeyKingAssetID id, bool looping)
	{
		GameObject gameObject = new GameObject($"[ProcVFX] {id} ({(uint)id})");
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.playOnAwake = false;
		main.loop = looping;
		main.simulationSpace = ((!looping) ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local);
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
		colorOverLifetime.enabled = true;
		Gradient gradient = new Gradient();
		Color col = new Color(1f, 0.78f, 0.18f, 1f);
		Color col2 = new Color(1f, 0.28f, 0.08f, 1f);
		Color col3 = new Color(1f, 0.92f, 0.45f, 1f);
		bool num = id == MonkeyKingAssetID.FX_1P_SunWuKong_Bang_L || id == MonkeyKingAssetID.FX_1P_SunWuKong_Bang_R || id == MonkeyKingAssetID.FX_1P_SunWuKong_Bang_M || id == MonkeyKingAssetID.FX_3P_SunWuKong_Bang_L || id == MonkeyKingAssetID.FX_3P_SunWuKong_Bang_R || id == MonkeyKingAssetID.FX_3P_SunWuKong_Bang_M;
		bool flag = id == MonkeyKingAssetID.FX_1P_SunWuKong_Skill_Ground || id == MonkeyKingAssetID.FX_3P_SunWuKong_Skill_Ground || id == MonkeyKingAssetID.FX_1P_SunWuKong_AttackHeavy_Ground || id == MonkeyKingAssetID.FX_3P_SunWuKong_AttackHeavy_Ground;
		if (num)
		{
			main.duration = 1f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
			main.startSize = ((id == MonkeyKingAssetID.FX_1P_SunWuKong_Bang_M || id == MonkeyKingAssetID.FX_3P_SunWuKong_Bang_M) ? new ParticleSystem.MinMaxCurve(0.05f, 0.1f) : new ParticleSystem.MinMaxCurve(0.07f, 0.14f));
			emission.rateOverTime = 18f;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.05f;
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(col3, 0f),
				new GradientColorKey(col2, 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(0.85f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
		}
		else if (flag)
		{
			bool flag2 = id == MonkeyKingAssetID.FX_1P_SunWuKong_Skill_Ground || id == MonkeyKingAssetID.FX_3P_SunWuKong_Skill_Ground;
			main.duration = 1.2f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(flag2 ? 5.5f : 3.2f, flag2 ? 11.5f : 6.5f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.14f, flag2 ? 0.42f : 0.28f);
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, (short)(flag2 ? 64 : 36))
			});
			shape.shapeType = ParticleSystemShapeType.Circle;
			shape.radius = (flag2 ? 0.65f : 0.35f);
			gradient.SetKeys(new GradientColorKey[3]
			{
				new GradientColorKey(col, 0f),
				new GradientColorKey(col2, 0.65f),
				new GradientColorKey(Color.black, 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(0.7f, 0.5f),
				new GradientAlphaKey(0f, 1f)
			});
		}
		else if (id == MonkeyKingAssetID.FX_SunWuKong_Death)
		{
			main.duration = 2.6f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2.2f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
			main.gravityModifier = -0.35f;
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, 55)
			});
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.45f;
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(col3, 0f),
				new GradientColorKey(col, 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
		}
		else if (looping)
		{
			main.duration = 1f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
			emission.rateOverTime = 22f;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.28f;
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(col, 0f),
				new GradientColorKey(col2, 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(0.75f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
		}
		else
		{
			main.duration = 0.45f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.35f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, 24)
			});
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.angle = 45f;
			shape.radius = 0.12f;
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(col3, 0f),
				new GradientColorKey(col2, 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(0.95f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
		}
		colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
		gameObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = MonkeyKingRigFactory.GetParticleMaterial();
		return gameObject;
	}
}
