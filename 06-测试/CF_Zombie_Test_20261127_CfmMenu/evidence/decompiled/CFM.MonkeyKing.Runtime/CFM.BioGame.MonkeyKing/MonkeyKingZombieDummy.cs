using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

[RequireComponent(typeof(CharacterController))]
public class MonkeyKingZombieDummy : MonoBehaviour, IMonkeyKingDamageable
{
	[Header("Zombie Stats")]
	public string ZombieName = "Terminator Zombie";

	[Tooltip("Enable to test BaiGuJing (White Bone Demon) nemesis voice lines (12490 / 12495)!")]
	public bool IsBaiGuJing;

	public float MaxHealth = 5000f;

	public float CurrentHealth = 5000f;

	public bool AutoRespawn = true;

	public float RespawnDelay = 3f;

	private CharacterController _cc;

	private Vector3 _spawnPosition;

	private Vector3 _repulseVelocity;

	private float _repulseTimer;

	private float _verticalVelocity;

	private Renderer[] _renderers;

	private Color[] _originalColors;

	private float _hitFlashTimer;

	public Transform TargetTransform => base.transform;

	public bool IsAlive => CurrentHealth > 0f;

	public bool IsWhiteBoneDemon => IsBaiGuJing;

	public MonkeyKingSurfaceType SurfaceType => MonkeyKingSurfaceType.Flesh;

	private void Awake()
	{
		_cc = GetComponent<CharacterController>();
		_spawnPosition = base.transform.position;
		_renderers = GetComponentsInChildren<Renderer>();
		_originalColors = new Color[_renderers.Length];
		for (int i = 0; i < _renderers.Length; i++)
		{
			if (_renderers[i].sharedMaterial != null)
			{
				Material material = _renderers[i].material;
				if (material.HasProperty("_BaseColor"))
				{
					_originalColors[i] = material.GetColor("_BaseColor");
				}
				else if (material.HasProperty("_Color"))
				{
					_originalColors[i] = material.color;
				}
			}
		}
	}

	private void Update()
	{
		if (!IsAlive)
		{
			return;
		}
		if (_hitFlashTimer > 0f)
		{
			_hitFlashTimer -= Time.deltaTime;
			if (_hitFlashTimer <= 0f)
			{
				RestoreColors();
			}
		}
		if (_cc.isGrounded && _verticalVelocity < 0f)
		{
			_verticalVelocity = -2f;
		}
		else
		{
			_verticalVelocity += -18f * Time.deltaTime;
		}
		Vector3 vector = Vector3.zero;
		if (_repulseTimer > 0f)
		{
			_repulseTimer -= Time.deltaTime;
			vector = _repulseVelocity;
			_repulseVelocity = Vector3.Lerp(_repulseVelocity, Vector3.zero, Time.deltaTime * 3.5f);
		}
		Vector3 vector2 = vector + Vector3.up * _verticalVelocity;
		_cc.Move(vector2 * Time.deltaTime);
	}

	public bool ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitDirection, MonkeyKingHeroPawn attacker)
	{
		if (!IsAlive)
		{
			return false;
		}
		CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
		FlashHitColor();
		if (CurrentHealth <= 0f)
		{
			SetRenderersVisible(visible: false);
			_cc.enabled = false;
			if (AutoRespawn)
			{
				Invoke("Respawn", RespawnDelay);
			}
			return true;
		}
		return false;
	}

	public void ApplyMonkeyJumpRepulse(Vector3 monkeyPosition, float radius, float repulseDuration, float peakSpeed)
	{
		if (!IsAlive || radius <= 0.001f)
		{
			return;
		}
		Vector3 vector = base.transform.position - monkeyPosition;
		float magnitude = vector.magnitude;
		float num = Mathf.Clamp01((radius - magnitude) / radius);
		if (!(num <= 0f))
		{
			Vector3 vector2 = new Vector3(vector.x, 0f, vector.z);
			if (vector2.sqrMagnitude < 0.0001f)
			{
				vector2 = Vector3.forward;
			}
			else
			{
				vector2.Normalize();
			}
			_repulseTimer = repulseDuration * num;
			_repulseVelocity = vector2 * (peakSpeed * num);
			_verticalVelocity = Mathf.Max(_verticalVelocity, 5.2f * num);
		}
	}

	private void Respawn()
	{
		base.transform.position = _spawnPosition;
		CurrentHealth = MaxHealth;
		_repulseTimer = 0f;
		_repulseVelocity = Vector3.zero;
		_cc.enabled = true;
		RestoreColors();
		SetRenderersVisible(visible: true);
	}

	private void FlashHitColor()
	{
		_hitFlashTimer = 0.12f;
		Color color = new Color(1f, 0.35f, 0.2f);
		for (int i = 0; i < _renderers.Length; i++)
		{
			if (!(_renderers[i] == null))
			{
				Material material = _renderers[i].material;
				if (material.HasProperty("_BaseColor"))
				{
					material.SetColor("_BaseColor", color);
				}
				if (material.HasProperty("_Color"))
				{
					material.color = color;
				}
			}
		}
	}

	private void RestoreColors()
	{
		for (int i = 0; i < _renderers.Length; i++)
		{
			if (!(_renderers[i] == null))
			{
				Material material = _renderers[i].material;
				if (material.HasProperty("_BaseColor"))
				{
					material.SetColor("_BaseColor", _originalColors[i]);
				}
				if (material.HasProperty("_Color"))
				{
					material.color = _originalColors[i];
				}
			}
		}
	}

	private void SetRenderersVisible(bool visible)
	{
		for (int i = 0; i < _renderers.Length; i++)
		{
			if (_renderers[i] != null)
			{
				_renderers[i].enabled = visible;
			}
		}
	}
}
