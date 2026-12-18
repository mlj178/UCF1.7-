using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

public class CFPlantedC4 : MonoBehaviour
{
	public Weapon_SO damageWeapon;

	public Transform owner;

	public float fuse = 40f;

	public float defuseDuration = 7f;

	public AudioClip beep;

	public AudioClip disarm;

	public AudioClip explosion;

	private float progress;

	private float nextBeep;

	public float Remaining { get; private set; }

	public bool Defused { get; private set; }

	private void Start()
	{
		Remaining = fuse;
	}

	private void Update()
	{
		Remaining -= Time.deltaTime;
		if (Time.time >= nextBeep)
		{
			CFThrownDevice.PlaySoundAt(beep, base.transform.position);
			nextBeep = Time.time + ((Remaining < 10f) ? 0.4f : 1f);
		}
		WeaponController weaponController = Object.FindAnyObjectByType<WeaponController>();
		bool flag = (bool)weaponController && Vector3.Distance(weaponController.transform.position, base.transform.position) < 2.5f;
		if (flag && Keyboard.current != null && Keyboard.current.eKey.isPressed && !weaponController.GetComponent<PlayerStats>().IsDead)
		{
			if (TryDefuse(weaponController.transform, holding: true, Time.deltaTime))
			{
				return;
			}
		}
		else
		{
			progress = 0f;
			if (flag)
			{
				CFArsenalMenu.Status("C4: " + Mathf.CeilToInt(Remaining) + "s — giữ E để gỡ", 0.1f);
			}
		}
		if (Remaining <= 0f)
		{
			CFArsenalUtility.Blast(base.transform.position, 12f, damageWeapon ? damageWeapon.damagePerBullet : 200f, owner, damageWeapon);
			CFThrownDevice.PlaySoundAt(explosion, base.transform.position);
			CFThrownDevice.ExplosionVisual(base.transform.position);
			CFArsenalMenu.Status("C4 đã nổ.", 3f);
			Object.Destroy(base.gameObject);
		}
	}

	public bool TryDefuse(Transform player, bool holding, float deltaTime)
	{
		if (!holding || !player || Vector3.Distance(player.position, base.transform.position) >= 2.5f)
		{
			progress = 0f;
			return false;
		}
		progress += Mathf.Max(0f, deltaTime);
		CFArsenalMenu.Status("Gỡ C4: " + Mathf.RoundToInt(100f * progress / defuseDuration) + "%", 0.1f);
		if (progress < defuseDuration)
		{
			return false;
		}
		Defused = true;
		CFThrownDevice.PlaySoundAt(disarm, base.transform.position);
		CFArsenalMenu.Status("Đã gỡ C4.", 3f);
		Object.Destroy(base.gameObject);
		return true;
	}
}
