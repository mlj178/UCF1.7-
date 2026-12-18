using System;
using System.Collections.Generic;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1070)]
public class CFBotHitboxRig : MonoBehaviour
{
	private sealed class Segment
	{
		public Transform start;

		public Transform end;

		public Transform shape;

		public CapsuleCollider collider;

		public float radius;
	}

	private readonly List<Segment> parts = new List<Segment>();

	private CFBotAgent bot;

	private bool initialized;

	public int DamagePartCount => parts.Count + 1;

	public void Initialize(CFBotAgent owner)
	{
		Dictionary<string, Transform> bones;
		GameObject root;
		Collider[] playerColliders;
		if (!initialized)
		{
			initialized = true;
			bot = owner;
			base.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
			bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
			Transform[] bones2 = bot.animationPlayer.native.bones;
			foreach (Transform transform in bones2)
			{
				bones[transform.name] = transform;
			}
			root = new GameObject("CF animated damage hitboxes");
			root.transform.SetParent(base.transform, worldPositionStays: false);
			PlayerStats playerStats = UnityEngine.Object.FindAnyObjectByType<PlayerStats>();
			playerColliders = (playerStats ? playerStats.GetComponentsInChildren<Collider>() : Array.Empty<Collider>());
			Add("Pelvis", "Pelvis", "Spine", 0.095f);
			Add("Chest", "Spine", "Neck", 0.1f);
			string[] array = new string[2] { "L", "R" };
			foreach (string text in array)
			{
				Add(text + " upper arm", text + " UpperArm", text + " Forearm", 0.043f);
				Add(text + " forearm", text + " Forearm", text + " Hand", 0.035f);
				Add(text + " hand", text + " Hand", text + " Finger0", 0.033f);
				Add(text + " thigh", text + " Thigh", text + " Calf", 0.058f);
				Add(text + " calf", text + " Calf", text + " Foot", 0.043f);
				Add(text + " foot", text + " Foot", text + " Toe0", 0.038f);
			}
			UpdateShapes();
			Debug.Log($"[CF hitboxes] {owner.name}: {DamagePartCount} animated damage parts; physics capsule excluded from shooting rays");
		}
		void Add(string name, string from, string to, float relativeRadius)
		{
			if (bones.TryGetValue("M-bone " + from, out var value) && bones.TryGetValue("M-bone " + to, out var value2))
			{
				GameObject gameObject = new GameObject(name);
				gameObject.transform.SetParent(root.transform, worldPositionStays: false);
				gameObject.layer = LayerMask.NameToLayer("Enemy");
				gameObject.tag = "BodyShot";
				CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
				capsuleCollider.direction = 1;
				capsuleCollider.radius = owner.standingHeight * relativeRadius;
				CFBotHitbox cFBotHitbox = gameObject.AddComponent<CFBotHitbox>();
				cFBotHitbox.bot = owner;
				cFBotHitbox.head = false;
				cFBotHitbox.zone = ((name == "Chest") ? CFHitZone.Chest : ((name == "Pelvis") ? CFHitZone.Abdomen : (name.EndsWith("hand") ? CFHitZone.Hand : (name.EndsWith("foot") ? CFHitZone.Foot : (name.Contains("arm") ? CFHitZone.Arm : CFHitZone.Leg)))));
				Collider[] array2 = playerColliders;
				foreach (Collider collider in array2)
				{
					if ((bool)collider)
					{
						Physics.IgnoreCollision(capsuleCollider, collider, ignore: true);
					}
				}
				parts.Add(new Segment
				{
					start = value,
					end = value2,
					shape = gameObject.transform,
					collider = capsuleCollider,
					radius = capsuleCollider.radius
				});
			}
		}
	}

	private void UpdateShapes()
	{
		foreach (Segment part in parts)
		{
			Vector3 vector = part.end.position - part.start.position;
			part.shape.SetPositionAndRotation((part.start.position + part.end.position) * 0.5f, (vector.sqrMagnitude > 1E-05f) ? Quaternion.FromToRotation(Vector3.up, vector.normalized) : Quaternion.identity);
			float num = Mathf.Max(part.radius * 2f, vector.magnitude + part.radius * 1.2f);
			if (Mathf.Abs(part.collider.height - num) > 0.001f)
			{
				part.collider.height = num;
			}
		}
	}

	private void LateUpdate()
	{
		if (initialized && (bool)bot && !bot.IsDead)
		{
			UpdateShapes();
		}
	}
}
