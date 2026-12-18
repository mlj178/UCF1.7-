using UnityEngine;

namespace cowsins;

public class PlayerOrientation
{
	private Vector3 position;

	private Quaternion rotation;

	public Vector3 Position
	{
		get
		{
			return position;
		}
		set
		{
			position = value + Vector3.up * 2f;
		}
	}

	public Quaternion Rotation
	{
		get
		{
			return rotation;
		}
		set
		{
			rotation = value;
		}
	}

	public Vector3 Forward => rotation * Vector3.forward;

	public Vector3 Right => rotation * Vector3.right;

	public Vector3 Up => rotation * Vector3.up;

	public float Yaw => rotation.eulerAngles.y;

	public PlayerOrientation(Vector3 initialPosition, Quaternion initialRotation)
	{
		position = initialPosition;
		rotation = initialRotation;
	}

	public void SetRotation(Quaternion newRotation)
	{
		rotation = newRotation;
	}

	public void Rotate(Vector3 eulerAngles)
	{
		rotation *= Quaternion.Euler(eulerAngles);
	}

	public void UpdateOrientation(Vector3 pos, float desiredX)
	{
		position = pos;
		rotation = Quaternion.Euler(0f, desiredX, 0f);
	}
}
