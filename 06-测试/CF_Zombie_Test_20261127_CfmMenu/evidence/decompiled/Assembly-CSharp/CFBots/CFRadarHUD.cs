using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1110)]
public class CFRadarHUD : MonoBehaviour
{
	public CFRadarMap map;

	public float viewRadius = 24f;

	private CFBotMatch match;

	private CFCombatHUDArt art;

	private RectTransform rotation;

	private RectTransform mapRect;

	private RectTransform iconRoot;

	private RectTransform frame;

	private RawImage picture;

	private readonly Dictionary<CFTeamMember, Image> markers = new Dictionary<CFTeamMember, Image>();

	private readonly List<CFTeamMember> remove = new List<CFTeamMember>();

	private float nextRegistry;

	public int VisibleTeammates { get; private set; }

	public float DisplayedYaw
	{
		get
		{
			if (!frame)
			{
				return 0f;
			}
			return frame.localEulerAngles.z;
		}
	}

	private void Start()
	{
		match = GetComponent<CFBotMatch>();
		art = CFCombatHUDArt.Load();
		if (!art || !map)
		{
			base.enabled = false;
			return;
		}
		Canvas canvas = CFGameUI.Canvas("CF Radar", 126, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.pixelPerfect = true;
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		RectTransform rectTransform = CFGameUI.Rect("HUD_Radar", canvas.transform, new Vector2(84f, -86f), Vector2.zero);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform.anchorMin = anchorMin;
		Image image = CFGameUI.Image("Mask", rectTransform, Vector2.zero, new Vector2(146f, 146f), Color.white, art.radarMask);
		image.gameObject.AddComponent<Mask>().showMaskGraphic = false;
		CFGameUI.Image("Dark background", image.transform, Vector2.zero, new Vector2(146f, 146f), new Color(0.035f, 0.045f, 0.05f, 0.88f));
		rotation = CFGameUI.Rect("Map Rotation", image.transform, Vector2.zero, Vector2.zero);
		mapRect = CFGameUI.Rect("MiniMap", rotation, Vector2.zero, Vector2.one);
		picture = mapRect.gameObject.AddComponent<RawImage>();
		picture.texture = map.texture;
		picture.raycastTarget = false;
		CFGameUI.Image("BG", rectTransform, Vector2.zero, new Vector2(256f, 256f), Color.white, art.radarBG);
		frame = CFGameUI.Image("Frame", rectTransform, Vector2.zero, new Vector2(256f, 256f), Color.white, art.radarFrame).rectTransform;
		iconRoot = CFGameUI.Rect("RadarIcons", rectTransform, Vector2.zero, Vector2.zero);
		Refresh();
	}

	private void Registry()
	{
		remove.Clear();
		foreach (KeyValuePair<CFTeamMember, Image> marker in markers)
		{
			if (!marker.Key || !CFTeamMember.All.Contains(marker.Key) || marker.Key.team != match.playerTeam)
			{
				remove.Add(marker.Key);
			}
		}
		foreach (CFTeamMember item in remove)
		{
			if ((bool)markers[item])
			{
				Object.Destroy(markers[item].gameObject);
			}
			markers.Remove(item);
		}
		foreach (CFTeamMember item2 in CFTeamMember.All)
		{
			if ((bool)item2 && !item2.player && (bool)item2.bot && item2.team == match.playerTeam && !markers.ContainsKey(item2))
			{
				Image value = CFGameUI.Image(item2.name, iconRoot, Vector2.zero, new Vector2(6f, 4f), Color.white, art.teammate);
				markers.Add(item2, value);
			}
		}
	}

	private void LateUpdate()
	{
		Refresh();
	}

	public void Refresh()
	{
		if (!picture || !match.PlayerMember)
		{
			return;
		}
		if (Time.unscaledTime >= nextRegistry)
		{
			nextRegistry = Time.unscaledTime + 0.2f;
			Registry();
		}
		PlayerStats player = match.PlayerMember.player;
		Vector3 position = player.transform.position;
		float y = player.GetComponent<WeaponController>().MainCamera.transform.eulerAngles.y;
		float num = 66f / Mathf.Max(1f, viewRadius);
		RectTransform rectTransform = rotation;
		Vector3 localEulerAngles = (iconRoot.localEulerAngles = new Vector3(0f, 0f, y));
		rectTransform.localEulerAngles = localEulerAngles;
		frame.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(frame.localEulerAngles.z, y, Time.deltaTime * 10f));
		mapRect.sizeDelta = Vector2.one * (map.worldSpan * num);
		mapRect.anchoredPosition = new Vector2(map.center.x - position.x, map.center.z - position.z) * num;
		VisibleTeammates = 0;
		foreach (KeyValuePair<CFTeamMember, Image> marker in markers)
		{
			CFTeamMember key = marker.Key;
			Image value = marker.Value;
			if (!key)
			{
				value.enabled = false;
				continue;
			}
			value.enabled = true;
			Vector3 vector2 = key.transform.position - position;
			Vector2 vector3 = new Vector2(vector2.x, vector2.z) * num;
			bool flag = vector3.magnitude > 62f;
			vector3 = Vector2.ClampMagnitude(vector3, 62f);
			value.rectTransform.anchoredPosition = vector3;
			Sprite sprite = (value.sprite = ((!key.Alive) ? art.teammateDead : (flag ? art.teammateFar : ((vector2.y > 2f) ? art.teammateTop : ((vector2.y < -2f) ? art.teammateBottom : art.teammate)))));
			value.rectTransform.sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
			value.rectTransform.localEulerAngles = new Vector3(0f, 0f, flag ? ((0f - Mathf.Atan2(vector2.x, vector2.z)) * 57.29578f) : (0f - key.transform.eulerAngles.y));
			VisibleTeammates++;
		}
	}

	public Vector2 Project(Vector3 world)
	{
		Vector3 vector = world - match.PlayerMember.player.transform.position;
		return Quaternion.Euler(0f, 0f, match.PlayerMember.player.GetComponent<WeaponController>().MainCamera.transform.eulerAngles.y) * new Vector2(vector.x, vector.z) * (66f / Mathf.Max(1f, viewRadius));
	}
}
