using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

public sealed class CFZombieClawRibbon : MonoBehaviour
{
	private readonly List<TrailRenderer> trails = new List<TrailRenderer>();

	private Material material;

	private float until;

	private bool left;

	private bool both;

	public bool Emitting => trails.Any((TrailRenderer t) => (bool)t && t.emitting);

	public int TrailCount => trails.Count;

	private void Start()
	{
		Material material = CFZombieWorldFx.Find("pv_n_devil_combo_01")?.keys.Select((CFHeroFxKey k) => k.material).FirstOrDefault((Material m) => (bool)m && (bool)m.GetTexture("_BaseMap") && m.GetTexture("_BaseMap").name.StartsWith("SGFX_SE_TRAIL_01", StringComparison.OrdinalIgnoreCase));
		if (!material)
		{
			return;
		}
		this.material = new Material(material);
		this.material.SetColor("_MainColor", new Color(1f, 1f, 1f, 0.45f));
		this.material.SetFloat("_ZWrite", 0f);
		this.material.SetFloat("_Cull", 0f);
		this.material.renderQueue = 3100;
		Transform[] componentsInChildren = GetComponentsInChildren<Transform>();
		string[] array = new string[2] { "L", "R" };
		foreach (string side in array)
		{
			Transform[] array2 = componentsInChildren.Where((Transform b) => b.name.IndexOf(side + " Finger", StringComparison.OrdinalIgnoreCase) >= 0 && !b.GetComponentsInChildren<Transform>().Skip(1).Any((Transform c) => c.name.Contains("Finger"))).Take(3).ToArray();
			if (array2.Length == 0)
			{
				array2 = componentsInChildren.Where((Transform b) => b.name.EndsWith(side + " Hand", StringComparison.OrdinalIgnoreCase)).Take(1).ToArray();
			}
			Transform[] array3 = array2;
			foreach (Transform parent in array3)
			{
				GameObject obj = new GameObject("CF claw ribbon " + side);
				obj.layer = base.gameObject.layer;
				obj.transform.SetParent(parent, worldPositionStays: false);
				obj.transform.localPosition = Vector3.forward * 0.015f;
				TrailRenderer trailRenderer = obj.AddComponent<TrailRenderer>();
				trailRenderer.sharedMaterial = this.material;
				trailRenderer.time = 0.085f;
				trailRenderer.minVertexDistance = 0.003f;
				trailRenderer.widthMultiplier = 0.006f;
				trailRenderer.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
				trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
				trailRenderer.receiveShadows = false;
				trailRenderer.emitting = false;
				trails.Add(trailRenderer);
			}
		}
	}

	public void Strike(bool useLeft, bool heavy)
	{
		left = useLeft;
		both = heavy;
		until = Time.time + (heavy ? 0.18f : 0.13f);
	}

	public void StopEmission()
	{
		until = 0f;
		foreach (TrailRenderer trail in trails)
		{
			if ((bool)trail)
			{
				trail.emitting = false;
			}
		}
	}

	private void LateUpdate()
	{
		foreach (TrailRenderer trail in trails)
		{
			if ((bool)trail)
			{
				trail.emitting = Time.time < until && (both || trail.name.EndsWith(left ? "L" : "R"));
			}
		}
	}

	private void OnDestroy()
	{
		foreach (TrailRenderer trail in trails)
		{
			if ((bool)trail)
			{
				UnityEngine.Object.Destroy(trail.gameObject);
			}
		}
		if ((bool)material)
		{
			UnityEngine.Object.Destroy(material);
		}
	}
}
