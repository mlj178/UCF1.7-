using System.Collections;
using UnityEngine;

namespace cowsins;

public class ProceduralShot : MonoBehaviour
{
	[SerializeField]
	private PlayerDependencies player;

	private IWeaponBehaviourProvider weaponController;

	private ProceduralShot_SO pattern;

	private static ProceduralShot instance;

	private Coroutine shotCoroutine;

	public static ProceduralShot Instance => instance;

	private void Start()
	{
		instance = this;
		if (player == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>Player Reference not found!</color></b> Ignore this if you are not planning to use the Procedural Shot Feature.");
			return;
		}
		weaponController = player.WeaponBehaviour;
		if (weaponController == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>Player Reference does not provide a Weapon Controller!</color></b> Please, ensure the referenced Player is the Weapon Controller to solve this error.");
		}
	}

	public void Shoot(ProceduralShot_SO shot)
	{
		pattern = shot;
		if (shotCoroutine != null)
		{
			StopCoroutine(shotCoroutine);
		}
		shotCoroutine = StartCoroutine(ApplyShotMotion());
	}

	private IEnumerator ApplyShotMotion()
	{
		float timer = 0f;
		while (timer < 1f)
		{
			timer += Time.deltaTime * pattern.playSpeed;
			float num = pattern.translation.xTranslation.Evaluate(timer);
			float num2 = pattern.translation.yTranslation.Evaluate(timer);
			float num3 = pattern.translation.zTranslation.Evaluate(timer);
			float num4 = pattern.rotation.xRotation.Evaluate(timer);
			float num5 = pattern.rotation.yRotation.Evaluate(timer);
			float num6 = pattern.rotation.zRotation.Evaluate(timer);
			float num7 = ((weaponController.IsAiming && pattern != null) ? pattern.aimingTranslationMultiplier : 1f);
			float num8 = ((weaponController.IsAiming && pattern != null) ? pattern.aimingRotationMultiplier : 1f);
			base.transform.localPosition = new Vector3(num * pattern.translationDistance.x, num2 * pattern.translationDistance.y, num3 * pattern.translationDistance.z) * num7;
			base.transform.localRotation = Quaternion.Euler(new Vector3(num4 * pattern.rotationDistance.x, num5 * pattern.rotationDistance.y, num6 * pattern.rotationDistance.z) * num8);
			yield return null;
		}
	}
}
