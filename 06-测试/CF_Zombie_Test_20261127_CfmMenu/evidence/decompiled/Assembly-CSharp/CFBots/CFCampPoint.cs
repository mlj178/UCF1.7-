using System;
using UnityEngine;

namespace CFBots;

[AddComponentMenu("CrossFire/Bots/Camp Point")]
public sealed class CFCampPoint : MonoBehaviour
{
	[HideInInspector]
	public string id;

	[Tooltip("Tên hiển thị trong bảng F9.")]
	public string label = "Camp";

	public bool available = true;

	[Min(0.25f)]
	[Tooltip("Bán kính theo mét trong thế giới; không tự tạo NavMesh.")]
	public float radius = 3f;

	[Range(1f, 64f)]
	[Tooltip("Tính cả bot đang đi tới. Sàn phải đủ rộng cho từng chỗ đứng.")]
	public int maxBots = 16;

	[NonSerialized]
	public bool profileSpawned;

	[NonSerialized]
	public bool deleted;

	internal static int Revision;

	public Vector3 Forward => Vector3.ProjectOnPlane(base.transform.forward, Vector3.up).normalized;

	private void OnEnable()
	{
		EnsureId();
		Revision++;
	}

	private void OnDisable()
	{
		Revision++;
	}

	private void OnDestroy()
	{
		Revision++;
	}

	private void OnValidate()
	{
		EnsureId();
		radius = Mathf.Max(0.25f, radius);
		maxBots = Mathf.Clamp(maxBots, 1, 64);
		Revision++;
	}

	public void EnsureId()
	{
		if (string.IsNullOrEmpty(id))
		{
			id = Guid.NewGuid().ToString("N");
		}
	}

	private void OnDrawGizmos()
	{
		Gizmos.color = (available ? new Color(0.15f, 0.9f, 0.75f, 0.8f) : Color.gray);
		Vector3 vector = base.transform.position + Vector3.up * 0.06f;
		Vector3 vector2 = vector + Vector3.right * radius;
		for (int i = 1; i <= 32; i++)
		{
			float f = (float)i * MathF.PI / 16f;
			Vector3 vector3 = vector + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius;
			Gizmos.DrawLine(vector2, vector3);
			vector2 = vector3;
		}
		Vector3 vector4 = vector + Forward * Mathf.Min(radius, 1.5f);
		Gizmos.DrawLine(vector, vector4);
		Gizmos.DrawLine(vector4, vector4 - Forward * 0.35f + Vector3.Cross(Vector3.up, Forward) * 0.2f);
		Gizmos.DrawLine(vector4, vector4 - Forward * 0.35f - Vector3.Cross(Vector3.up, Forward) * 0.2f);
		Gizmos.DrawSphere(vector, 0.1f);
	}
}
