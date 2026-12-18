using System;
using UnityEngine;

[Serializable]
public class CFFxProperty
{
	public string name;

	public string text;

	public int type;

	public float[] numbers;

	public uint rgba;

	public Texture2D texture;

	public Texture2D[] frames;

	public float frameRate;

	public GameObject model;

	public AudioClip audio;

	public CFFxDefinition effect;
}
