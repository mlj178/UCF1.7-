using System;
using CFPort;
using UnityEngine;
using cowsins;

public class CFEngineCharacterBridge : MonoBehaviour
{
	public CFCharacterPlayer native;

	public Transform player;

	public bool preview;

	private Vector3 lastPosition;

	private string state;

	private float filteredSpeed;

	private WeaponController controller;

	private string pose = "M4A1";

	private void Start()
	{
		lastPosition = (player ? player.position : base.transform.position);
		if ((bool)player)
		{
			controller = player.GetComponent<WeaponController>();
		}
		string[] array = new string[3] { "M-idle-M4A1", "M-walk-M4A1", "M-run-M4A1" };
		foreach (string token in array)
		{
			for (int j = 0; j < native.libraries.Length; j++)
			{
				int num = Array.FindIndex(native.libraries[j].clipNames, (string n) => n.Equals(token, StringComparison.OrdinalIgnoreCase));
				if (num >= 0)
				{
					native.Load(j, num);
					break;
				}
			}
		}
		SetMotion("idle");
	}

	private void SetMotion(string next)
	{
		if (state == next || !native)
		{
			return;
		}
		for (int i = 0; i < native.libraries.Length; i++)
		{
			string[] clipNames = native.libraries[i].clipNames;
			string token = "M-" + next + "-" + pose;
			int num = Array.FindIndex(clipNames, (string n) => n.Equals(token, StringComparison.OrdinalIgnoreCase));
			if (num >= 0)
			{
				native.Play(i, num);
				state = next;
				break;
			}
		}
	}

	private void Update()
	{
		if (!player)
		{
			return;
		}
		if ((bool)controller && (bool)controller.Id)
		{
			CFArsenalItem component = controller.Id.GetComponent<CFArsenalItem>();
			string text = (component ? component.characterPose : "M4A1");
			if (text != pose)
			{
				pose = text;
				state = null;
			}
		}
		Vector3 vector = player.position - lastPosition;
		vector.y = 0f;
		float b = vector.magnitude / Mathf.Max(Time.deltaTime, 0.001f);
		lastPosition = player.position;
		filteredSpeed = Mathf.Lerp(filteredSpeed, b, 1f - Mathf.Exp(-12f * Time.deltaTime));
		SetMotion((filteredSpeed > ((state == "run") ? 5.5f : 6.2f)) ? "run" : ((filteredSpeed > ((state == "idle") ? 0.45f : 0.2f)) ? "walk" : "idle"));
		native.speed = ((state == "idle") ? 1f : Mathf.Clamp(filteredSpeed / ((state == "run") ? 6f : 3.2f), 1f, 1.8f));
	}
}
