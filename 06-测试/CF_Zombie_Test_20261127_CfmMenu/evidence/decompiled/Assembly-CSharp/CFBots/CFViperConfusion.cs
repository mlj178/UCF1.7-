using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFViperConfusion : MonoBehaviour
{
	public float until;

	private int[] mapping = new int[4] { 0, 1, 2, 3 };

	private GameObject screen;

	public bool Active => Time.time < until;

	public int[] Permutation => (int[])mapping.Clone();

	public void Apply(float duration)
	{
		until = Time.time + duration;
		mapping = new int[4] { 0, 1, 2, 3 };
		for (int num = 3; num > 0; num--)
		{
			int num2 = Random.Range(0, num + 1);
			ref int reference = ref mapping[num];
			ref int reference2 = ref mapping[num2];
			int num3 = mapping[num2];
			int num4 = mapping[num];
			reference = num3;
			reference2 = num4;
		}
		CFNanoActor component = GetComponent<CFNanoActor>();
		if (!component || !component.IsPlayer)
		{
			return;
		}
		Camera camera = component.GetComponent<CFNanoHands>()?.ViewCamera ?? component.Player.GetComponent<WeaponController>().MainCamera;
		CFHeroFxTimeline cFHeroFxTimeline = CFZombieWorldFx.Find("pv_n_viper_terminator_fakebox_debuff_01");
		if (cFHeroFxTimeline != null && (bool)camera)
		{
			if ((bool)screen)
			{
				Object.Destroy(screen);
			}
			screen = new GameObject("CFQQ Viper confusion PV effect");
			screen.layer = 6;
			screen.transform.SetParent(camera.transform, worldPositionStays: false);
			screen.AddComponent<CFViperPVProjection>().Initialize(camera, cFHeroFxTimeline);
			CFHeroFxPlayback.Play(cFHeroFxTimeline, screen.transform, loop: true);
		}
	}

	private void Update()
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if (!Active || !component || !component.Alive)
		{
			Object.Destroy(this);
		}
	}

	private static Vector2 Direction(int i)
	{
		return i switch
		{
			2 => Vector2.left, 
			1 => Vector2.down, 
			0 => Vector2.up, 
			_ => Vector2.right, 
		};
	}

	public Vector2 Rotate(Vector2 input)
	{
		if (!Active)
		{
			return input;
		}
		Vector2 zero = Vector2.zero;
		if (input.y > 0f)
		{
			zero += Direction(mapping[0]) * input.y;
		}
		else
		{
			zero += Direction(mapping[1]) * (0f - input.y);
		}
		if (input.x < 0f)
		{
			zero += Direction(mapping[2]) * (0f - input.x);
		}
		else
		{
			zero += Direction(mapping[3]) * input.x;
		}
		return Vector2.ClampMagnitude(zero, 1f);
	}

	private void OnDestroy()
	{
		if ((bool)screen)
		{
			Object.Destroy(screen);
		}
	}
}
