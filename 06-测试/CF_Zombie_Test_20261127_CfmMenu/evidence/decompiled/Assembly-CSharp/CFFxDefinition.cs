using UnityEngine;

public class CFFxDefinition : ScriptableObject
{
	public Shader nativeEffectShader;

	public string sourceName;

	public string sourceSHA256;

	public float duration;

	public CFFxKey[] keys;

	[TextArea]
	public string[] unsupported;
}
