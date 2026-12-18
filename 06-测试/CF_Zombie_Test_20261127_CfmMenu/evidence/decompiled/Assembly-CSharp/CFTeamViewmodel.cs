using System;
using System.Collections.Generic;
using System.Linq;
using CFBots;
using UnityEngine;

public sealed class CFTeamViewmodel : MonoBehaviour
{
	[Serializable]
	public sealed class Skin
	{
		public SkinnedMeshRenderer renderer;

		public Mesh grMesh;

		public Mesh blMesh;

		public Material[] grMaterials;

		public Material[] blMaterials;

		public Transform[] grBones;

		public Transform[] blBones;

		public Transform grRoot;

		public Transform blRoot;

		public Bounds grBounds;

		public Bounds blBounds;

		[NonSerialized]
		public Dictionary<CFArmModelSkin.Part, Transform[]> mapped;
	}

	public Skin[] skins = Array.Empty<Skin>();

	private static readonly HashSet<CFTeamViewmodel> active = new HashSet<CFTeamViewmodel>();

	public static CFTeam CurrentTeam { get; private set; } = CFTeam.GR;

	public CFTeam AppliedTeam { get; private set; }

	public string AppliedCharacter { get; private set; } = "default";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		active.Clear();
		CurrentTeam = CFTeam.GR;
	}

	public static void SetTeam(CFTeam team)
	{
		CurrentTeam = team;
		foreach (CFTeamViewmodel item in active)
		{
			if ((bool)item)
			{
				item.Apply(team);
			}
		}
	}

	private void OnEnable()
	{
		active.Add(this);
		Apply(CurrentTeam);
	}

	private void OnDisable()
	{
		active.Remove(this);
	}

	private static void Bind(Skin skin, Mesh mesh, Material[] materials, Transform[] bones, Transform root, Bounds bounds)
	{
		SkinnedMeshRenderer renderer = skin.renderer;
		bool flag = renderer.enabled;
		bool num = renderer.sharedMesh != mesh;
		if (num)
		{
			renderer.enabled = false;
			renderer.sharedMesh = null;
		}
		renderer.sharedMaterials = materials;
		renderer.bones = bones;
		renderer.rootBone = root;
		renderer.localBounds = bounds;
		renderer.sharedMesh = mesh;
		if (num)
		{
			renderer.enabled = flag;
		}
	}

	public void Apply(CFTeam team)
	{
		AppliedTeam = team;
		bool flag = team == CFTeam.BL;
		CFCharacterRoster.Entry entry = CFCharacterRoster.Selected(team);
		CFCharacterRoster.Side side = entry?.For(team);
		AppliedCharacter = entry?.id ?? "default";
		Skin[] array = skins;
		foreach (Skin skin in array)
		{
			if (!skin.renderer)
			{
				continue;
			}
			if (side != null && (bool)side.arms)
			{
				bool hand = skin.renderer.name.IndexOf("hand", StringComparison.OrdinalIgnoreCase) >= 0;
				CFArmModelSkin.Part part = side.arms.parts.FirstOrDefault((CFArmModelSkin.Part p) => p.hand == hand);
				if (part != null)
				{
					if (skin.mapped == null)
					{
						skin.mapped = new Dictionary<CFArmModelSkin.Part, Transform[]>();
					}
					if (!skin.mapped.TryGetValue(part, out var value))
					{
						value = part.boneNames.Select((string name) => skin.grBones.FirstOrDefault((Transform b) => (bool)b && b.name == name) ?? skin.grRoot).ToArray();
						skin.mapped[part] = value;
					}
					Bind(skin, part.mesh, new Material[1] { hand ? side.handMaterial : side.armMaterial }, value, skin.grRoot, skin.grBounds);
					continue;
				}
			}
			Bind(skin, flag ? skin.blMesh : skin.grMesh, flag ? skin.blMaterials : skin.grMaterials, flag ? skin.blBones : skin.grBones, flag ? skin.blRoot : skin.grRoot, flag ? skin.blBounds : skin.grBounds);
		}
	}
}
