using UnityEngine;

namespace cowsins;

public class RecoilSystem
{
	private InputManager inputManager;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerControlProvider playerControl;

	private WeaponContext weaponContext;

	private float evaluationProgress;

	private bool shotTriggered;

	private const float RecoveryDelay = 0.2f;

	private float lastShotTime = float.NegativeInfinity;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	public float recoilPitchOffset { get; private set; }

	public float recoilYawOffset { get; private set; }

	public bool IsRecovering
	{
		get
		{
			if (weapon == null || weapon.recoverRecoil)
			{
				return Time.time - lastShotTime > 0.2f;
			}
			return false;
		}
	}

	public float RecoverySpeed
	{
		get
		{
			if (!(weapon != null))
			{
				return 5f;
			}
			return weapon.recoilRelaxSpeed;
		}
	}

	public RecoilSystem(WeaponContext context)
	{
		weaponContext = context;
		PlayerDependencies dependencies = weaponContext.Dependencies;
		inputManager = dependencies.InputManager;
		weaponBehaviour = dependencies.WeaponBehaviour;
		weaponReference = dependencies.WeaponReference;
		weaponEvents = dependencies.WeaponEvents;
		playerControl = dependencies.PlayerControl;
		weaponEvents.Events.OnShootHitscanProjectile.AddListener(ProgressRecoil);
	}

	public void Tick()
	{
		if (weapon == null || !weapon.applyRecoil || id == null || id.bulletsLeftInMagazine <= 0)
		{
			recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, 0f, 3f * Time.deltaTime);
			recoilYawOffset = Mathf.Lerp(recoilYawOffset, 0f, 3f * Time.deltaTime);
			evaluationProgress = 0f;
			return;
		}
		bool flag = ((weapon.shootMethod == ShootingMethod.Press) ? shotTriggered : inputManager.Shooting);
		if (weaponBehaviour.IsReloading || !playerControl.IsControllable)
		{
			recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, 0f, weapon.recoilRelaxSpeed * Time.deltaTime);
			recoilYawOffset = Mathf.Lerp(recoilYawOffset, 0f, weapon.recoilRelaxSpeed * Time.deltaTime);
			evaluationProgress = 0f;
			shotTriggered = false;
			return;
		}
		if (!flag && evaluationProgress <= 0f)
		{
			recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, 0f, weapon.recoilRelaxSpeed * Time.deltaTime);
			recoilYawOffset = Mathf.Lerp(recoilYawOffset, 0f, weapon.recoilRelaxSpeed * Time.deltaTime);
			evaluationProgress = 0f;
			return;
		}
		float num = ((weapon.applyDifferentRecoilOnAiming && weaponBehaviour.IsAiming) ? weapon.xRecoilAmountOnAiming : weapon.xRecoilAmount);
		float num2 = ((weapon.applyDifferentRecoilOnAiming && weaponBehaviour.IsAiming) ? weapon.yRecoilAmountOnAiming : weapon.yRecoilAmount);
		if (!flag && evaluationProgress > 0f)
		{
			float num3 = weapon.recoilRelaxSpeed / Mathf.Max(1f, weapon.magazineSize);
			evaluationProgress = Mathf.MoveTowards(evaluationProgress, 0f, num3 * Time.deltaTime);
			float b = (0f - weapon.recoilY.Evaluate(evaluationProgress)) * num2;
			float b2 = (0f - weapon.recoilX.Evaluate(evaluationProgress)) * num;
			recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, b, weapon.recoilRelaxSpeed * Time.deltaTime);
			recoilYawOffset = Mathf.Lerp(recoilYawOffset, b2, weapon.recoilRelaxSpeed * Time.deltaTime);
			return;
		}
		float b3 = (0f - weapon.recoilY.Evaluate(evaluationProgress)) * num2;
		float b4 = (0f - weapon.recoilX.Evaluate(evaluationProgress)) * num;
		recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, b3, weapon.recoilRelaxSpeed * Time.deltaTime);
		recoilYawOffset = Mathf.Lerp(recoilYawOffset, b4, weapon.recoilRelaxSpeed * Time.deltaTime);
		if (weapon.shootMethod == ShootingMethod.Press)
		{
			shotTriggered = false;
		}
	}

	public void ProgressRecoil()
	{
		if (weapon != null && weapon.applyRecoil)
		{
			evaluationProgress += 1f / (float)weapon.magazineSize;
			shotTriggered = true;
			lastShotTime = Time.time;
		}
	}
}
